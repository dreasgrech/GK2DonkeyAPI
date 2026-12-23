# Game update 1.014.4 (Steam build 27578237): re-audit

On 2026-12-21 the game was updated on Steam from 27480838 (1.014.3) to 27578237, which the game calls **1.014.4**
(its `GameInfo` asset). The game folder's git has it committed ("game update to build 27578237", `41cda835`, on top of
"after update mod work", `17216796`); the previous `Managed` folder was taken from `17216796` into
`C:\ClaudeCodeTemp\GK2-prev-managed\27480838\game`. No patch notes: Steam's news for the game (read 2026-12-22) has
nothing after "Update 1.014 is live" (2026-12-18). Audited 2026-12-22 from the files.

**A small hotfix. Nothing of ours is affected: every public mod keeps running, no change is needed, no new versions.**

## What changed

14 files. The engine is the same (Unity 6000.3.30f1; `UnityPlayer.dll` and the engine modules untouched).

| | Before | After |
|---|---|---|
| `Assembly-CSharp` MVID | `26ecea96-cdc4-467e-b514-691b8eee93bc` | `61c1969a-347b-4416-a7dc-3ae1400ec8ff` |
| `LazyBearTechnology` | `58f34012-...` | unchanged (not rebuilt) |
| Game and save version | 1.014.3 | 1.014.4 (`SaveCodeFixes` unchanged) |

- **Code (`tests/GameDiff`):** one class changed, `GK2.FlowCanvasNodes.Flow_ChooseTimeSkip` (Skip Days at the rest
  bench): a new field `isShowing` so the day choice can't open twice; cleared when an answer is picked or the bubble
  closes. Its other removed/added members are compiler-generated closures renumbered. `Assembly-CSharp-firstpass` and
  `AstarPathfindingProjectExamples` recompiled with no member changed; `AstarPathfindingProject`: 38 generated
  property-bag members renamed (a new hash in their type name) and `PropertyBagRegistry.Initialize` with them, no real
  change.
- **Data (`tools/game-asset-diff.py`):** 6 asset files.
  - `rest_bench.asset` (the rest bench's visual script): the keeper's controls are now taken **before** the day
    choice shows and given back on "Leave" (before: taken only after a day was chosen). With `isShowing` above: the
    fix for the choice opening twice.
  - `UIDebugOverlay_Big.prefab`: six layout paddings 2 -> 5 (the developers' debug overlay).
  - `MainScene.unity` (3 meshes) and `RuinedTemple.unity` (1 mesh): ProBuilder meshes under new names only; vertex
    counts, bounds and the objects using them are the same (compared old and new).
  - `GameInfo` 1.014.3 -> 1.014.4; `globalgamemanagers` (PlayerSettings) and `boot.config` (build GUID).
  - The donkey's art: unchanged. GameBalance: no change.

## The dependency gate

`DepManifest verify` on every released DLL against the new game:

| DLL | Result |
|---|---|
| GK2DonkeyAPI 0.46.0 (dist) | identical (941 entries) |
| Saddle Up 0.18.0 and the three packs | no manifest of their own (they run on the API) |

QOL mods: `docs/game-update-27578237.md` there (Event Decorations and Tech Tree Search identical).

**Why nothing of ours is touched:** no shipped code reads `Flow_ChooseTimeSkip`, the rest bench or the game's
version. The dev test `DaySkipTests` rests through `EnergySystem.StartResting(days)` directly, not through the bench's
choice, so the new control step isn't on its path (it checks the `ByRest` control itself).

**Compile check** (`tools/build-all-nodeploy.sh`, nothing deployed): every project builds with 0 errors, 0 warnings,
except the retired Move Building (its known `RemovePointer` errors, as on 1.014.3). The run showed one warning in the
test bench: CS0649 on the window library's `OptionsWindow.TestOutsideGame` (library `ab8ace7`, 2026-12-19, not the
game): a field only tests set, which projects without `InternalsVisibleTo` see as never assigned. Fixed in the
library's checkout (an auto-property); the bench builds with 0 warnings.

## In the game

Nothing to check by hand. Confirmed in the game 2026-12-22: the full bench run (API, Event Decorations and the rest, 4 suites, 286 tests) on 1.014.4: 2,701 passed, 0 failed, 0 warnings, 4 skips (the two map travels: no map point in another scene; the Santa-hat person and zombie: none loaded in view).

## Files

Job temp folder `C:\Users\User\.claude\jobs\0ecc038a\tmp\audit_27578237`: `gamediff.txt`, `asset-diff.txt`,
`old-/new-ChooseTimeSkip.cs`, `rest_bench-old/new.txt`, `b78-old/new.txt` (the debug overlay), `meshes.py` (the mesh
comparison), `dep-dist-*.txt`, `build-nodeploy.txt`, `news.json`.
