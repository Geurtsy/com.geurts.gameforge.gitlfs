// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.GitLfs.Editor;

/// <summary>Requests work from an existing God-owned module without creating another host or changing its lifecycle.</summary>
public static class GitLargeFileStorageRecipe
{
    /// <summary>Queues the same guarded background scan used by the module's Odin button.</summary>
    /// <param name="module">The existing module borrowed from BrickHost.Current.Find(GitLfsBrick.PackageId).Brick.</param>
    public static void RequestTrackingScan(GitLfsBrick module)
    {
        if (module == null) throw new ArgumentNullException(nameof(module));
        module.RequestScan();
    }
}
