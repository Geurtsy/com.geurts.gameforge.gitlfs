// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace Geurts.GameForge.GitLfs.Editor
{
    /// <summary>Project-owned settings shown by God's existing Odin settings panel.</summary>
    [Serializable]
    public sealed class GitLfsSettings : IValidatedBrickSettings
    {
        [FoldoutGroup("Configuration", Expanded = true), BoxGroup("Configuration/Values", ShowLabel = false), PropertySpace(8), Tooltip("While Unity is in Edit Mode, track new oversized files in the selected asset folders. Does not stage, commit, push or rewrite history.")]
        public bool AutomaticTracking = true;

        [BoxGroup("Configuration/Values"), PropertySpace(8), LabelText("Size limit (MiB)"), MinValue(1), MaxValue(1048576), Tooltip("Track files at or above this size in MiB (1 MiB = 1,048,576 bytes). Default: 50 MiB.")]
        public int ThresholdMiB = 50;

        [BoxGroup("Configuration/Values"), PropertySpace(8), LabelText("Scan interval (seconds)"), MinValue(5), MaxValue(3600), Tooltip("Seconds between background scans; imports also request a scan. Scans run outside the Editor UI thread.")]
        public int ScanIntervalSeconds = 15;

        [BoxGroup("Configuration/Values"), PropertySpace(8), Tooltip("Project-relative asset folders, such as Assets or External. Ignored files, metadata, links and nested repositories are excluded.")]
        public string[] AssetFolders = { "Assets" };

        [NonSerialized] internal GitLfsBrick Owner;

        [ShowInInspector, DisplayAsString(false), PropertyOrder(-20), PropertySpace(8)]
        [InfoBox("$ConfigurationError", InfoMessageType.Error, nameof(HasConfigurationError))]
        [InfoBox("$ActionAvailability", InfoMessageType.Info, nameof(ActionsUnavailable))]
        public string Status => Owner?.Status ?? "Brick has not started.";

        /// <summary>Queues the same guarded service used by code extensions from the native Odin control.</summary>
        [Button("Scan new oversized assets now"), BoxGroup("Configuration/Values"), PropertySpace(8, 8), EnableIf(nameof(ActionsAvailable))]
        private void ScanNow() => Owner?.RequestScan();

        /// <summary>Configures repository-local LFS filters and hooks without force-replacing existing custom hooks.</summary>
        [Button("Set up Git LFS in this repository"), BoxGroup("Configuration/Values"), PropertySpace(8, 8), EnableIf(nameof(ActionsAvailable))]
        private void Setup() => Owner?.RequestSetup();

        [ShowInInspector, HideLabel, DisplayAsString(false)]
        [FoldoutGroup("Help"), BoxGroup("Help/Instructions", ShowLabel = false), PropertySpace(8)]
        public string Help => "Automatic Git LFS tracks new oversized assets while Unity is open in Edit Mode.\n\n" +
            "Prerequisites: Git and Git LFS on Unity's PATH, enabled God and this module. If filters are missing, use Set up Git LFS and review its confirmation. Existing custom hooks require manual integration.\n\n" +
            "Choose a size limit, interval and project-relative source folders. Assets is the default folder; ignored files, metadata, links and nested repositories are excluded. Import a large file and allow its writer to close. Scan now uses the same background service as automatic scanning.\n\n" +
            "Stage .gitattributes together with each asset in your Git client. Re-add an already staged ordinary asset when Status requests it. This module never stages, commits, pushes or rewrites history.\n\n" +
            "Disable stops owned work and retains settings and LFS rules. Settings survive updates. Committed ordinary files are not migrated. Missing tools, conflicting attributes and locked files remain visible in Status.\n\n" +
            "Code extensions use GitLfsBrick.RequestScan and the God settings interface; they retain the same Edit Mode and enabled-module guards. Full API and repair instructions are in this package's Documentation~/AIUsability.md.";

        private string ConfigurationError => ValidateSettings();
        private bool HasConfigurationError => !string.IsNullOrEmpty(ConfigurationError);
        private bool ActionsAvailable => Owner != null && Owner.Running && !EditorApplication.isPlayingOrWillChangePlaymode;
        private bool ActionsUnavailable => !ActionsAvailable;
        private string ActionAvailability => EditorApplication.isPlayingOrWillChangePlaymode
            ? "Info: Return to Edit Mode to scan or set up Git LFS."
            : "Info: Enable Automatic Git LFS in Game Forge God to use these actions. Settings and Help remain available.";

        /// <summary>Provides the same configuration admission result to God and the inline Odin status summary.</summary>
        /// <returns>An actionable invalid-value reason, or null when all settings are supported.</returns>
        public string ValidateSettings()
        {
            try { Validate(); return null; }
            catch (ArgumentException error) { return "Error: " + error.Message; }
        }

        /// <summary>Validates and copies configuration before a worker starts, avoiding concurrent UI-field reads.</summary>
        internal GitLfsSettings Snapshot()
        {
            Validate();
            return new GitLfsSettings
            {
                AutomaticTracking = AutomaticTracking, ThresholdMiB = ThresholdMiB,
                ScanIntervalSeconds = ScanIntervalSeconds, AssetFolders = (string[])AssetFolders.Clone()
            };
        }

        /// <summary>Rejects unsupported limits, intervals and source folders without repairing their values.</summary>
        internal void Validate()
        {
            if (ThresholdMiB < 1 || ThresholdMiB > 1048576) throw new ArgumentException("Size limit must be between 1 and 1,048,576 MiB.");
            if (ScanIntervalSeconds < 5 || ScanIntervalSeconds > 3600) throw new ArgumentException("Scan interval must be between 5 and 3,600 seconds.");
            if (AssetFolders == null || AssetFolders.Length == 0) throw new ArgumentException("Choose at least one project-relative asset folder.");
            foreach (string folder in AssetFolders) GitLfsService.ValidateFolder(folder);
        }
    }
}
