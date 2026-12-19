# Game update 1.014 (Steam build 27480838): re-audit

On 2026-12-18 the game was updated on Steam from 27123206 (1.013.5) to 27480838, which the game calls **1.014.3**
(its `GameInfo` asset). The game folder's git has it committed ("game update to build 27480838 (v1.014)", `e11e61bd`,
on top of "mod values", `f70a89c2`); the previous `Managed` folder was taken from `f70a89c2` into
`C:\ClaudeCodeTemp\GK2-prev-managed\27123206\game`. A feature update **and an engine update**: Unity 6000.3.9f1 ->
6000.3.30f1 (new `UnityPlayer.dll`, Mono runtime and every `UnityEngine.*` module); 5,017 changed files. The
developers' changelog: `C:\Users\User\Documents\gk2 update 1.014 changelog.txt` (the user's copy; the same text as
Steam's news post of 2026-12-18 13:35 UTC).

**This update disables the public Saddle Up 0.17.4 / API 0.45.4, and with it the Dragons Mount Pack 1.3.0 and the
Donkey Skin Pack 1.3.2** (they run on the API). The dependency gate finds 3 missing and 14 changed game members; a
missing member stops the API at start before anything else is weighed (`GameCode.Apply`, `State.Missing`, no setting
overrides it). Without the missing three it would stop anyway: `SaveSystem.Save`, a core patch, is among the changed. Of the five public mods only Tech Tree Search
runs as it is (Event Decorations is disabled too: QOL report). A rebuild fails on 4
lines, all in the dev-only Halloween probe and head tests (the head-swap methods moved, below). Beyond that, two
code changes are needed and one design question is open (sections below). **Studied from the files only: the game
was not started on 1.014, so whether BepInEx 5.4.23.5 loads on the new engine is not seen yet** (it ran on
6000.3.9f1; 6000.3.30f1 is a patch release of the same line, so it is expected to).

## What changed

| | Before | After |
|---|---|---|
| Unity | 6000.3.9f1 | 6000.3.30f1 |
| `Assembly-CSharp` MVID | `1ca1b9c0-ef67-481e-8a61-d8eb9e7ca339` | `26ecea96-cdc4-467e-b514-691b8eee93bc` |
| `LazyBearTechnology` MVID | `8d5999ee-b26a-4ca1-8c10-3c47aafbdb28` | `58f34012-3253-440d-947d-19624f675f18` |
| `AstarPathfindingProject` MVID | `64a44798-d63f-4c67-b96c-0a4c998486bb` | `fe06fa84-d3c1-4ae1-8f62-561652a8a11c` |
| Game and save version | 1.013.5 | 1.014.3 (`SaveCodeFixes`: new blocks `< 1013.6` and `< 1014`) |

- **`tests/GameDiff`:** `Assembly-CSharp` 47,166 -> 47,859 members; 1,233 removed (47 not compiler-generated), 1,926
  added, 293 changed. `LazyBearTechnology`: 2 changed (generated-type churn otherwise). `AstarPathfindingProject`:
  239 real removals, 34 changed (the API's manifest lists 30 `Pathfinding.` members and the gate checked the A*
  assembly: none of them flagged). Every Unity module and
  plugin assembly recompiled by the new engine (the uniform 9 removed, 7 of them its generated
  `UnitySourceGeneratedAssemblyMonoScriptTypes_v1`); real engine changes in CoreModule, IMGUI, UI, TextMeshPro,
  Physics2D, TextCore and UIElements. **None of the removed engine members is used by any of our sources** (API,
  Saddle Up, packs, tools, QOL, library, bench; checked by name).
- **New classes:** the zombie list (`ZombieRoster`, `ZombiesPage*`, `ZombiesList*`), zombie status bubbles
  (`ZombieNotWorkingReason`, `UIZombieNotWorkingBubble*`, `UIZombieTrackArrow*`), `ZombieExtractionInteractionHandler`,
  Christmas (`ChristmasConditionalLoadContentPart`, `ChristmasHeadSkinOverride`, `EventHeadSkinOverride<T>`,
  `HeadSkinReplacement`, `TemporaryEventHeadSkinOverride`, `TemporaryEventContentRefresher`). Skip Days is a node
  (`Flow_ChooseTimeSkip`) and `EnergySystem.StartResting(int days)` / `restUntilDay`.
- **Art and data** (`tools/game-asset-diff.py`, fixed this audit: see "Tools"): 2,671 changed asset files.
  **The character atlas was rebuilt** (`Characters`: both 2048² textures regenerated, 852,120 -> 860,024 bytes; new
  sprites `0662_hed_static_*`, the Christmas head, and `0322_*` wood chopping). **The donkey's art is unchanged:**
  its 48 `0301_` sprite records are byte-identical (same rectangles) and all 48 render pixel-identical from the old
  and the new atlas (compared one by one), so the skins, `FacePixels` and the start-up fingerprint check
  (`DonkeyFrames.cs`) stand, and the Dragons and Donkey Skin packs need no change of their own.
  `GameBalance`: 119 changed regions.
  6 `Font` objects changed (same sizes); the library's `l10n-fonts.py` on the new files: header, small, small bold and
  tiny the same; Japanese gained U+8A6B, Korean U+BEE4 U+C069, Chinese gained 5 and lost U+5188 (the one it gained in
  1.013), which no text of ours uses: **the translations stand**.
- **The decompile and the lists:** `decomp_27480838`, `lbt_27480838`, `audit_27480838` in the job's temp folder
  (`C:\Users\User\.claude\jobs\0ecc038a\tmp`): `gamediff.txt`, `asset-diff.txt`, `containers.tsv`, `paths-added.txt`
  (153 new addressable paths), `dep-*.txt` (the gate on each build), `build-nodeploy.txt`, `diff-*.txt`, the delivery
  donkey's graph, the patch notes.

## The dependency gate

`DepManifest verify` against 1.014, the deployed dev build and `dist/GK2DonkeyAPI.dll` (the released 0.45.4) alike:
**3 missing, 14 changed.**

| Member | What the game changed | Our use | Effect on us |
|---|---|---|---|
| `HalloweenHeadSkinOverride.Replace/Resolve/ResolveDropIconId` | gone: the head swap is now `TemporaryEventHeadSkinOverride.Resolve/IsReplaced/ResolveDropIconId` (Halloween's table, then Christmas's) and `EventHeadSkinOverride<T>.ReplaceHead` | `Dev/HalloweenProbe.cs`, `Dev/HalloweenSwap.cs`, `Dev/ZombieHeadTests.cs` | dev only: the 4 build errors. Retarget to the new class |
| `SaveSystem.Save` | shows a "save failed" dialog where it failed silently | core patch `SaveSystem_Save_Patch` | none in behaviour; the gate stops old builds |
| `DropSystem.DropItem` | the checks moved into `CanDropItem` and an empty or null item is guarded; what it refuses (fuel, tech points other than red, green and blue) is as in 1.013 | cargo set-down, lend-to-save, rescue, crossroads bodies | none |
| `PowerSourceInteractionHandler.Interact/HasInteraction/FormInteractionInfo` | **taking the zombie moved to `Interact2` / `HasInteraction2` (the Action key)** | `ZombieStations_TakeBack_Patch` (HeadReroute.cs) | **change 1 below** |
| `FishingStationInteractionHandler.*` | the put-zombie branch reorganised, a "no zombie on your head" bubble | same patch (since 0.17.4) | none: the take is still in `Interact` |
| `WGOInteractionHandlerBase.Interact2` | clears the zombie list's tracking arrow | chest-on-cart patch | none |
| `ZombieSystemData.CreateZombieDrop/RemoveZombie` | the zombie list's two lists kept in step | dev tests | none |
| `DropViewAtomMesh.ActivateZombie` | remembers the zombie and **rebuilds the picture by itself when the event state changes** (`OnEventStateChanged`, fired when the player switches the game's events setting; a view that was off catches up in `OnEnable` through `StateVersion`); unsubscribed on destroy, deactivate and reuse | the cart's lying zombies (Cargo.cs 1449) | **change 4 below**: the game's rebuild (`ActivatePooledZombie` -> `EnableBorrowedPoseCollider`) switches the pose collider on and the layer back, which our cart sets only in its own draw |
| `TemporaryEventDates.IsHalloweenEvent()` | now `AreEventsEnabled() && date` (the game's new on/off setting) | dev probe | none |
| `Wgo.GetChunkableData` | log text | dev probes | none |

**Every other gate:** Built Count, Global Storage, Owned Count, Tech Tree Search identical (QOL report). Saddle Up and
the packs carry no manifest; they reach the game through the API.

**Building against 1.014** (no deploy): GK2DonkeyAPI and everything that compiles it in (Saddle Up, the three packs,
the API probe) fail on the 4 dev lines only. The integration tests, the perf runner, the showcase director, the asset
probe and the donkey probe build 0/0; the bench too, built on its own (`src/GK2ModTestBench`), the script's line for it
having the wrong path (fixed in `tools/build-all-nodeploy.sh`).

**What the gate cannot see.** The manifest hashes a method's own code, with compiler-generated names normalised, so a
change inside a lambda, local function or async/iterator body never shows. `PlayerController.Teleport` is the case
here: "identical" by the gate, but its async arrival changed (a cross-scene teleport is dropped if the game went back
to the main menu meanwhile; arrival goes through a new `ApplyTeleportArrival`). Our two patches on it
(`CartChest` and `MorgueHandover`) are prefixes that run at its start, so they are not affected; check 11 looks at it.

## To change in our code (agreed with nobody yet)

1. **Power source: the take-back from the saddle.** `PowerSourceInteractionHandler` now takes its zombie in
   `Interact2` (and asks `HasInteraction2`), outside `ZombieStations_TakeBack_Patch`'s marks, so with zombies off the
   cart the take would put the zombie on the keeper's head and the empty-hands rule would lay it down (the bug of
   2026-10-05 again). Add `Interact2` and `HasInteraction2` of `PowerSourceInteractionHandler` to `TargetMethods`
   (both declared by the handler). Every other caller of `PutZombieFromGameSceneToStoreForPlayer` is still in
   `Interact`; the full list of the game's ways onto the head is otherwise the same as 1.013's (compared).
2. **The zombie list must see the cart.** `ZombieRoster.Locate` knows a zombie on a scene, in the keeper's hands or
   bag, in a world object's inventory, or on the ground; a zombie on our cart (its item in our cargo, its
   `ZombieWgoData` in the store) is **"Nowhere"**. The list then offers "bring back with the next delivery"
   (`DescribeReturn`: Nowhere counts as ready), and `DropWaitingAt` drops `zombie.ZombieItem` at the delivery while
   our cargo still holds that item: **one zombie in two places**. To agree: make the roster see cart zombies (a
   postfix on its snapshot that counts them as held, so the list shows them and offers no return), or refuse the
   return for them. Read before building: the snapshot is private (`TakeSnapshot`, `Snapshot`).
   One more way in stays open after that: a zombie marked "sent" in the list and then taken onto the cart by one of
   our own paths that removes a drop without the game's `CancelReturn` (e.g. `Persistence.TakeDropBack`); the
   game's own pickups cancel the return (`BigDropInteractionHandler.Interact`).
3. **Dev code:** `HalloweenProbe`, `HalloweenSwap`, `ZombieHeadTests` onto `TemporaryEventHeadSkinOverride`; the swap
   now also has Christmas's table (1051 -> 1061, 1050 -> 1062, and two people's heads), so the head tests get a
   Christmas case.
4. **Cart zombies redrawn by the game:** subscribe to the view's `OnZombieViewRebuilt` and apply the cart's layer and
   colliders-off again (Cargo.cs, the end of `ActivateFor`), or the redrawn zombie carries a live collider on the
   cart.

**Design question (the user's):** returned zombies come with the delivery donkey at the morgue's body spawn
(`RT_morgue_body_spawn`, the `npc_donkey` graph: `Flow_DropWaitingZombies` after both branches of the pallet step).
The graph is otherwise 1.013's (compared node by node: the three `Flow_DropWaitingZombies` are the only new nodes; two
sit in the delivery, the third after the quest event `drop_body`'s drop at `RT_body_spawn`). What arrives is the
zombie's item: a lying zombie to pick up and carry, not one that walks.
With `[Corpses]` at the crossroads our pallet redirect still runs that node (it calls the step's "yes"), so the
zombies come back **at the morgue while the bodies are at the crossroads**. Leave it, or move them to the crossroads
too.

**Built 2026-12-18 (the user: "make sure all these findings are correct and then we start"; an independent review
re-checked every claim first and its corrections are in this report):** changes 1-4 with tests, deployed with the
game closed (API, Saddle Up, the three packs, the integration tests, the bench); the API's game scan all passing,
with a new check that every station taking its worker back is marked for the cart (9 callers). Change 2 as the user
chose ("at the cart's place"): `ZombieListCart.cs`, a postfix on the list's private `Describe` (the cart's area, the
mount's name, no icon, no return button; no lookup of a game text or icon by the donkey's id, which would show a raw id
and log an error for a pack's mount) and a prefix on `DropWaitingAt` (a cart zombie leaves the waiting list before the
delivery drops). The zombies' return place in `[Corpses]` mode stays open (the user: not sure yet).

## Checked and fine (from the code)

- **`RestoreLostZombieBodies`** (one-time save fixer, a save from before 1.014): a stored zombie whose body is
  nowhere gets its item dropped again. A zombie on our cart is lent to the save as a ground drop beside the cart, so
  the fixer finds it (`TryFindDropAnywhere`, dropped and queued drops) and does not recreate it. It moves a found body
  when it lies within 4 units of where the zombie was stored (onto that spot, requeued), when it sank under a point,
  or when its position is not a number. Our restore takes a drop back only within `ReclaimRadius` (3) of where the
  cart stood (`Persistence.TakeDropBack`), so a zombie the fixer moved may stay on the ground instead of riding on:
  not lost, but off the cart. To see once (check 4). Changed 2026-12-19 (the user's choice): the restore takes it back
  by its GUID wherever it lies in the cart's scene; the self-test runs the fixer over a test zombie (B2 cases).
- **Skip Days** is the campfire rest made longer (`restUntilDay`): the game runs at its rest speed until the chosen
  morning, and nothing is saved (only sleeping saves, at its wake-up; a rest has no save at all). Our mounts in the
  world run through those days at that speed (check 7).
- **Settings window:** the game added a "temporary events" row (shown only while the real date is in an event). Our
  buttons sit above the OK button, not under a row: only a look (check 8).
- The lying and held pictures of the new zombie heads 1061 and 1062 exist (in the drop views' prefabs), so a cart
  zombie in a Santa hat has a picture.

## To check in the game, after the rebuild (one batched run)

1. **First:** the game starts to the main menu with BepInEx on the new engine (`LogOutput.log`: "Running under Unity
   v6000.3.30"), every plugin loads, no Error line before the menu.
2. The bench: the API's whole suite.
3. Power source from the saddle, zombies off the cart and on (after change 1).
4. A 1.013 save with a zombie on the cart, loaded once on a copy: `RestoreLostZombieBodies`' line, no "recreated",
   the cargo back on the cart.
5. The zombie list with a zombie on the cart (after change 2): no return offered; the tracking arrow.
6. Christmas on (the real date is in it until 10 January): lying zombies on the cart in Santa hats; then the game's
   Settings "temporary events" off and on: the cart's zombies redrawn, no warning line, and (after change 4) no
   collider on them: the keeper walks through the cart's load as before.
7. Skip Days for several days with mounts and foals out in the world: nothing lost or stuck, frame times.
8. The Settings window with the new events row: our buttons in place.
9. Our windows' text (Mount Journal, options, colours) in a Latin and a CJK language: TextMeshPro and TextCore
   changed with the engine (glyph handling), the fonts' character lists did not.
10. The 1.013 list (fishing station, alchemy chest) is still open: `docs/game-update-27081932.md`.
11. A door to another scene with a chest on the cart, and the morgue door while riding: the chest set down, the body
    handed over, as on 1.013 (`Teleport`'s arrival changed, above).

## Tools

- **`tools/game-asset-diff.py`:** a bundle's file name is a hash of its contents, so a changed bundle is a rename,
  and git pairs renames only up to a limit and a likeness. The script skipped every unpaired deletion and addition:
  the first run read 677 files and printed "the donkey's art: unchanged" while the character atlas, renamed, went
  unread. Fixed twice: `-c diff.renameLimit=0` (1,709 files), then the bundles git still left unpaired (964 deleted,
  1,117 added) paired by the asset paths inside them (962 pairs; 2,671 files). Only that run saw the atlas change.
- **`tools/build-all-nodeploy.sh`** (new): the compile check of every project of ours, nothing deployed (the 1.013
  audit ran a copy outside the repositories, with a wrong path for the bench).
- **QOL `tools/game-bundles.py`:** had the Unity version 6000.3.9f1 written in; it now reads the game's own from
  `globalgamemanagers` (all 23,708 bundles read without an error either way). New subcommand `mono` (a
  MonoBehaviour's fields: the head tables above were read with it).
- **`tools/game-old-bundle.py`** (new): the bundle that held an asset in an earlier game version (git's revision of
  the game folder), written to a file; a changed bundle comes back under a new name that git often cannot pair.
- **QOL `tools/game-bundles.py odin`** (new): a MonoBehaviour stored in Odin's binary format, decoded as a tree of
  named values (the baked dock points below were read with it).

## The power source test (2026-12-18)

The new scenario "a worker taken back from a power source while riding" failed four runs in a row at its set-up: the
test zombie was never seated. The fault was the test's, found by reading the game's data rather than guessing:

- **The station it picked takes no zombie.** The test took the first definition of interaction kind `PowerSource`
  with `canInsertZombie`: `zombie_source_1`. The baked dock points (`WgoPartBakedDataCollection`, read with
  `game-bundles.py odin`) of every `zombie_source` model, `zombie_source_1` and stone/marble 1 and 2, have
  `isForZombie = False` on every dock, in 1.014 and in 1.013.5 alike (old bundle found with `game-old-bundle.py`).
  `PowerSourceInteractionHandler` seats only on zombie docks, so its put can never seat anyone there, for a player
  either. 368 docks across the game's models are zombie docks (the decoder checked that way); among them
  `zombie_carousel` has 4. The game's save fixer `DropOrphanedCarouselZombies` describes a carousel's zombie exactly
  as that handler's put leaves it (free, not interactable, a dock on the carousel taken, in the conveyor zone): the
  carousel is the power source zombies work. The test now takes a definition whose model has a zombie dock.
- **How each station records its zombie.** The fishing station sets the station's `Worker`; a power source only marks
  its dock taken (`OccupyDockPoint`) and leaves `Worker` empty. The test checks each the way it records it.
- **A conveyor part is made by the game's factory.** `GameSceneData.AddWgoData(string id, ...)` makes a
  `ConveyorWgoData` for a conveyor id; a plain `new WgoData` is not one. The test uses the factory. It does not join
  the conveyor network (only `AddConveyorObject`, from the build tool and scripts, does), so the player's conveyors
  are untouched.
- **A zone.** The power source's put and take call `WorldZoneData.NotifyWgoDataChanged()` without a null check (the
  fishing station uses `?.`): outside every active zone they would throw. The test puts the power source on a spot
  inside an active zone (the same rectangle test `WorldZoneData.TryAddWgoData` makes), or skips saying so.
- Ruled out on the way: a part's missing variant (`''`, rotation -1) is normal for a part without variations; its
  docks are baked under that state (hash 16336), and the constructor already readies the dock table
  (`WgoData.cs:579`), so no `PrepareForGame` call is needed.
