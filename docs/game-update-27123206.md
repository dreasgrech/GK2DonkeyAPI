# Game update 1.013.5 (Steam build 27123206): re-audit

On 2026-12-04 the game was updated on Steam from 27081932 (1.013.4) to 27123206, which the game calls 1.013.5 (its
`GameInfo` asset). The game folder's git has it committed ("updated game to build 27123206", `cbf4e37e`, on top of
"after mods updates", `23aeb9ff`); the previous `Managed` folder was taken from that commit into
`C:\ClaudeCodeTemp\GK2-prev-managed\27081932\game`. A hotfix: 12 changed files in the game folder.

**No effect on our mods. Nothing to rebuild or re-release:** the public Saddle Up 0.17.4 / API 0.45.4, Tech Tree
Search 1.1.1 and Event Decorations 1.0.1 pass their dependency gate on this build as they are. Studied from the
files only; the game was not started for this audit.

## What changed

| | Before | After |
|---|---|---|
| `Assembly-CSharp` MVID | `ddc880f6-2af3-4770-b4c0-b3f5d538b491` | `1ca1b9c0-ef67-481e-8a61-d8eb9e7ca339` |
| `LazyBearTechnology` MVID | `9faad58a-22c5-43a5-a931-6c6740559b39` | `8d5999ee-b26a-4ca1-8c10-3c47aafbdb28` |
| `AstarPathfindingProject` MVID | `04fde9d3-6789-4db2-8e32-01508d8b841d` | `64a44798-d63f-4c67-b96c-0a4c998486bb` |
| Game and save version | 1.013.4 | 1.013.5 (no new `SaveCodeFixes` block: `Assembly-CSharp` is unchanged) |

- **`tests/GameDiff`:** `Assembly-CSharp` recompiled, **every member identical** (47,166). `Assembly-CSharp-firstpass`
  and the A* examples the same. `AstarPathfindingProject`: the generated property bags renamed again (38/38/1, the
  one changed member is `PropertyBagRegistry.Initialize`), as in every build.
- **`LazyBearTechnology`**, the whole of the code change (8 changed, 15 added, 9 removed, the removed all
  compiler-generated):
  - `PlaylistController` (the music): a track that ended by itself is now noticed (`activeSourceStarted`,
    `IsActiveSourceFinished`) and the playlist moves on or stops, where before the music could stay silent;
    `ClearPauseState` clears a pause fade when a track is started or skipped. The pause and unpause fades are as
    before.
  - `LazyPlatformDefault.IsDLCAvailable`: without Steam it logs a `[DLC]` warning and returns false; new
    `CanVerifyDLC` (on `ILazyPlatform` too).
  - `ControllerIconLibrary.UpdateStandaloneIcons()` takes the icons from the current input (`RefreshFromInput`) in
    place of always the keyboard's.
- **Art and data** (`tools/game-asset-diff.py`): 4 changed asset files: the `GameInfo` version, `PlayerSettings`
  (the version string), and 4 ProBuilder meshes with new generated names in two scene bundles (same object counts).
  `GameBalance`: 0 changed regions. The donkey's art unchanged. Fonts untouched (no font object changed).

## Our use

- No source in this repository, the QOL repository, the library or the bench names `PlaylistController`,
  `IsDLCAvailable`, `CanVerifyDLC`, `ILazyPlatform` or `LazyPlatformDefault`. `InstanceControls.cs` 756 calls
  `ControllerIconLibrary.GetIconId`, which did not change.
- Our windows pause the game and muffle the world through the game's own modal path; the music fix only changes
  what happens after a track ends by itself. Nothing to check by hand beyond an ordinary play session.
- **`DepManifest verify`** against this build: the deployed API 941 entries identical (A* "recompiled"), and
  `dist/GK2DonkeyAPI.dll` (the released 0.45.4) identical. Saddle Up and the packs carry no manifest; they reach the
  game through the API.

## Left as it is

- The pins and the player notes say "game 1.013.4". The mods run unchanged on 1.013.5; the pins move with the next
  release, as usual.
- The decompile of this build is `lbt_27123206` in the job's temp folder (`C:\Users\User\.claude\jobs\0ecc038a\tmp`);
  `audit_27123206` there holds `gamediff.txt` and `asset-diff.txt`. `Assembly-CSharp` was not decompiled again: the
  member diff shows it unchanged.
