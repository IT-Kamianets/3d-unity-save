# AI.md: 3d-unity-save (for coding agents)

`com.itkamianets.3d-unity-save` is the local save layer of the IT-Kamianets 3D Engine: one versioned JSON file per
slot under the persistent data path, written safely, with a controlled result for a missing, corrupt or newer
save. The file is an envelope that follows `3d-save-schema`; the game owns the payload and this package never
looks inside it. No game rules, no cloud, no accounts. Namespace `ITKamianets.Engine.Save`, assembly
`ITKamianets.Engine.Save` (Runtime; no Editor assembly). Unity 6000.6. Version in `package.json`. Dependency:
`com.unity.nuget.newtonsoft-json`.

## Public API by file

| File | Public API |
| --- | --- |
| `Runtime/SaveStore.cs` | `sealed class SaveStore`: `new SaveStore(gameId, rootDirectory = null, keepBackup = false)`, `GameId`, const `SchemaVersion` (1). `Save<T>(slot, payload, payloadVersion = 1)` returns `SaveStatus`; `Load<T>(slot, currentPayloadVersion = 1, migrate = null)` and `LoadBackup<T>(...)` return `SaveResult<T>`; `Exists`, `BackupExists`, `PathFor`, `BackupPathFor`, `Delete`; static `IsValidGameId`, `IsValidSlot`. The migrate function is `Func<JToken, int, T>` (old payload, its version). |
| `Runtime/SaveResult.cs` | `enum SaveStatus` (`Ok`, `NotFound`, `Corrupt`, `UnsupportedVersion`, `IoError`, `PayloadMismatch`, `InvalidId`); `readonly struct SaveResult<T>` (`Status`, `Value`, `Message`, `Ok`). |
| `Runtime/ITKamianets.Engine.Save.asmdef` | The Runtime assembly; references `Newtonsoft.Json.dll` as a precompiled reference. |
| `Tests/Editor` | `SaveStoreTests`: EditMode tests for writing, reading, damaged files and payload errors. |

## Usage rules

- One `SaveStore` per game: `new SaveStore("hippodrome")`. The game id follows 3d-save-schema
  (`^[a-z0-9][a-z0-9-]*$`); a slot name must be a safe file name (letters, digits, `.`, `_`, `-`, at most 64
  characters). Anything else is `InvalidId`.
- Always check the status. `Value` is only set for `Ok`. `NotFound` means start fresh; `Corrupt` means the file was
  renamed aside and the game starts fresh; `UnsupportedVersion` and `PayloadMismatch` leave the file in place.
- Raise `payloadVersion` when the shape of the payload changes and pass a `migrate` function to `Load` so older
  saves keep loading; without it an older save is `UnsupportedVersion`.
- `keepBackup: true` keeps the previous good save as `<slot>.backup.json`; read it with `LoadBackup`. `Delete`
  removes both.
- Per-device settings (volumes, key bindings) belong in `EngineStorage` of `3d-unity-core`, not here: this package
  is for game progress.

## Traps

- `Load` never throws. A payload that does not fit the type, or a failing migration, is `PayloadMismatch`.
- A corrupt file is renamed to `<slot>.corrupt-<time>.json`, never deleted; do not clean those up automatically.
- A save written by another game id in the same folder is `InvalidId` and left in place.
- `schemaVersion` is required and the payload must be a JSON object. Date-like strings in a payload stay strings.
- This is local storage only (`Application.persistentDataPath` unless a root is given); the online route is
  `3d-unity-firebase`.
- Every visible file or folder in this package needs its `.meta` with a unique guid, committed. Create C# files in
  Unity, or copy the guid format by hand and check with `node .release/check-package.mjs`. Never rename a file
  without its `.meta`: references use the guid.

## Verification honesty

CI does not run Unity (no license): C# is not compiled and `Tests/` do not run there. CI checks the changeset,
`package.json`, the `.meta` pairs and the release step. Compile and run the Test Runner (EditMode) in Unity 6000.6
before opening a pull request and say so in it.

## Releasing

Not by hand. Add `.changeset/<topic>.md`; the owner merges; the "chore(release): publish" pull request bumps
`package.json` and writes `CHANGELOG.md`; merging it creates the tag `v<version>` and a GitHub release.
See `AGENTS.md` and `CONTRIBUTING.md`.
