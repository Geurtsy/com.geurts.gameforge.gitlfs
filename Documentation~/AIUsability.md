# Automatic Git LFS AI usage

Release 0.1.1. Package `com.geurts.gameforge.gitlfs`, owning source [com.geurts.gameforge.gitlfs](https://github.com/Geurtsy/com.geurts.gameforge.gitlfs). Availability and the immutable current install pin come only from the Commandments Catalogue. A declaration is not installed readiness.

| Task | Minimum reading |
|---|---|
| Select/install/configure and track new assets | This guide |
| Code extension or invalid saved settings | [API and repair](API.md) |
| Source release acceptance | [Release validation](ReleaseValidation.md), maintainers only |

## Prerequisites and normal Editor recipe

Use the Catalogue's released God and required Compatibility prerequisite. This package requires God 0.44.3 or newer, Unity 6000.6.3f1 or newer, licensed Odin Inspector and Quantum Console, and `git` plus `git-lfs` on Unity's PATH. Forge project preparation separately retains the Commandments Steamworks.NET prerequisite; this Editor-only module has no Steam/native dependency or optional peer dependency.

1. Explicitly refresh **Tools → Geurts Game Forge → Game Forge God**, locate **Automatic Git LFS**, review its metadata and select **Install**. Verify the resolved package source is Git, the expected version/commit and successful compilation. This is not permission to install into another project.
2. Enable the installed module, expand its settings and inspect **Status** and **Configuration**. The existing God panel supplies the canonical theme. **Help** is local and read-only; no user-written code is needed for normal use.
3. If filters are missing, select **Set up Git LFS in this repository** and review its cancel-default confirmation. The action configures local filters and the pre-push hook without force replacement or global configuration. Custom `core.hooksPath` needs manual integration in the owning repository; setup failures can leave filters configured while retaining the conflicting hook.
4. For a small verification, set the limit to 1 MiB and keep `Assets` selected. Add a new asset at or above that size, close its writer and wait at least two seconds. The next automatic scan or **Scan new oversized assets now** adds a literal repository-relative rule. Restore the intended production limit afterward.
5. Inspect `.gitattributes`, then stage it together with that asset through the normal Git client. Git LFS creates its pointer during staging. An already staged ordinary asset is reported for re-addition; the scanner never replaces its staged snapshot. Inspect staged contents before committing.

Automatic scans run only in idle Edit Mode and are off in batch mode. Closing Unity delays detection. This is not a pre-commit guard. Small/ignored files, `.meta`, hidden paths, links and nested repositories are excluded. Source folders are project-relative; package/generated/settings directories are rejected. A Unity project inside a larger Git repository writes the root repository's rule with the full project prefix.

## Lifecycle, settings and verification

God owns module startup/shutdown and the JSON envelope at `ProjectSettings/GeurtsGameForge/com.geurts.gameforge.gitlfs.json`. Disable cancels and joins work, removes callbacks and retains configuration. Enable reads retained settings. Update preserves settings. Confirmed removal deletes only the owning settings file through God; existing repository rules remain necessary and are retained. Editor assembly/Git operations do not enter players; God's generic build-default export may still include the installed settings record.

Status reports unverified, running, results and actionable failures independently of optional Diagnostics. Scans serialize work, respect file writers, cancel on stop/reload/Play Mode and use a 30-second command bound. Windows cancellation stops owned helper processes. Attribute overrides or conflicts fail visibly; Git LFS can normalize attribute line endings. A partial rule change is retained and never called a rollback.

Success means the intended exact-file attribute is effective and normal Git staging produces an LFS pointer while the working asset remains intact. Failure means inspect Status and the named prerequisites/attributes; do not infer success from an absent log. No remote upload, storage quota, player or non-Windows acceptance is claimed.

## Code extension

Borrow the existing module from God's `BrickHost.Current` registry; never construct another game host. The compile-checked recipe below queues the same service as the Odin button. Read Status later for completion. Disabled modules and Play Mode reject mutation requests. [API details](API.md) retain exact types and settings validation.

<!-- GEURTS-EXAMPLE: Tools~/Examples/TrackingRecipe.cs -->
```csharp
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
```

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.gitlfs",
  "packageVersion": "0.1.1",
  "dependencies": {
    "com.geurts.gameforge.god": "0.44.3"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
