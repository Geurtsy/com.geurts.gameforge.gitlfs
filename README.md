# Geurts Game Forge Automatic Git LFS

Release 0.1.3. Editor-only oversized-asset tracking for Git repositories. Use it to add literal LFS rules for new untracked or staged-added source assets while Unity is open in Edit Mode. It never stages, commits, pushes, migrates committed files or updates packages.

Read the [AI usage task table](Documentation~/AIUsability.md) for supported setup, normal use and verification; read [API and settings repair](Documentation~/API.md) only for those tasks. Maintainers use the separate [release gate](Documentation~/ReleaseValidation.md).

Install the current released Git source selected by the [authoritative Catalogue](https://github.com/Geurtsy/GeurtsGameForge_Commandments/blob/main/GeurtsTechniques/GeurtsBrickCatalogue.json) through **Game Forge God → Refresh catalogue → Automatic Git LFS → Install**. Do not substitute a local source folder. This owner requires God 0.44.3 or newer, Git/Git LFS on Unity's PATH and separately licensed Odin Inspector and Quantum Console. Minimum Editor: 6000.6.3f1; validation records each tested patch separately.

Default configuration: automatic tracking on, threshold 50 MiB inclusive, `Assets` only, scan interval 15 seconds. Project imports request an earlier scan. Each scan resolves the repository root and project location in one local Git call. Stage `.gitattributes` together with assets in the normal Git client. Re-add a staged ordinary asset when status requests it. Existing LFS rules remain after disabling or removing the module.

`ForgeCapabilities.json` declares this release's real features and empty generic-operation set. Direct Editor APIs and Odin controls share guards and cleanup; there is no runtime host, generic operation provider, remote upload or automatic migration.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.gitlfs",
  "packageVersion": "0.1.3",
  "dependencies": {
    "com.geurts.gameforge.god": "0.44.3"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
