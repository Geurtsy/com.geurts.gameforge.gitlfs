// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.GitLfs.Editor.Tests
{
    /// <summary>Measures the repository admission path in a marked release fixture using the real Git helper.</summary>
    public sealed class GitLfsRepositoryProbe
    {
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Compares root and nested resolution and records matched Windows Unity samples.</summary>
        [Test]
        public void ResolvesRootAndNestedProjectInOneProbe()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            Assert.That(File.Exists(Path.Combine(projectRoot, "GitLfsValidation.marker")), Is.True);
            string root = Path.Combine(projectRoot, "Evidence", "RepositoryProbe");
            string nested = Path.Combine(root, "Unity project \u00e9");
            Directory.CreateDirectory(Path.Combine(root, "Assets"));
            Directory.CreateDirectory(Path.Combine(nested, "Assets"));
            GitProcess.Run(root, CancellationToken.None, "init", "--quiet", "--template=").RequireSuccess();

            var repository = typeof(GitLfsService).GetMethod("Repository", InstanceMembers);
            var canonicalProject = typeof(GitLfsService).GetField("_project", InstanceMembers);
            var rootService = new GitLfsService(root, CancellationToken.None);
            Assert.That((string)repository.Invoke(rootService, null), Is.EqualTo(root).IgnoreCase);
            Assert.That((string)canonicalProject.GetValue(rootService), Is.EqualTo(root).IgnoreCase);

            var nestedService = new GitLfsService(nested, CancellationToken.None);
            var current = (Func<string>)repository.CreateDelegate(typeof(Func<string>), nestedService);
            Func<string> released = () => ReleasedRepository(nested);
            Assert.That(current(), Is.EqualTo(released()).IgnoreCase);
            Assert.That((string)canonicalProject.GetValue(nestedService), Is.EqualTo(nested).IgnoreCase);
            for (int sample = 0; sample < 7; sample++)
            {
                long before;
                long after;
                if (sample % 2 == 0)
                {
                    before = Measure(released, root);
                    after = Measure(current, root);
                }
                else
                {
                    after = Measure(current, root);
                    before = Measure(released, root);
                }
                UnityEngine.Debug.Log($"forge-lfs-repository,{sample},{before},{after},{Stopwatch.Frequency}");
            }
        }

        /// <summary>Executes the released three-query sequence through the same hidden Git process and path checks.</summary>
        private static string ReleasedRepository(string project)
        {
            GitLfsService.SafePath(project, "Assets");
            string root = GitProcess.Run(project, CancellationToken.None, "rev-parse", "--show-toplevel").RequireSuccess().TrimEnd('\r', '\n');
            root = Path.GetFullPath(root).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);
            string prefix = GitProcess.Run(project, CancellationToken.None, "rev-parse", "--show-prefix").RequireSuccess().TrimEnd('\r', '\n', '/');
            GitLfsService.SafePath(root, prefix);
            if (GitProcess.Run(root, CancellationToken.None, "rev-parse", "--is-inside-work-tree").RequireSuccess().Trim() != "true")
                throw new IOException("A non-bare Git working tree is required.");
            return root;
        }

        /// <summary>Measures one checked repository resolution and confirms its resulting identity.</summary>
        private static long Measure(Func<string> resolve, string expected)
        {
            long start = Stopwatch.GetTimestamp();
            string actual = resolve();
            long elapsed = Stopwatch.GetTimestamp() - start;
            Assert.That(actual, Is.EqualTo(expected).IgnoreCase);
            return elapsed;
        }
    }
}
