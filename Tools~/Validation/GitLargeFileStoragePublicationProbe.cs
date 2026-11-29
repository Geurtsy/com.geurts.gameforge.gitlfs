// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Geurts.GameForge.GitLfs.Editor;
using Geurts.GameForge.God;
using Geurts.GameForge.God.Editor;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

/// <summary>Exercises the real Git-installed owner in marked disposable projects without desktop input or live-project mutation.</summary>
public static class GitLargeFileStoragePublicationProbe
{
    private static string _root;
    private static string _evidence;
    private static int _checks;

    /// <summary>Runs source-bound native recipe, settings and capability checks, then exits with its real outcome.</summary>
    public static async void Run()
    {
        _root = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
        string fixture = Path.GetFullPath(Argument("-lfsFixtureRoot")).Replace('\\', '/').TrimEnd('/');
        string marker = Path.Combine(_root, "GitLfsValidation.marker");
        if (!string.Equals(_root, fixture, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(marker) || File.ReadAllText(marker).Trim() != "Geurts disposable Git LFS publication validation")
            throw new InvalidOperationException("This probe requires its explicitly named and marked disposable project.");
        _evidence = Path.GetFullPath(Argument("-lfsEvidence")).Replace('\\', '/');
        if (!_evidence.StartsWith(_root + "/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep probe evidence inside the disposable project.");
        Directory.CreateDirectory(_evidence);
        int exit = 1;
        try
        {
            var installed = PackageInfo.FindForAssembly(typeof(GitLfsBrick).Assembly);
            Require(installed.source == UnityEditor.PackageManager.PackageSource.Git && installed.version == "0.1.2" &&
                installed.git.hash == Argument("-lfsExpectedCommit"), "Expected the exact Git-installed release candidate.");
            await WaitUntil(() => BrickHost.Current?.Find(GitLfsBrick.PackageId)?.Brick is GitLfsBrick, "God registration");
            var module = (GitLfsBrick)BrickHost.Current.Find(GitLfsBrick.PackageId).Brick;
            Require(module.Running, "God must start the installed module.");
            Require(ForgeOperations.Discover(GitLfsBrick.PackageId).Count == 0, "The actual generic operation set must match the empty declaration.");

            // Configure through the same retained object drawn by the native Odin panel.
            var settings = (GitLfsSettings)module.Settings;
            settings.AutomaticTracking = false;
            settings.ThresholdMiB = 1;
            settings.ScanIntervalSeconds = 15;
            settings.AssetFolders = new[] { "Assets/_Project/Testing" };
            module.Save();
            Require(settings.ValidateSettings() == null, "Valid configuration must be admitted.");
            VerifyDamagedSettings(module);

            // The marked fixture's Git repository and filter setup are owned by validation, never a live project.
            Require(Directory.Exists(_root + "/.git"), "Create the disposable repository explicitly before the probe.");
            Require(string.IsNullOrWhiteSpace(Git("remote")) && string.IsNullOrWhiteSpace(Git("diff", "--cached", "--name-only")),
                "The probe requires a disposable Git repository with no remote and an empty index.");
            Git("lfs", "install", "--local");
            CreateAssetFolders();
            string relative = "Assets/_Project/Testing/Oversized [1].bin";
            string absolute = _root + "/" + relative;
            using (var stream = new FileStream(absolute, FileMode.CreateNew, FileAccess.Write, FileShare.None)) stream.SetLength(1048576);
            File.SetLastWriteTimeUtc(absolute, DateTime.UtcNow.AddSeconds(-5));
            AssetDatabase.ImportAsset(relative, ImportAssetOptions.ForceSynchronousImport);

            // Exercise the actual Odin scan callback, then the documented extension path against the same service.
            typeof(GitLfsSettings).GetMethod("ScanNow", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(settings, null);
            await WaitUntil(() => File.Exists(_root + "/.gitattributes") && !module.Busy && module.Status.StartsWith("Found ", StringComparison.Ordinal), "native scan completion");
            Require(Git("check-attr", "filter", "--", relative).Contains("filter: lfs"), "The effective literal rule must use LFS.");
            Require(Git("diff", "--cached", "--name-only").Length == 0, "Tracking must not stage a snapshot.");
            GitLargeFileStorageRecipe.RequestTrackingScan(module);
            await WaitUntil(() => module.Busy, "recipe queued work");
            await WaitUntil(() => !module.Busy, "recipe completion");
            Git("add", "--", ".gitattributes", relative);
            Require(Git("show", ":" + relative).StartsWith("version https://git-lfs.github.com/spec/v1\n", StringComparison.Ordinal), "Real LFS staging must produce a pointer.");
            Require(new FileInfo(absolute).Length == 1048576, "Working asset bytes must remain intact.");

            BrickHost.Current.SetEnabled(GitLfsBrick.PackageId, false);
            Require(!module.Running && !module.Busy, "Disable must stop all owned work.");
            bool refused = false;
            try { module.RequestScan(); } catch (InvalidOperationException) { refused = true; }
            Require(refused, "A disabled module must reject scan mutation.");
            BrickHost.Current.SetEnabled(GitLfsBrick.PackageId, true);
            settings = (GitLfsSettings)module.Settings;
            Require(settings.ThresholdMiB == 1 && !settings.AutomaticTracking, "Enable must retain authored settings.");

            // The separately published local catalogue is read as data without a remote check.
            string cataloguePath = Argument("-lfsCatalogue");
            var catalogue = BrickCatalogue.Parse(File.ReadAllText(cataloguePath));
            var available = BrickInventory.Merge(catalogue, PackageInfo.GetAllRegisteredPackages().Where(package => package.name != GitLfsBrick.PackageId)).Single(entry => entry.Id == GitLfsBrick.PackageId);
            Require(available.PackageState == PACKAGE_STATE.AVAILABLE && !available.IsPlanned && available.Catalogue.sourceKind == "git", "God must admit the released Git catalogue entry as Available after strict parsing.");
            string resolved = installed.git.hash;
            var result = new
            {
                passed = true, checks = _checks, failed = 0, unityVersion = Application.unityVersion,
                packageVersion = installed.version, sourceKind = installed.source.ToString(), resolvedPackageHash = resolved,
                godVersion = PackageInfo.FindForAssembly(typeof(BrickHost).Assembly).version,
                operationCount = ForgeOperations.Discover(GitLfsBrick.PackageId).Count,
                recipeCompiled = true, recipeExecuted = true, nativeOdinCallbackExecuted = true,
                catalogueSource = cataloguePath, availableState = available.PackageState.ToString(),
                graphics = SystemInfo.graphicsDeviceType.ToString(), pixelsPerPoint = EditorGUIUtility.pixelsPerPoint,
                darkHostSkin = EditorGUIUtility.isProSkin,
                unverified = new[] { "Physical desktop interaction", "Other display scales/skins", "Remote LFS upload", "Player and non-Windows behavior" }
            };
            File.WriteAllText(Path.Combine(_evidence, "native.json"), JsonConvert.SerializeObject(result, Formatting.Indented));
            exit = 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(_evidence, "native.json"), JsonConvert.SerializeObject(new { passed = false, checks = _checks, error = error.ToString() }, Formatting.Indented));
        }
        finally { EditorApplication.Exit(exit); }
    }

    /// <summary>Proves strict settings rejection while retaining the exact invalid file for manual repair.</summary>
    private static void VerifyDamagedSettings(GitLfsBrick module)
    {
        string directory = _root + "/Evidence/SettingsAdmission";
        Directory.CreateDirectory(directory);
        string path = directory + "/" + GitLfsBrick.PackageId + ".json";
        string raw = JsonConvert.SerializeObject(new { id = GitLfsBrick.PackageId, enabled = true, json = "{\"ThresholdMiB\":0}" });
        File.WriteAllText(path, raw);
        var store = new BrickSettingsStore(directory);
        store.RegisterValidation(GitLfsBrick.PackageId, module.ValidateSettingsJson);
        bool refused = false;
        try { store.Load<GitLfsSettings>(GitLfsBrick.PackageId); } catch (InvalidDataException) { refused = true; }
        Require(refused && File.ReadAllText(path) == raw, "Invalid saved limits must block without rewriting bytes.");
        refused = false;
        try { module.ValidateSettingsJson("{\"ThresholdMiB\":\"wrong_type\"}"); } catch (InvalidDataException) { refused = true; }
        Require(refused, "Typed settings must reject incompatible JSON values.");
    }

    /// <summary>Creates only missing fixture asset parents through supported Unity APIs, refusing numbered substitutes.</summary>
    private static void CreateAssetFolders()
    {
        string parent = "Assets";
        foreach (string child in new[] { "_Project", "Testing" })
        {
            string expected = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(expected))
                Require(AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(parent, child)) == expected, "Unexpected fixture asset-folder identity.");
            parent = expected;
        }
    }

    /// <summary>Waits for a bounded actual Editor predicate without blocking Unity's synchronization context.</summary>
    private static async Task WaitUntil(Func<bool> condition, string phase)
    {
        var timer = Stopwatch.StartNew();
        while (!condition())
        {
            if (timer.Elapsed.TotalSeconds > 45) throw new TimeoutException("Validation phase timed out: " + phase);
            await Task.Delay(50);
        }
    }

    /// <summary>Runs checked Git operations only inside the explicitly marked disposable repository.</summary>
    private static string Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git", string.Join(" ", arguments.Select(argument => "\"" + argument.Replace("\"", "\\\"") + "\"")))
        { WorkingDirectory = _root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
        start.EnvironmentVariables["GCM_INTERACTIVE"] = "Never";
        using (var process = Process.Start(start))
        {
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(30000)) { process.Kill(); throw new TimeoutException("Fixture Git command timed out."); }
            string text = output.GetAwaiter().GetResult();
            if (process.ExitCode != 0) throw new IOException(error.GetAwaiter().GetResult());
            return text;
        }
    }

    /// <summary>Reads a required task-owned command-line path supplied by the validation launcher.</summary>
    private static string Argument(string name)
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, name);
        if (index < 0 || index + 1 >= arguments.Length) throw new ArgumentException("Missing validation argument: " + name);
        return arguments[index + 1];
    }

    /// <summary>Records a concrete successful acceptance check or stops with its actionable failure.</summary>
    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
        _checks++;
    }
}
