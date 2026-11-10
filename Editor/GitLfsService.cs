// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace Geurts.GameForge.GitLfs.Editor
{
    /// <summary>Collects effective tracking results, required re-staging and actionable per-scan findings.</summary>
    internal sealed class GitLfsReport
    {
        internal readonly List<string> Tracked = new List<string>();
        internal readonly List<string> Restage = new List<string>();
        internal readonly List<string> Warnings = new List<string>();
        internal int Oversized;
        internal string Summary => "Found " + Oversized + " oversized new assets; added " + Tracked.Count + " LFS rules. " +
            (Restage.Count > 0 ? "Re-add staged assets before committing: " + string.Join(", ", Restage) + ". " : "") +
            (Tracked.Count > 0 ? "Stage .gitattributes together with the assets. " : "") + string.Join("\n", Warnings);
    }

    /// <summary>Git-aware discovery and exact-file tracking; never writes the Git index or asset contents.</summary>
    internal sealed class GitLfsService
    {
        private string _project;
        private readonly CancellationToken _cancellation;

        /// <summary>Binds file discovery and mutations to one validated project and cancellation owner.</summary>
        internal GitLfsService(string project, CancellationToken cancellation)
        {
            _project = Normalize(project).TrimEnd(Path.DirectorySeparatorChar);
            _cancellation = cancellation;
        }

        /// <summary>Configures repository-local LFS filters and hooks without force-replacing existing custom hooks.</summary>
        internal string Setup()
        {
            string root = Repository();
            if (!string.IsNullOrWhiteSpace(GitProcess.Run(root, _cancellation, "config", "--get", "core.hooksPath").Output))
                throw new IOException("A custom core.hooksPath is configured. Set up Git LFS manually so your existing hook workflow is retained.");
            // Explicit action only. Never force-replace an existing custom hook or modify global config.
            GitProcess.Lfs(root, _cancellation, "install", "--local").RequireSuccess();
            return "Git LFS configured locally. Existing hooks were not force-replaced.";
        }

        /// <summary>Finds eligible new oversized assets, adds literal attributes and reports ordinary staged snapshots for re-addition.</summary>
        internal GitLfsReport Scan(GitLfsSettings settings, bool requireSettledFiles = true)
        {
            settings.Validate();
            string root = Repository();
            GitProcess.Lfs(root, _cancellation, "version").RequireSuccess();
            if (GitProcess.Run(root, _cancellation, "config", "--get", "filter.lfs.clean").ExitCode != 0 ||
                GitProcess.Run(root, _cancellation, "config", "--get", "filter.lfs.required").Output.Trim() != "true")
                throw new IOException("Git LFS filters are not configured. Use 'Set up Git LFS in this repository', then scan again.");
            var report = new GitLfsReport();
            var paths = new HashSet<string>(StringComparer.Ordinal);
            var staged = new HashSet<string>(StringComparer.Ordinal);
            foreach (string folder in settings.AssetFolders)
            {
                string absoluteFolder = SafePath(_project, folder);
                if (!Directory.Exists(absoluteFolder)) continue;
                RejectNestedRepository(root, absoluteFolder);
                string scope = Relative(root, absoluteFolder) + "/";
                foreach (string path in Split(GitProcess.Run(root, _cancellation, "ls-files", "--others", "--exclude-standard", "-z", "--", scope).RequireSuccess())) paths.Add(path);
                foreach (string path in Split(GitProcess.Run(root, _cancellation, "diff", "--cached", "--name-only", "--diff-filter=A", "-z", "--", scope).RequireSuccess()))
                { paths.Add(path); staged.Add(path); }
            }

            foreach (string path in paths.OrderBy(value => value, StringComparer.Ordinal))
            {
                _cancellation.ThrowIfCancellationRequested();
                if (path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) || path.Split('/').Any(value => value.StartsWith(".", StringComparison.Ordinal))) continue;
                string absolute;
                try
                {
                    absolute = SafePath(root, path);
                    RejectNestedRepository(root, Path.GetDirectoryName(absolute));
                }
                catch (IOException error) { report.Warnings.Add(error.Message); continue; }
                if (!File.Exists(absolute)) continue;
                var info = new FileInfo(absolute);
                if (info.Length < settings.ThresholdMiB * 1048576L) continue;
                if (requireSettledFiles && DateTime.UtcNow - info.LastWriteTimeUtc < TimeSpan.FromSeconds(2)) continue;
                // A copy/import may still hold a writer. Retry on the next scan without changing its content.
                try { using (File.Open(absolute, FileMode.Open, FileAccess.Read, FileShare.Read)) { } }
                catch (IOException) { report.Warnings.Add("Waiting for file writer: " + path); continue; }
                report.Oversized++;
                if (!HasLfsAttributes(root, path))
                {
                    SafePath(root, ".gitattributes");
                    if (GitProcess.Run(root, _cancellation, "ls-files", "--unmerged", "--", ".gitattributes").RequireSuccess().Length > 0)
                        throw new IOException("Resolve the .gitattributes merge conflict before automatic tracking.");
                    _cancellation.ThrowIfCancellationRequested();
                    SafePath(root, path);
                    RejectNestedRepository(root, Path.GetDirectoryName(absolute));
                    // --filename escapes glob metacharacters. A slash anchors every candidate to its exact asset folder.
                    GitProcess.Lfs(root, _cancellation, "track", "--filename", "--", path).RequireSuccess();
                    if (!HasLfsAttributes(root, path))
                        throw new IOException("LFS rule is overridden for " + path + ". Review nested .gitattributes or .git/info/attributes.");
                    report.Tracked.Add(path);
                }
                if (staged.Contains(path))
                {
                    string size = GitProcess.Run(root, _cancellation, "cat-file", "-s", ":" + path).RequireSuccess().Trim();
                    if (long.Parse(size, CultureInfo.InvariantCulture) > 1024) report.Restage.Add(path);
                }
            }
            return report;
        }

        /// <summary>Checks the effective filter, merge, diff and text attributes rather than trusting a newly written rule.</summary>
        private bool HasLfsAttributes(string root, string path)
        {
            string[] values = GitProcess.Run(root, _cancellation, "check-attr", "-z", "filter", "diff", "merge", "text", "--", path).RequireSuccess().Split('\0');
            return values.Length >= 12 && values[2] == "lfs" && values[5] == "lfs" && values[8] == "lfs" && values[11] == "unset";
        }

        /// <summary>Resolves the owning Git tree and canonical project prefix, retaining nested-project and Windows alias identity.</summary>
        private string Repository()
        {
            SafePath(_project, "Assets");
            string root = GitProcess.Run(_project, _cancellation, "rev-parse", "--show-toplevel").RequireSuccess().TrimEnd('\r', '\n');
            root = Normalize(root).TrimEnd(Path.DirectorySeparatorChar);
            // Git resolves Windows short-name aliases (e.g. DAVID_~1) to their long spelling.
            // Obtain the project prefix from the same working directory instead of comparing aliases as strings.
            string prefix = GitProcess.Run(_project, _cancellation, "rev-parse", "--show-prefix").RequireSuccess().TrimEnd('\r', '\n', '/');
            _project = SafePath(root, prefix);
            if (GitProcess.Run(root, _cancellation, "rev-parse", "--is-inside-work-tree").RequireSuccess().Trim() != "true")
                throw new IOException("A non-bare Git working tree is required.");
            return root;
        }

        /// <summary>Rejects absolute, traversing, generated, package and settings scopes before any discovery or mutation.</summary>
        internal static void ValidateFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || Path.IsPathRooted(folder) || folder.Contains('\\') || folder.EndsWith("/"))
                throw new ArgumentException("Use project-relative asset folders with forward slashes.");
            string[] segments = folder.Split('/');
            if (segments.Any(segment => string.IsNullOrWhiteSpace(segment) || segment == "." || segment == ".." || segment.StartsWith(".") || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
                throw new ArgumentException("Invalid asset folder: " + folder);
            if (new[] { "Library", "Temp", "Logs", "Obj", "UserSettings", "ProjectSettings", "Packages", "Builds", "GeurtsGameForgeDocumentation" }.Contains(segments[0], StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("Choose source asset folders, not generated files, settings or packages: " + folder);
        }

        /// <summary>Decodes Git NUL-delimited path output without treating spaces or Unicode as separators.</summary>
        private static string[] Split(string value) => value.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        /// <summary>Produces an absolute native-separator path for containment and alias checks.</summary>
        private static string Normalize(string path) => Path.GetFullPath(path).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        /// <summary>Converts a previously validated descendant into its repository-relative Git spelling.</summary>
        private static string Relative(string root, string path) => path.Length == root.Length ? "" : path.Substring(root.Length + 1).Replace('\\', '/');
        /// <summary>Checks equality or a complete directory-prefix boundary using the platform path comparison.</summary>
        private static bool IsWithin(string root, string path) => string.Equals(root, path, PathComparison) || path.StartsWith(root + Path.DirectorySeparatorChar, PathComparison);
        private static StringComparison PathComparison => Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        /// <summary>Rejects path escapes and existing symbolic-link or junction ancestors before filesystem use.</summary>
        internal static string SafePath(string root, string relative)
        {
            string full = Normalize(Path.Combine(root, relative));
            if (!IsWithin(root, full)) throw new IOException("Path leaves the selected root: " + relative);
            for (string current = full; current != null; current = Path.GetDirectoryName(current))
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Symbolic links and junctions are excluded: " + current);
            return full;
        }

        /// <summary>Stops candidates crossing a nested repository or submodule ownership boundary.</summary>
        private static void RejectNestedRepository(string root, string directory)
        {
            for (string current = directory; !string.Equals(current, root, PathComparison); current = Path.GetDirectoryName(current))
            {
                if (current == null) throw new IOException("Path is outside the repository.");
                if (File.Exists(Path.Combine(current, ".git")) || Directory.Exists(Path.Combine(current, ".git")))
                    throw new IOException("Nested repository or submodule is excluded: " + current);
            }
        }
    }
}
