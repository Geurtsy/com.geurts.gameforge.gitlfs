# Automatic Git LFS API and settings repair

Release 0.1.4. Namespace `Geurts.GameForge.GitLfs.Editor`, assembly `Geurts.GameForge.GitLfs.Editor`. Keep this assembly out of player code. Exact public names retain their existing acronym spelling; the package identity is a fixed UPM contract.

## Supported entry points

- `GitLfsBrick` implements God's `IBrick`, `IBrickSettingsEditor` and `IBrickSettingsValidation`. God owns its parameterless construction and Start/Stop. `PackageId` is `com.geurts.gameforge.gitlfs`.
- `RequestScan()` queues background tracking through enabled-module/Edit Mode guards. `RequestSetup()` offers the native confirmation before local LFS setup; it is not an unattended initializer.
- `Status`, `Running` and `Busy` are observations, never guarantees of Git/provider readiness. `Settings` returns the retained `GitLfsSettings`; use `Save()` to validate/persist supported changes. The same guards and cancellation apply to code and the Odin controls.
- `ValidateSettingsJson(string)` delegates strict object/field admission to God's store. `GitLfsSettings.ValidateSettings()` returns a supported-value finding or null. The payload supports `AutomaticTracking` (boolean), `ThresholdMiB` (integer 1–1048576), `ScanIntervalSeconds` (integer 5–3600) and `AssetFolders` (nonempty array of safe project-relative source folder strings). Missing fields use initial defaults; God retains safely preservable unknown fields and rejects incompatible typed fields/future format markers.
- Quantum Console declarations: `GeurtsGameForge.GitLargeFileStorage.Status` and `GeurtsGameForge.GitLargeFileStorage.Scan`. Both are Developer-classified and compiled only in Editor. Scan requires enabled Edit Mode. Installing the QC library does not require creating a console.

There is no `ForgeOperations` provider for this owner; discovery returns an empty action list. Direct APIs do not imply an automation action ID. Internal `GitLfsService`/`GitProcess` are implementation details, not extension contracts. File discovery uses Git's standard ignore rules; literal tracking uses Git LFS. No shell, credential dialog, commit, push or migration command is dispatched.

## Invalid settings

Malformed envelopes, mismatched identity, unsupported format markers and incompatible values block settings-dependent use without rewriting original bytes. Status/owning God settings admission explains the exact file and reason. To repair: stop the module and close Unity, inspect only its exact owning file using this payload description, optionally preserve a user-selected copy outside the managed directory, repair supported values, then reopen Unity and verify status. An explicitly chosen removal of only that file requests defaults and loses this module's configuration. Never edit other module files, reset a newer format or silently downgrade it.

## Limits and failures

Already committed ordinary files remain ordinary Git; use a separately reviewed migration if required. A file newly staged before tracking needs re-addition. Missing Git/LFS/filter setup, custom hooks, nested attribute overrides, merges, locked writers and unsafe paths remain actionable failures/waits. Rules retained before cancellation/failure are not rolled back. The remote must support LFS; normal push hooks own uploading. The module does not certify remote storage, quotas or account access.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.gitlfs",
  "packageVersion": "0.1.4",
  "dependencies": {
    "com.geurts.gameforge.god": "0.44.3"
  }
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->
