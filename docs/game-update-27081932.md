# Game update 1.013.4 (Steam build 27081932): re-audit

On 2026-12-02 the game was updated on Steam from 26734308 (1.012.9) to 27081932, which the game calls 1.013.4 (its
`GameInfo` version). The game folder's git has it committed ("game update to build 27081932", `42e2e68f`, on top of
"before game update", `2b2a74f1`); the previous `Managed` folder was taken from that commit into
`C:\ClaudeCodeTemp\GK2-prev-managed\26734308`. This is a feature update, not a hotfix: 1,367 changed files in the
game folder, 197 changed and 29 new decompiled classes.

**This update disables every build of GK2 Donkey API made before it**, the public Saddle Up 0.17.3
among them: 8 of the game members the API uses changed, core ones among them, so the dependency gate stops the mod
at start. A rebuild compiles with 0 errors and 0 warnings. Beyond the rebuild, two changes in our code are needed
and three more are wanted (below). **Nothing was rebuilt, deployed or run in the game yet** (state of 2026-12-02,
the study only). The detail behind every line here: `docs/game-update-27081932-study.md`.

**The repository's head does not build as committed** (`b3950d0`): `Dev/TranslationTests.cs` 1159 calls
`SettingsRows.TestKeepsOneFont`, which the library has since `777d2b2`, and the pointer of `lib/GK2DreasUI` is still
`53c43d3`. Not the update's. With the library at `ef1762d` (a scratch copy) everything builds against the new game.

## What changed

| | Before | After |
|---|---|---|
| `Assembly-CSharp` MVID | `ff3601f5-c129-4b53-9ebb-78e5d294090e` | `ddc880f6-2af3-4770-b4c0-b3f5d538b491` |
| `LazyBearTechnology` MVID | `982a437a-540c-4521-ba19-c9efaa43dec1` | `9faad58a-22c5-43a5-a931-6c6740559b39` |
| `AstarPathfindingProject` MVID | `f8f74564-0e08-4aac-9375-1b09ad38c3a0` | `04fde9d3-6789-4db2-8e32-01508d8b841d` |
| Game and save version | 1.012.9 | 1.013.4 (`SaveCodeFixes`: blocks for `< 1013`, `< 1013.1`, `< 1013.2`, `< 1013.3`) |
| New assembly | | `MCPForUnity.Runtime.dll` (not read) |

- **`tests/GameDiff`:** `Assembly-CSharp` 45,814 → 47,166 members; 1,013 removed (64 not compiler-generated), 2,365
  added, 612 changed. `LazyBearTechnology`: 16 added, 7 changed. `AstarPathfindingProject`: the generated property
  bags renamed again (38/38/1). `Assembly-CSharp-firstpass`, `FlowCanvas`, `ParadoxNotion`, the A* examples:
  recompiled, every member identical.
- **Art and data** (`tools/game-asset-diff.py`): 1,057 changed asset files. **The donkey's art is unchanged** (its
  `0301_` sprites, the character atlases). New art: fishing (the keeper's and the zombies'), wildlife (squirrels,
  herons, frogs, a woodpecker), pin icons, button glyphs. 13 new addressable paths (`chest_fishing`,
  `zombie_fishing_spot`, `coal_shed_1`, `home_chimney_smoke`, `tower_4_*`, `astrologers_hypno_charger`,
  `UIAlchemyRecipesWindow_Big`, the 1.013 save-fixer asset). `GameBalance`: 4,690 changed regions. 7 `Font` objects
  changed; the library's `l10n-fonts.py` on the new files gives the same character files as on 1.012.9 but for
  Chinese, which gained one character (U+5188) and lost none: the translations stand.
- **New in the game:** pinned recipes (a HUD list, "take pinned items" at chests, icons over chests), zombie fishing
  with fishing stations and a fishing chest, an alchemy recipes window, map milestone navigation, a hotbar of 8, a
  building-details key, a fall recovery for the keeper, drops placed only when their spot is on screen, ladder
  hints, chimney smoke, sound muted when the game is unfocused, a VSync divider in place of the FPS limit, crash
  dumps in bug reports. **No Christmas or winter content**: the code has only the Halloween event
  (`TemporaryEventDates`, unchanged, 24 Oct to 7 Nov), no new seasonal asset path, and the `cook_christmas_*` and
  `cook_easter_*` food items in `GameBalance` were in 1.012.9 already.
- **The decompile and the lists:** `decomp_27081932`, `lbt_27081932`, `audit_27081932` in the job's temp folder
  (`C:\Users\User\.claude\jobs\0ecc038a\tmp`): a diff per changed class, `gamediff-full.txt`, `asset-diff.txt`,
  `containers.tsv`, the build log.

## Patch targets and references

`DepManifest verify` on the deployed API and on `dist/`'s: **1 missing, 7 changed**.

| Member | What the game changed | Our use | Effect on us |
|---|---|---|---|
| `MovementComponent.StartPath` (the 9-parameter one) | a 10th, optional `bool teleportIfUnreachable = true` | `Corpses.cs` 514, the carrier's walk | old builds: no such method. A rebuild takes the default (true = as before). Wanted: pass it by name |
| `GK2.FlowCanvasNodes.Flow_GoTo.GoTo` | passes `teleportIfUnreachable: false` | prefixed by `Corpses` (the walk replaced) | none; our own call keeps true |
| `DropSystem.DropItem` | its text is the same (a callee gained an optional argument); **`DropItemInternal` below it now queues a drop unless the scene is ready and the spot is in a visible chunk or is the keeper's own drop spot** | cargo set down, lend-to-save, crossroads bodies, rescue | no loss or copy found in any of our calls (each forgets the item or finds it in either list); to see in the game (below) |
| `PlayerController.SetPosition` | clears a new `movablePathPosition` | mount seat, safe spots, our postfix | none. Our postfix now also sees the game's fall-recovery teleports, which is right |
| `PlayerPhysicalBody.SetPosition` | resets the new fall recovery, applies a pending kinematic target | `Flight.cs` 1386 | none: the recovery runs only on a dynamic body, ours is kinematic in a jump or flight |
| `PlayerController.SetControlTakenType` | a new `ByTeleport` case | the windows' modal behaviour, self-tests | none |
| `Wgo.CompleteVisualPartsLoad` | one added conveyor repair call | our postfix (the donkey's view) | none |
| `ZombieWgoData..ctor` | field initialisers | a self-test only | none |

## To change in our code (agreed with nobody yet)

1. **Fishing stations: the take-back from the saddle.** `FishingStationInteractionHandler` is a new zombie station
   and calls `PutZombieFromGameSceneToStoreForPlayer` as the others do. It is not in
   `ZombieStations_TakeBack_Patch.TargetMethods` (`HeadReroute.cs` 404 on), so with zombies off the cart "Take" puts
   the fisher on the keeper's head and the empty-hands rule lays it on the ground: the bug of 2026-10-05 through a
   new door. Add its `Interact`, `HasInteraction`, `FormInteractionInfo`.
2. **The alchemy chest must not ride.** The fixer `RestoreAlchemyChest` puts a plain `chest` tagged `alchemy_chest`
   into the main outdoor scene; the game refuses to move or remove it (`BuildMoveHelper.IsCustomTagNotMovable`,
   public). `CartChest.WhyNotPickUp` accepts any `chest` and never reads the tag. Refuse it there.
3. **Corpse self-tests** (`Dev/SelfTest.Corpses.cs` 154-157, 254-271): a body at an off-screen crossroads is a
   queued drop without a view now, by the game's design. Judge "queued, or has a view".
4. **`Corpses.cs` 514:** `teleportIfUnreachable: true` by name, so the choice is ours on record.
5. **The showcase director** (`tools/GK2ShowcaseDirector/Shots.cs` 1449, 1498) searches `droppedItems` alone; use
   `GameSceneData.FindDrop` or both lists.
6. **Docs out of date:** `never-lost.md` ("the game has no protection": it has a fall recovery now),
   `zombies-on-cart.md` (the list of stations), `flying.md` ("the ladder is unused").

## To check in the game, after the rebuild

1. The bench: the API's whole suite (the corpse, jump and flight scenarios are the ones this update is near).
2. Fishing station from the saddle, zombies off the cart and on (after change 1).
3. A save with a loaded cart parked off screen, then that save loaded: "N item(s) set down at the cart for the
   save" with no "dropped as copies"; at the load "N cargo item(s) back on their carts", no "lies X from", no "not
   found".
4. The first load of a 1.012.9 save with loaded carts, on a copy: the one-time fixers `RequeueSavedDrops` (every
   saved drop into the queue) and `RelocateSunkenDrops` run then. The restore line should count as before.
5. A crossroads delivery while far away: the notification, no error line, the body there once the spot is on
   screen.
6. The corpse donkey's walk to its stand point: no "cannot reach destination" line.
7. The default keys of the game's new actions (hotbar 5-8, alchemy recipes, pin, building details, take pinned
   items) against ours (L, B, V, H, G, Space, Shift, F10): the defaults are data, not read.
8. The Settings window with VSync on and off: our rows under the game's last row.
9. A script gesture while mounted: scripts can now wait for a keeper animation's end (a stall would show as the
   keeper standing without control; inferred risk, not read).
 10. Riding at a walk and at speed: the camera now snaps to pixels relative to the keeper's rounded view position
    (`CinemachineCorrectPixelExtension`, `PlayerView.RoundedPosition`; `PlayerMovementAdjustComponent` left the
    keeper's view). Look for shimmer between rider and mount and at the over-skins (not studied beyond the diff).
11. A zombie treated with one of the new potions, loaded on the cart, saved and loaded: its traits as before the
    ride (the 1,232 changed lines of `ZombieWgoData` were read for stations and caretakers, not for potions).

## Against the developers' changelog (1.013.4, read 2026-12-02)

The notes name recipe pinning, 8 quick slots, potions for zombies (embalming; respec potions for a zombie and for
the keeper), the final battle's promised rewards (Archer Tower IV, two potions, mercenaries), the Coal Shed, map
waypoints by D-pad or arrow keys, the mute in the background, chimney smoke, and a long list of fixes. What they
add to the reading of the code:

- **Zombie fishing is in the code and the assets but not in the notes** (`FishingStationInteractionHandler`,
  `ZombieFishingDef`, `zombie_fishing_spot`, `chest_fishing`): `GameBalance` has a build recipe for it (`zombie_fishing_spot_sign_build`), so it is likely buildable; where in
  the tech tree was not read.
- **"NPCs / Zombie Suppliers no longer push the player while walking"** and **"fixed many spots where the player
  could get stuck in the collision geometry"**: the map's colliders and the walkers' capsules changed (2,866 box
  colliders, 4,113 mesh colliders differ in the data). To see on the bench and by hand: a mount beside a walking
  NPC, and the scenarios that stand on measured ground (the home yard, the hillside, the safe spots, the reach
  gate behind the rock).
- **8 quick slots:** keys for slots 5 to 8 are new; against our keys (check 7 above).
- **"The base chest at the alchemy tower can no longer be destroyed"** is change 2's chest.
- **"Tech points from books now drop on the ground"**, **"swapping an organ drops the old organ back"**: more drops
  near the keeper; they go through the same `DropItem` path, nothing of ours in it.

## Release consequences

- **The public Saddle Up 0.17.3 is disabled on 1.013**, on Nexus and on the Workshop, until a build
  made for it is up. The packs follow the API.
- What the re-release is made of, its version and its day are the user's decisions. The pins
  (`tools/release-versions.py`, READMEs, checklists, store texts, the probe's MVID) move with the release.

## In the game (2026-12-02, 23:31): the first run on 1.013.4

The user ran every suite on the bench (254 tests in 4 suites) with the rebuilt mods and the changes above:
**2486 passed, 0 failed, 1 warning** (the warning is Event Decorations', see the QOL repository's report). Every
mod's check passed at the start. The save loaded with its mounts: "Persistence: Steam_1: 15 of 15 donkey(s)/cart(s)
back, 1 cargo item(s) back on their carts", on the load where the game's one-time fixer ran ("RequeueSavedDrops:
queued 55 drop(s) for placement on screen, left 0 in place"): check 4 above, seen. The one Error-level line is the
chest self-test's own ("switched off for this session: self-test"), during the run. The game's log holds no "cannot
reach destination" and no "#FallRecovery#" line. The hand checks (2, 3, 5 to 11) are open.
