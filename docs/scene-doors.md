# Riding through a door into another scene: the faults B1-B3 and their fix (design, 2026-12-19)

Status: **design agreed 2026-12-19 (decisions at the end), built 2026-12-19 (`SceneDoor.cs`, `Mount.cs` HandleSceneDoor; the door scenarios run in the game 2026-12-19, section 9; shipped in API 0.46.0 / Saddle Up 0.18.0)**. Measured by the self-test
`SceneDoorTests.RideThroughSceneDoor` (2026-12-19; its INFO lines `door-B1..B3`), the design read from game 1.014.3's
code and ours. Related: [indoors.md](indoors.md), [foals-indoors.md](foals-indoors.md),
[portable-chest.md](portable-chest.md) §4b, [persistence.md](persistence.md), [game-update-27480838.md](game-update-27480838.md).

## 1. What was measured

The door used: `tp_RT_scout_building_enter`, RuinedTemple (kept loaded on teleport) -> IntroScoutBuilding (an indoor
light; unloads when left); riding and the cart allowed indoors; a test donkey with its cart and a baby; leg 1 with
"stay mounted through doors" off, leg 2 on. All three faults confirmed in both legs:

- **B1, the view outlives the door.** Leaving a kept-loaded scene the mount's view survives, so the scene-change
  handling (`Mount.cs` ~507-533, only when the view is Unity-null) never runs: the ride carries on in
  IntroScoutBuilding (even with stay-mounted off), the instance's `SceneId` still RuinedTemple while `Follow` writes a
  Position taken in IntroScoutBuilding; `Park` saves that pair when he gets off there.
- **B2, a door read as leaving the game.** Leaving an unloading scene, `TryGetCurrentGameScene` fails for some frames
  (the current `GameScene` is Unity-null) and `MountRegistry.TickInner` (~456-482) calls `EndRideOnly("left the game")`:
  no `Park`, no morgue arming, stay-mounted never applies; the mount was left in RuinedTemple at (-101.6, 0.0, -246.1),
  ~297 from the keeper.
- **B3, the door noted from the wrong scene.** `GameScene.Start` of a freshly loaded scene writes
  `PlayerData.currentGameSceneId` (GameScene.cs:187-189) before the teleport moves the keeper (5 frames measured);
  `FoalsIndoors.IndoorsTick` copies it into `keeperWasIn` every frame (~109), so `ThroughDoor` and
  `CameThroughDoorJustNow` read the destination as the scene left, and a ridden mount's foals can't follow.

One root cause: the mod notices a door only indirectly (a dead view, frames without a scene).

## 2. Game facts the design rests on (1.014.3)

- Every teleport is `PlayerController.Teleport` (doors LazyExpression.cs:168/175, the map MapPageWidget.cs:414, flows
  Flow_TeleportPlayer.cs:73-97, fights FightingGameController.cs:780/1662); `ApplyTeleportArrival` (raises
  `OnPlayerTeleported`) has one caller (PlayerController.cs:805).
- Order inside `Teleport` (664-831): `CanTeleport` (may refuse) -> `ByTeleport` control taken (725) -> fade ->
  the old scene unloaded unless `DisabledUnloadOnTeleport` (695) -> loading screen -> `LoadScene` ->
  `FinishCrossSceneTeleport` (764-781: current scene, scene id, then `SetPosition`, `OnPlayerTeleported`, the light
  preset 666-667) -> fade back -> `ByTeleport` given back (796).
- Cancel: `IsAbandonedByMenuExit` (783-791) drops a teleport when `gameState != InGame`: no arrival, `ByTeleport` never
  given back. `GoToMenu` sets `gameState = MainMenu` (MainGame.cs:705) before `ClearCurrentGameScene` (724).
- No save can land mid-crossing: the game's only save is the end of sleep (EnergySystem.cs:95), and sleep ends a ride.
- Our mount is a temporary object (`isTempObject`, `ignoreChunkRegistration`, under `scene.transform`, Mount.cs
  1288-1298), in no scene's `wgoDataList`: moving it to another scene = destroy the view, set `SceneId`, spawn again.

## 3. The fix: one door record at the start of every teleport, the decision at arrival

**Rule for every cross-scene teleport while riding (doors, map travel, scripts):** decided once, at arrival, under
the black screen (control is not back yet at any measured door). The mount, cart and foals end up either wholly in the
destination or parked at the door in the scene left; never in between.

| Condition (in order) | Result | `Dismounted` reason |
|---|---|---|
| Ephemeral summon (old `TryMount`) | stay in effect: spawned again in the destination; else ends as today | `"scene changed"` |
| Stay-mounted not in effect (`StayMountedThroughDoors` && `MountRules.Allowed(StayThroughDoors)`) | ends at the door: Park in the scene left, at the start snapshot | `"scene changed"` |
| Stay in effect, `DismountIndoors` and the destination indoors | ends at the door, as above | `"indoors"` |
| Stay in effect, Cart style, cart not allowed there, not ephemeral | cart left at the door (scene left, snapshot); the mount moves on in Ride style; morgue armed | (`Unhitched`) |
| Stay in effect otherwise | moves: old view gone, `SceneId` = destination, view spawned at the keeper, cargo back on | none |

Implementation steps:

1. **Door record** (one Teleport prefix + postfix; the three Teleport patches, the chest's (CartChest.cs:1236-1269),
   the morgue's (MorgueHandover.cs:237-252) and this, merged into one class in a fixed order: record, morgue note,
   chest set-down). Recorded on every teleport, mounted or not: `FromScene`, `FromPos` (read before anything ran),
   `ToScene`, preset, cross-scene, from-kept-loaded, the save object, frame; when riding a snapshot of the ridden mount
   (`SceneId`, grounded `Position`, facing, `CartPoint()`, the cart-may-stay verdict judged now). Postfix: dropped when
   `CanTeleport` refused. A second teleport before arrival keeps the first `FromScene` and snapshot.
2. **Arrival:** `OnKeeperTeleported` marks the record arrived (no work inside the game's async call). B3: `doorFrom`
   and `doorFromScene` from the record; `keeperWasAt/In` only without a record (with a warning); `IndoorsTick` stops
   refreshing `keeperWasIn` while a record is in flight.
3. **In flight** = a record, `ByTeleport` still taken, `gameState == InGame`, the same save; a 120 s safety bound;
   cleared at control back, a new save, `gameState != InGame`.
4. **The registry's no-scene branch:** gone -> `ForceCleanup` (as today); `gameState != InGame` -> `EndRideOnly("left
   the game")` (real exits and the cancelled teleport only); in flight -> hold (the ride stays registered; one INFO);
   otherwise today's `EndRideOnly`, now with a warning.
5. **The ridden Tick, first thing:** an arrived, unhandled cross-scene record -> `HandleSceneDoor` (replaces
   Mount.cs 507-533 and its control-back wait; runs before `IndoorsTick`, so the parent is placed before its foals).
   In flight, not arrived: skip `Follow` in B3's early frames; return while the view is dead. Park from the snapshot
   (`Park(pc, reason, DoorSnapshot)`), never from the view. The cart left at the door: a data-only split (free cart in
   `FromScene` at the snapshot) then a Ride-style spawn; if the cart's ground was refused at the start, the ride ends
   at the door. Move: `Flight.Release`, `RestoreSeat`, destroy a live view, `SceneId = scene.Id`, `TrySpawn`; a failed
   spawn parks at the snapshot ("could not re-summon the donkey"). **Guard:** outside any record, a ridden `SceneId`
   that differs from the keeper's scene logs a warning and parks at its `Position` before `Follow` overwrites it.
6. **Morgue:** `Dismount` already arms on `"indoors"` and `"scene changed"`; reason strings unchanged (matched in
   Mount.cs:1119/1124, Flight.cs:1774, MorgueHandover).
7. **Dependency manifest:** `MainGame.gameState`, `GameSceneManager.DisabledUnloadOnTeleport`,
   `PlayerController.IsControlEnabledByType(ByTeleport)`, the Teleport postfix's `__result`.

**Data invariant:** a mount's `SceneId` always names the scene its `Position` belongs to; nothing changes the ridden
instance before arrival, one handler sets both at arrival, every failure parks at the snapshot. The side file
(Persistence.cs:277-278) and `LendCargoToSave` read that pair; a cart parked at a door in an unloaded scene lends its
cargo into that scene's queued drops (supported). Dormant and other-scene instances are never touched by a door.

**Alternatives rejected:** detecting the door from a dead view or no-scene frames (B1, B2); patching
`UnloadScene`/`Wgo.OnDestroy` (don't fire for a kept-loaded scene); deciding on `currentGameSceneId != SceneId` (fires
in B3's early frames); ending the ride in the Teleport prefix (needs the destination's indoor flag, only readable then
by reflection; the dismount shows before the fade; kept as a fallback, question 2); re-parenting the old view (its
pooled parts and chunks belong to the scene left; re-spawning was measured clean);
`MoveWgoDataToAnotherGameScene` (our mount is a temporary object).

## 4. Public API and docs

No public member changes. Behaviour changes to document: `Dismounted("scene changed")` raised at arrival with the
mount parked at the door; `"left the game"` only at real exits; a cross-scene door may raise `Unhitched` and
`"indoors"`; `IsMounted` stays true through the door's no-scene frames (`IsGameReady` false then); stay-mounted off
really ends the ride at every cross-scene door, from kept-loaded scenes too. Docs: api.md (98, 107, 152-155, 492-493;
`IsGameReady`'s "a frame" was 13-14 measured), reference.md (26, 336), indoors.md, foals-indoors.md, instances.md (94),
persistence.md (the invariant), portable-chest.md §5, self-tests.md, CHANGELOG, the `StayMountedThroughDoors` config
text (Plugin.cs:581-582: "at every door that loads another scene").

## 5. Tests

`RideThroughSceneDoor`'s verdicts become FAIL-level checks (the game's own frame counts stay INFO): leg 1 over (one
end, `"scene changed"`, at/after arrival; `SceneId` the start scene, within 1.0 of the snapshot; view and `WorldId`
there; not mounted); leg 2 over (still riding, no end; `SceneId`/view/`WorldId` the destination, within 1 of the
keeper; got off there: the pair consistent, a `BuildSideText` dry run the same; ridden again); back, both legs (never
`"left the game"`; leg 1 parked in IntroScoutBuilding by its door, viewless; leg 2 mounted on every crossing frame and
riding in the start scene after; cargo count unchanged); B3 (`doorFromScene` the scene left, `doorFrom` within 0.5;
leg 2 the baby in the parent's scene within 4; leg 1 the baby by its parked parent); the early-id frames leave the
mount's Position alone; the invariant for every test instance after every crossing. New cases: Saddle Up's defaults;
CartIndoors off with stay on (cart left at the door, mount moves in Ride style); other -> other (skip if no third
visited, quiet scene); a map-style `GDPointTeleportData`; a refused Teleport (no record left; the game's own error line
expected); the registry's no-scene decision as a pure function.

## 6. Risks to measure once built

The merged Teleport patches (chest and morgue scenarios stay green); `ByTeleport` given back on every path (log the
record's age at control back); frames from the event to `HandleSceneDoor` (must run before `ThroughDoor`) and the
spawn's cost under the black; API calls into a ride during the hold; quitting to the menu mid-crossing ends with
`"left the game"` and no warnings; the guard's warning never fires in a full run; the parked spot at a door looked at
by hand; B1's reach (the door table's cross-scene doors from kept-loaded scenes to outdoor lights, plus map points).

## 9. Open questions (the user's)

1. Babies of a ridden mount through a cross-scene door (stay on): those within 10 of the door (as FoalsIndoors does,
   recommended) or every baby out of reach (as calling the mount does)?
2. When the ride ends at a cross-scene door: under the black at arrival (recommended) or at the door before the fade?
3. Map fast travel with stay-mounted off: across scenes the mount is left where the map was opened, within a scene it
   comes along as today; keep, or leave the mount behind on every map travel?
4. Stay on, destination indoors with riding indoors off: reason `"indoors"` (recommended) or always `"scene changed"`?
5. `IsGameReady` during a crossing: false only on the no-scene frames (fix the doc), or false for the whole crossing?
6. A chest on the cart with stay on: keep setting it down at the door, or schedule the carry-through (§4b) now?

**Decided 2026-12-19 (the user):** 1. **every baby** of the ridden mount comes through (as calling the mount does,
`BringFarBabies`), not only those within 10 of the door; 2. the ride ends **under the black screen at arrival**;
3. map travel with stay-mounted off leaves the mount **only across scenes**; 6. the chest is **set down at the door**
(carry-through stays later). Taken as recommended (technical): 4. reason `"indoors"` for an indoor destination with
riding indoors off; 5. `IsGameReady` false only on the no-scene frames, the doc's "a frame" corrected.

**Built 2026-12-19** (`SceneDoor.cs`; 8 door scenarios, first run 89 passed, 0 failed; map travel and other-to-other
skipped: no map point in another visited scene on the test save). Two points settled after the build: the chest's
door step is `CartChest.SetDownAtDoor`, so `TeleportDataBase.CanTeleport` counts for the chest feature alone (a game
change to it freezes the chest, never the mod; the per-feature policy of dependency-check.md); foals set to follow the
keeper on foot (or to come indoors) within 10 of a cross-scene door now go through it with him even when the ride ends
and their parent stays parked at the door: they follow him, as that setting says (before, B3 kept them back).
