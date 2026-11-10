// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using Geurts.GameForge.God;
using NUnit.Framework;

namespace Geurts.GameForge.GitLfs.Editor.Tests
{
    /// <summary>Exercises observable Git file/index boundaries in disposable repositories using the real installed LFS helper.</summary>
    public sealed class GitLfsTests
    {
        private string _root;
        private GitLfsService _service;
        private GitLfsSettings _settings;

        /// <summary>Configures repository-local LFS filters and hooks without force-replacing existing custom hooks.</summary>
        [SetUp]
        public void Setup()
        {
            _root = Path.Combine(Path.GetTempPath(), "Geurts Git LFS " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_root, "Assets"));
            Git("init");
            Git("config", "user.email", "fixture@example.invalid");
            Git("config", "user.name", "Isolated fixture");
            _service = new GitLfsService(_root, CancellationToken.None);
            _service.Setup();
            _settings = new GitLfsSettings { ThresholdMiB = 1 };
        }

        /// <summary>Deletes only the disposable repository created by this fixture after each independent workflow.</summary>
        [TearDown]
        public void Cleanup()
        {
            if (!Directory.Exists(_root)) return;
            foreach (string file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_root, true);
        }

        /// <summary>Verifies literal Unicode/glob paths and real LFS staging while preserving the working asset and unstaged index.</summary>
        [Test]
        public void TracksExactOversizedFileAndStagingCreatesRealLfsPointer()
        {
            Asset("Assets/large [1] café.bin");
            Asset("Assets/large 1 café.bin", 10);
            var report = Scan();
            Assert.That(report.Tracked, Is.EqualTo(new[] { "Assets/large [1] café.bin" }));
            Assert.That(Git("check-attr", "filter", "--", "Assets/large 1 café.bin"), Does.Contain("unspecified"));
            Assert.That(Git("diff", "--cached", "--name-only"), Is.Empty, "Scanner must not stage anything.");
            Git("add", "--", ".gitattributes", "Assets/large [1] café.bin");
            Assert.That(Git("show", ":Assets/large [1] café.bin"), Does.StartWith("version https://git-lfs.github.com/spec/v1\n"));
            Assert.That(new FileInfo(Path.Combine(_root, "Assets/large [1] café.bin")).Length, Is.EqualTo(1048576));
        }

        /// <summary>Checks retained user rules and byte-identical repeat scans after the initial LFS rule addition.</summary>
        [Test]
        public void RepeatScanKeepsAttributesBytesAndSkipsExistingLfsRules()
        {
            File.WriteAllText(Path.Combine(_root, ".gitattributes"), "# User rule\n*.txt text eol=lf\n");
            Asset("Assets/large.bin");
            Scan();
            byte[] first = File.ReadAllBytes(Path.Combine(_root, ".gitattributes"));
            Assert.That(Scan().Tracked, Is.Empty);
            Assert.That(File.ReadAllBytes(Path.Combine(_root, ".gitattributes")), Is.EqualTo(first));
            Assert.That(File.ReadAllText(Path.Combine(_root, ".gitattributes")).Replace("\r\n", "\n"), Does.Contain("# User rule\n*.txt text eol=lf\n"));
        }

        /// <summary>Proves that size, ignore, metadata and selected-folder boundaries prevent unintended rules.</summary>
        [Test]
        public void IgnoresSmallIgnoredMetadataAndOutOfScopeFiles()
        {
            File.WriteAllText(Path.Combine(_root, ".gitignore"), "Assets/ignored.bin\n");
            Asset("Assets/ignored.bin"); Asset("Assets/large.bin.meta");
            Asset("Assets/small.bin", 1048575); Asset("Elsewhere/large.bin");
            Assert.That(Scan().Oversized, Is.Zero);
            Assert.That(File.Exists(Path.Combine(_root, ".gitattributes")), Is.False);
        }

        /// <summary>Retains an ordinary staged snapshot and requires explicit re-addition before pointer conversion.</summary>
        [Test]
        public void StagedOrdinaryAssetIsReportedWithoutChangingItsSnapshot()
        {
            Asset("Assets/staged.bin"); Git("add", "--", "Assets/staged.bin");
            string before = Git("ls-files", "--stage");
            var report = Scan();
            Assert.That(report.Restage, Is.EqualTo(new[] { "Assets/staged.bin" }));
            Assert.That(Git("ls-files", "--stage"), Is.EqualTo(before));
            Git("add", "--", "Assets/staged.bin");
            Assert.That(Scan().Restage, Is.Empty);
        }

        /// <summary>Checks that already committed ordinary contents never enter the automatic new-file path.</summary>
        [Test]
        public void CommittedOrdinaryFilesAreNotMigrated()
        {
            Asset("Assets/committed.bin"); Git("add", "--", "Assets/committed.bin"); Git("commit", "-m", "fixture");
            Assert.That(Scan().Oversized, Is.Zero);
            Assert.That(File.Exists(Path.Combine(_root, ".gitattributes")), Is.False);
        }

        /// <summary>Checks canonical repository-relative rules when Unity is a subdirectory of a larger Git tree.</summary>
        [Test]
        public void NestedUnityProjectWritesRepositoryRootRuleOnly()
        {
            Asset("Game/Assets/large.bin");
            var service = new GitLfsService(Path.Combine(_root, "Game"), CancellationToken.None);
            Assert.That(service.Scan(_settings, false).Tracked, Is.EqualTo(new[] { "Game/Assets/large.bin" }));
            Assert.That(File.Exists(Path.Combine(_root, "Game/.gitattributes")), Is.False);
        }

        /// <summary>Exercises an explicitly selected external source folder through the same discovery service.</summary>
        [Test]
        public void NewFolderScopeIsConfigurable()
        {
            Asset("External/large.bin"); _settings.AssetFolders = new[] { "External" };
            Assert.That(Scan().Tracked, Is.EqualTo(new[] { "External/large.bin" }));
        }

        /// <summary>Checks the settling delay before an eligible recent file receives an automatic rule.</summary>
        [Test]
        public void FreshFileWaitsBeforeAutomaticTracking()
        {
            Asset("Assets/copying.bin");
            Assert.That(_service.Scan(_settings).Tracked, Is.Empty);
            File.SetLastWriteTimeUtc(Path.Combine(_root, "Assets/copying.bin"), DateTime.UtcNow.AddSeconds(-5));
            Assert.That(_service.Scan(_settings).Tracked.Count, Is.EqualTo(1));
        }

        /// <summary>Retains an open writer's file and retries it after exclusive access becomes available.</summary>
        [Test]
        public void ActiveWriterWaitsUntilNextScan()
        {
            Asset("Assets/writing.bin");
            using (File.Open(Path.Combine(_root, "Assets/writing.bin"), FileMode.Open, FileAccess.Write, FileShare.Read))
            {
                var report = Scan();
                Assert.That(report.Tracked, Is.Empty);
                Assert.That(report.Warnings.Count, Is.EqualTo(1));
            }
            Assert.That(Scan().Tracked.Count, Is.EqualTo(1));
        }

        /// <summary>Rejects unconfigured clean filters without creating a misleading tracking rule.</summary>
        [Test]
        public void MissingFiltersFailWithoutCreatingAttributes()
        {
            Git("config", "filter.lfs.required", "false"); Asset("Assets/large.bin");
            Assert.Throws<IOException>(() => Scan());
            Assert.That(File.Exists(Path.Combine(_root, ".gitattributes")), Is.False);
        }

        /// <summary>Checks cancellation admission before any helper or repository mutation starts.</summary>
        [Test]
        public void CancellationBeforeScanHasNoEffects()
        {
            Asset("Assets/large.bin");
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.Throws<OperationCanceledException>(() => new GitLfsService(_root, cancellation.Token).Scan(_settings, false));
            }
            Assert.That(File.Exists(Path.Combine(_root, ".gitattributes")), Is.False);
        }

        /// <summary>Checks prompt cancellation of a real hidden Windows helper instead of waiting for its normal lifetime.</summary>
        [Test]
        public void CancelsAnInFlightHelperPromptly()
        {
            if (Path.DirectorySeparatorChar != '\\') Assert.Ignore("Windows process-tree cancellation check.");
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.CancelAfter(500);
                var timer = Stopwatch.StartNew();
                Assert.Throws<OperationCanceledException>(() => GitProcess.RunExecutable(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell/v1.0/powershell.exe"),
                    _root, cancellation.Token, "-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 120"));
                Assert.That(timer.Elapsed.TotalSeconds, Is.LessThan(10));
            }
        }

        /// <summary>Proves that a conflicting custom pre-push hook is not force-replaced during local setup.</summary>
        [Test]
        public void CustomPrePushHookIsRetainedOnSetupFailure()
        {
            string hook = Path.Combine(_root, ".git/hooks/pre-push");
            const string contents = "#!/bin/sh\necho custom-hook\n";
            File.WriteAllText(hook, contents);
            Assert.Throws<IOException>(() => _service.Setup());
            Assert.That(File.ReadAllText(hook), Is.EqualTo(contents));
        }

        /// <summary>Rejects custom hook locations without creating files in that separate ownership directory.</summary>
        [Test]
        public void CustomHooksPathIsNotWrittenBySetup()
        {
            string directory = Path.Combine(_root, "CustomHooks");
            Git("config", "core.hooksPath", directory);
            Assert.Throws<IOException>(() => _service.Setup());
            Assert.That(Directory.Exists(directory), Is.False);
        }

        /// <summary>Checks that a nested Git owner receives no rule in its parent repository.</summary>
        [Test]
        public void NestedRepositoryIsExcluded()
        {
            Asset("Assets/Nested/large.bin");
            GitProcess.Run(Path.Combine(_root, "Assets/Nested"), CancellationToken.None, "init").RequireSuccess();
            Assert.That(Scan().Tracked, Is.Empty);
            Assert.That(File.Exists(Path.Combine(_root, ".gitattributes")), Is.False);
        }

        /// <summary>Reports an ineffective root rule while preserving the higher-priority user attribute definition.</summary>
        [Test]
        public void NestedAttributeOverrideReportsFailureAndKeepsUserRule()
        {
            Asset("Assets/large.bin");
            const string rule = "*.bin -filter\n";
            File.WriteAllText(Path.Combine(_root, "Assets/.gitattributes"), rule);
            Assert.Throws<IOException>(() => Scan());
            Assert.That(File.ReadAllText(Path.Combine(_root, "Assets/.gitattributes")), Is.EqualTo(rule));
        }

        /// <summary>Exercises invalid folder boundaries before discovery and filesystem mutation.</summary>
        [TestCase("../outside")]
        [TestCase("Assets/../External")]
        [TestCase("Library")]
        [TestCase("Packages")]
        [TestCase(".git")]
        [TestCase("Assets\\Art")]
        [TestCase("/Assets")]
        public void RejectsUnsafeAssetScopes(string folder)
        {
            _settings.AssetFolders = new[] { folder };
            Assert.Throws<ArgumentException>(() => Scan());
        }

        /// <summary>Checks actual God disable/enable guards and retained authored limits without active work after stop.</summary>
        [Test]
        public void DisableAndEnableRetainSettingsAndReleaseWork()
        {
            using (var registry = new BrickRegistry(new BrickSettingsStore(Path.Combine(_root, "Settings"))))
            {
                registry.Register(new TestGod());
                var brick = new GitLfsBrick(); registry.Register(brick);
                Assert.That(brick.Running, Is.True);
                var settings = (GitLfsSettings)brick.Settings;
                settings.ThresholdMiB = 72; settings.AutomaticTracking = false; brick.Save();
                registry.SetEnabled(brick.Id, false);
                Assert.That(brick.Running || brick.Busy, Is.False);
                Assert.Throws<InvalidOperationException>(brick.RequestScan);
                registry.SetEnabled(brick.Id, true);
                Assert.That(((GitLfsSettings)brick.Settings).ThresholdMiB, Is.EqualTo(72));
                Assert.That(((GitLfsSettings)brick.Settings).AutomaticTracking, Is.False);
                brick.Stop(); brick.Stop();
            }
        }

        /// <summary>Finds eligible new oversized assets, adds literal attributes and reports ordinary staged snapshots for re-addition.</summary>
        private GitLfsReport Scan() => _service.Scan(_settings, false);
        /// <summary>Runs a checked Git command only within this disposable fixture's repository.</summary>
        private string Git(params string[] arguments) => GitProcess.Run(_root, CancellationToken.None, arguments).RequireSuccess();
        /// <summary>Creates bounded synthetic source bytes below this fixture's explicit temporary root.</summary>
        private void Asset(string path, long length = 1048576)
        {
            string full = Path.Combine(_root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            using (var file = File.Create(full)) file.SetLength(length);
        }

        /// <summary>Minimal lifecycle prerequisite for isolated module settings and shutdown checks.</summary>
        private sealed class TestGod : IBrick
        {
            public string Id => BrickHost.GodId;
            public string DisplayName => "Test God";
            public string Version => "0.3.0";
            public string[] Dependencies => Array.Empty<string>();
            /// <summary>Accepts the fixture God lifecycle without acquiring resources or creating project content.</summary>
            public void Start(BrickContext context) { }
            /// <summary>Releases the fixture provider without modifying retained configuration.</summary>
            public void Stop() { }
        }
    }
}
