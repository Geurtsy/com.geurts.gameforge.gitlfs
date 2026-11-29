// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God;
using QFSW.QC;
using UnityEditor;
using UnityEngine;
using UnityEngine.Scripting;

namespace Geurts.GameForge.GitLfs.Editor
{
    /// <summary>Owns automatic Edit Mode scanning and releases all work when God disables this brick.</summary>
    [Brick, Preserve]
    public sealed class GitLfsBrick : IBrick, IBrickSettingsEditor, IBrickSettingsValidation
    {
        public const string PackageId = "com.geurts.gameforge.gitlfs";
        public string Id => PackageId;
        public string DisplayName => "Geurts Game Forge Automatic Git LFS";
        public string Version => "0.1.2";
        public string[] Dependencies => new[] { BrickHost.GodId };
        public string Status { get; private set; } = "Waiting for God.";
        public bool Running => _context != null;
        public bool Busy => _work != null;
        public object Settings => GetSettings();

        private BrickContext _context;
        private GitLfsSettings _settings;
        private CancellationTokenSource _cancellation;
        private Task<string> _work;
        private string _project;
        private string _lastReported;
        private double _nextScan;
        private bool _scanRequested;
        private bool _setupRequested;

        /// <summary>Loads settings and subscribes in Edit Mode; registration itself never changes project assets.</summary>
        public void Start(BrickContext context)
        {
            _context = context;
            _settings = context.Settings.Load<GitLfsSettings>(Id);
            _settings.Owner = this;
            _project = Path.GetDirectoryName(Application.dataPath);
            _cancellation = new CancellationTokenSource();
            Status = "Not checked. New assets at or above the size limit will receive exact-file LFS rules in Edit Mode.";
            _nextScan = EditorApplication.timeSinceStartup + 2;
            EditorApplication.update += Tick;
            EditorApplication.projectChanged += ProjectChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        /// <summary>Cancels and joins owned Git work before returning, then releases subscriptions and resources.</summary>
        public void Stop()
        {
            EditorApplication.update -= Tick;
            EditorApplication.projectChanged -= ProjectChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Stop;
            EditorApplication.quitting -= Stop;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            _cancellation?.Cancel();
            try { _work?.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            catch (Exception error) { GodLog.Warning("Automatic Git LFS stopped after: " + error.GetBaseException().Message); }
            _work = null;
            _cancellation?.Dispose();
            _cancellation = null;
            _context = null;
            _scanRequested = _setupRequested = false;
            Status = "Stopped. Existing LFS rules and saved settings are retained.";
        }

        /// <summary>Validates and persists only this brick's retained project settings.</summary>
        public void Save()
        {
            GetSettings().Validate();
            // Stop in-flight work before applying an automation-off or scope change.
            _cancellation?.Cancel();
            try { _work?.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            catch (Exception error) { GodLog.Warning(error.GetBaseException().Message); }
            _work = null;
            _cancellation?.Dispose();
            _cancellation = Running ? new CancellationTokenSource() : null;
            var store = _context?.Settings ?? BrickHost.Current?.Settings;
            if (store == null) throw new InvalidOperationException("God is unavailable.");
            store.Save(Id, _settings);
            _scanRequested = false;
            _nextScan = EditorApplication.timeSinceStartup + 2;
            Status = _settings.AutomaticTracking ? "Automatic scanning enabled." : "Automatic scanning off. Manual scanning remains available while the brick is enabled.";
        }

        /// <summary>Rejects malformed, future-format or unsupported saved configuration without changing its bytes.</summary>
        /// <param name="json">Complete object payload from this brick's God-owned settings envelope.</param>
        public void ValidateSettingsJson(string json) => BrickSettingsStore.ValidateJson<GitLfsSettings>(json);

        /// <summary>Requests an explicit background scan without staging, committing or changing history.</summary>
        public void RequestScan()
        {
            RequireEditMode();
            _scanRequested = true;
        }

        /// <summary>Offers one cancel-default confirmation for repository-local LFS filters and its pre-push hook.</summary>
        public void RequestSetup()
        {
            RequireEditMode();
            if (EditorUtility.DisplayDialog("Set up Git LFS locally?",
                "Configure Git LFS filters in this project's Git repository and install its LFS pre-push hook. Existing custom hooks will not be force-replaced. Global Git settings are unchanged.",
                "Cancel", "Set up Git LFS")) return;
            _setupRequested = true;
        }

        /// <summary>Returns retained God settings and binds their read-only status and controls to this module.</summary>
        private GitLfsSettings GetSettings()
        {
            if (_settings == null) _settings = BrickHost.Current?.Settings.Load<GitLfsSettings>(Id) ?? new GitLfsSettings();
            _settings.Owner = this;
            return _settings;
        }

        /// <summary>Rejects mutations when the module is stopped or Unity is entering or running Play Mode.</summary>
        private void RequireEditMode()
        {
            if (!Running || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Enable Automatic Git LFS and return to Edit Mode first.");
        }

        /// <summary>Brings the next enabled automatic scan forward after an imported project change.</summary>
        private void ProjectChanged() { if (_settings.AutomaticTracking) _nextScan = Math.Min(_nextScan, EditorApplication.timeSinceStartup + 2); }
        /// <summary>Stops owned work before a transition leaves the current Editor execution context.</summary>
        private void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode) Stop();
        }

        /// <summary>Serializes queued setup/scans and transfers completed background results to Editor-owned status.</summary>
        private void Tick()
        {
            if (!Running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (_work != null)
            {
                if (!_work.IsCompleted) return;
                try { Report(_work.GetAwaiter().GetResult(), false); }
                catch (OperationCanceledException) { Status = "Scan cancelled."; }
                catch (Exception error) { Report(error.GetBaseException().Message, true); }
                _work = null;
                return;
            }
            bool automatic = !Application.isBatchMode && _settings.AutomaticTracking && EditorApplication.timeSinceStartup >= _nextScan;
            if (!_setupRequested && !_scanRequested && !automatic) return;
            _nextScan = EditorApplication.timeSinceStartup + Math.Max(5, _settings.ScanIntervalSeconds);
            try
            {
                bool setup = _setupRequested;
                var snapshot = _settings.Snapshot();
                var service = new GitLfsService(_project, _cancellation.Token);
                _work = Task.Run(() => setup ? service.Setup() : service.Scan(snapshot).Summary, _cancellation.Token);
                Status = setup ? "Setting up repository-local Git LFS..." : "Scanning new oversized assets...";
            }
            catch (Exception error) { Report(error.Message, true); }
            _scanRequested = _setupRequested = false;
        }

        /// <summary>Updates independent status and emits only a changed message through the shared logging owner.</summary>
        private void Report(string message, bool failed)
        {
            Status = message;
            if (message == _lastReported) return;
            _lastReported = message;
            if (failed) GodLog.Warning("Automatic Git LFS: " + message);
            else GodLog.Info("Automatic Git LFS: " + message);
        }

        /// <summary>Returns this installed module's current status without starting work.</summary>
        [ForgeCommand(FORGE_AUDIENCE.DEVELOPER)]
        [Command("GeurtsGameForge.GitLargeFileStorage.Status", "Shows automatic Git LFS status in the Editor."), Preserve]
        private static string CommandStatus() => Current().Status;

        /// <summary>Queues an enabled Edit Mode scan and directs the caller to the later completion status.</summary>
        [ForgeCommand(FORGE_AUDIENCE.DEVELOPER)]
        [Command("GeurtsGameForge.GitLargeFileStorage.Scan", "Requests an Edit Mode scan of new oversized assets. Does not stage or commit files."), Preserve]
        private static string CommandScan() { Current().RequestScan(); return "Git LFS scan requested. Use GeurtsGameForge.GitLargeFileStorage.Status for the result."; }

        /// <summary>Resolves the existing God registration without creating or enabling another module.</summary>
        private static GitLfsBrick Current()
        {
            var brick = BrickHost.Current?.Find(PackageId)?.Brick as GitLfsBrick;
            if (brick == null) throw new InvalidOperationException("Automatic Git LFS is not registered.");
            return brick;
        }
    }
}
