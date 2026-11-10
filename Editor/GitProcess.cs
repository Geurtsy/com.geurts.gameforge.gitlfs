// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Geurts.GameForge.GitLfs.Editor
{
    /// <summary>Captured exit code and separate output channels for one bounded Git helper execution.</summary>
    internal sealed class GitResult
    {
        internal int ExitCode;
        internal string Output;
        internal string Error;

        /// <summary>Returns captured command output or raises a failure carrying the real exit code and error.</summary>
        internal string RequireSuccess()
        {
            if (ExitCode != 0) throw new IOException("Git operation failed (" + ExitCode + "): " + Error.Trim());
            return Output;
        }
    }

    // No shell, interactive credentials, network commands, or inherited alternate Git index/worktree.
    /// <summary>Owns hidden, literal-argument Git helper execution and cancellation cleanup.</summary>
    internal static class GitProcess
    {
        /// <summary>Runs Git with literal path handling and captured, non-interactive process ownership.</summary>
        internal static GitResult Run(string directory, CancellationToken cancellation, params string[] arguments)
        {
            return RunExecutable("git", directory, cancellation,
                new[] { "--literal-pathspecs" }.Concat(arguments).ToArray());
        }

        /// <summary>Runs the installed Git LFS helper through the same bounded process and cancellation policy.</summary>
        internal static GitResult Lfs(string directory, CancellationToken cancellation, params string[] arguments)
            => RunExecutable("git-lfs", directory, cancellation, arguments);

        /// <summary>Captures one hidden helper process, enforcing cancellation and a thirty-second execution bound.</summary>
        internal static GitResult RunExecutable(string executable, string directory, CancellationToken cancellation, params string[] arguments)
        {
            cancellation.ThrowIfCancellationRequested();
            var start = new ProcessStartInfo(executable, string.Join(" ", arguments.Select(Quote)))
            {
                WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            foreach (string key in start.EnvironmentVariables.Keys.Cast<string>().ToArray())
                if (key.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)) start.EnvironmentVariables.Remove(key);
            start.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            start.EnvironmentVariables["GCM_INTERACTIVE"] = "Never";
            start.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
            using (var process = new Process { StartInfo = start })
            {
                process.Start();
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                var timer = Stopwatch.StartNew();
                try
                {
                    while (!process.WaitForExit(50))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (timer.Elapsed.TotalSeconds > 30) throw new TimeoutException("Git operation exceeded 30 seconds.");
                    }
                    cancellation.ThrowIfCancellationRequested();
                    return new GitResult { ExitCode = process.ExitCode, Output = output.GetAwaiter().GetResult(), Error = error.GetAwaiter().GetResult() };
                }
                finally
                {
                    if (!process.HasExited) Terminate(process);
                }
            }
        }

        /// <summary>Stops the owned Windows helper tree before cancellation or shutdown returns.</summary>
        private static void Terminate(Process process)
        {
            // Git for Windows uses launcher executables. Stop the owned tree so a launcher cannot
            // leave git-lfs/config helpers mutating the repository after Disable or assembly reload.
            if (Path.DirectorySeparatorChar == '\\')
            {
                using (var killer = Process.Start(new ProcessStartInfo(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "taskkill.exe"),
                    "/PID " + process.Id + " /T /F")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
                {
                    var output = killer.StandardOutput.ReadToEndAsync();
                    var error = killer.StandardError.ReadToEndAsync();
                    killer.WaitForExit();
                    output.GetAwaiter().GetResult();
                    error.GetAwaiter().GetResult();
                }
            }
            if (!process.HasExited) process.Kill();
            process.WaitForExit();
        }

        // ProcessStartInfo's portable argument parser accepts the Windows quoting convention.
        /// <summary>Encodes one literal process argument without invoking a shell or expanding its contents.</summary>
        internal static string Quote(string value)
        {
            if (value == null || value.IndexOf('\0') >= 0) throw new ArgumentException("Invalid process argument.");
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char character in value)
            {
                if (character == '\\') { slashes++; continue; }
                text.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
                text.Append(character);
                slashes = 0;
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}
