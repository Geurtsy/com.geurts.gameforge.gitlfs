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
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

/// <summary>Exercises the real Git-installed owner in marked disposable projects without desktop input or live-project mutation.</summary>
public static class GitLargeFileStoragePublicationProbe
{
    private static string _root;
    private static string _evidence;
    private static int _checks;

    /// <summary>Runs source-bound native recipe, settings, capability and rendered-authoring acceptance, then exits with its real outcome.</summary>
    public static async void Run()
    {
        _root = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
        if (!new[] { "C:/glv3", "C:/glv8" }.Contains(_root) || !File.Exists(_root + "/GitLfsValidation.marker"))
            throw new InvalidOperationException("This probe is restricted to its explicitly marked disposable roots.");
        _evidence = Argument("-lfsEvidence");
        Directory.CreateDirectory(_evidence);
        int exit = 1;
        try
        {
            var installed = PackageInfo.FindForAssembly(typeof(GitLfsBrick).Assembly);
            Require(installed.source == UnityEditor.PackageManager.PackageSource.Git && installed.version == "0.1.1", "Expected Git-installed release candidate.");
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
            Git("lfs", "install", "--local");
            CreateAssetFolders();
            string relative = "Assets/_Project/Testing/Oversized [1].bin";
            string absolute = _root + "/" + relative;
            using (var stream = File.Create(absolute)) stream.SetLength(1048576);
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

            await RenderSettings(settings, 760);
            await RenderSettings(settings, 560);
            string[] validFolders = settings.AssetFolders;
            settings.AssetFolders = new[] { "../outside" };
            await RenderSettings(settings, 560, "invalid");
            settings.AssetFolders = validFolders;

            // The candidate catalogue is data only. A separate post-publication pass may request actual remote metadata.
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

    /// <summary>Renders an owned native settings view using God's canonical theme without OS input injection.</summary>
    private static async Task RenderSettings(GitLfsSettings settings, int width, string state = "normal")
    {
        var window = ScriptableObject.CreateInstance<GitLargeFileStorageValidationWindow>();
        try
        {
            window.Settings = settings;
            window.Show();
            window.minSize = new Vector2(width, 1000);
            window.maxSize = new Vector2(width, 1000);
            window.position = new Rect(40, 40, width, 1000);
            for (int frame = 0; frame < 15; frame++) { window.Repaint(); await Task.Delay(50); }
            Require(Math.Abs(window.position.width - width) < 1, "The captured native view must have the requested width.");
            window.Capture(Path.Combine(_evidence, "settings_" + width + "_" + state + ".png"));
            Require(string.IsNullOrEmpty(window.DrawFailure), "Native Odin controls must draw successfully: " + window.DrawFailure);
        }
        finally { window.Close(); }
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

/// <summary>Task-owned native render fixture for the exact Odin settings tree displayed by God's existing settings host.</summary>
public sealed class GitLargeFileStorageValidationWindow : EditorWindow
{
    public GitLfsSettings Settings;
    public string DrawFailure;
    private ForgeEditorTheme _theme;
    private PropertyTree _tree;
    private Vector2 _scroll;

    /// <summary>Draws the real editable settings and expanded Help using the canonical scoped theme.</summary>
    private void OnGUI()
    {
        if (Settings == null) return;
        try
        {
            EditorGUI.DrawRect(new Rect(Vector2.zero, position.size), ForgeEditorTheme.Background);
            if (_theme == null) _theme = new ForgeEditorTheme();
            if (_tree == null)
            {
                _tree = PropertyTree.Create(Settings);
                foreach (var property in _tree.EnumerateTree()) property.State.Expanded = true;
            }
            using (_theme.Scope())
            {
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                GUILayout.Space(ForgeEditorTheme.RowGap);
                using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(12, 12, 12, 12) }))
                {
                    GUILayout.Label("Automatic Git LFS", EditorStyles.boldLabel);
                    GUILayout.Space(ForgeEditorTheme.SectionGap);
                    _tree.Draw(false);
                }
                EditorGUILayout.EndScrollView();
            }
        }
        catch (Exception error) { DrawFailure = error.ToString(); }
    }

    /// <summary>Captures this owned view's actual render target and rejects blank output; it never reads the user's desktop.</summary>
    public void Capture(string path)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        object parent = typeof(EditorWindow).GetField("m_Parent", flags).GetValue(this);
        var render = new RenderTexture((int)position.width, (int)position.height, 0);
        var previous = RenderTexture.active;
        Texture2D pixels = null;
        try
        {
            render.Create();
            parent.GetType().GetMethod("GrabPixels", flags).Invoke(parent, new object[] { render, new Rect(0, 0, position.width, position.height) });
            RenderTexture.active = render;
            pixels = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0); pixels.Apply();
            var colors = pixels.GetPixels32();
            if (colors.Count(color => color.r > 100 && color.g > 100 && color.b > 100) < 200)
                throw new InvalidOperationException("Native settings render was blank.");
            if (SystemInfo.graphicsUVStartsAtTop)
            {
                var source = pixels.GetPixels(); var flipped = new Color[source.Length];
                for (int row = 0; row < render.height; row++) Array.Copy(source, row * render.width, flipped, (render.height - row - 1) * render.width, render.width);
                pixels.SetPixels(flipped); pixels.Apply();
            }
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (pixels) DestroyImmediate(pixels);
            DestroyImmediate(render);
        }
    }

    /// <summary>Releases only the fixture's owned Odin tree and temporary shared theme resources.</summary>
    private void OnDisable() { _tree?.Dispose(); _theme?.Dispose(); }
}
