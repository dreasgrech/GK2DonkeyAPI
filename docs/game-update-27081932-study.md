> Raw study by a reading agent (2026-12-02), kept as the detail behind `game-update-27081932.md`. Not proofread line by line; where it says "inferred" it was not read in the code.

# Game update 27081932 (1.013.x): what it means for GK2 Donkey API

Read-only study, 2026-12-02. Game sources: `decomp_27081932` (new) against `decomp_26734308` (old), the per-class diffs in
`audit_27081932\diff-<Class>.txt`. Our sources: `Documents\GitHub\GK2DonkeyAPI\src\GK2DonkeyAPI` (paths below are relative
to it unless said), the library at `Documents\GitHub\GK2DreasUI\src`. "Inferred" marks a conclusion not read directly from
code (asset values, timing, what players will do).

Already established and not redone: the changed members of the dependency manifest (StartPath overload, DropItem,
Flow_GoTo.GoTo, SetControlTakenType, the two SetPositions, CompleteVisualPartsLoad, the ZombieWgoData ctor); the API
compiles against the new game.

---

## 1. Drops: the new queue

### What the game does now

- `DropSystem.DropItemInternal` (DropSystem.cs:357) places a drop in the world only when
  `IsSceneReadyForDrops(worldId)` (369: the scene is loaded **and** its `GameScene.IsReadyForDrops`, i.e. its
  `QueuedDropPlacer` exists, GameScene.cs:66, created at the end of the scene's init, GameScene.cs:232) **and** the spot is
  in the camera now (`IsDropSpotVisible`, 388: a 1x1x1 box at the spot, `ChunkManager.IsBoundsVisibleNow`, layer
  `QueuedDrops`, state `Visible`, not the prewarm band) **or** the spot is exactly the keeper's own drop spot
  (`DropData.IsPlayerDropPosition`, DropData.cs:152: `GetPlayerDropPosition(player pos, dir) == pos`). Before: only
  "is the scene loaded". Everything else goes to `GameSceneData.AddDropToQueue` (GameSceneData.cs:207).
- `DropItem` itself is unchanged in what it returns: **true** for a queued drop too (DropSystem.cs:85-87). Its
  decompiled text is identical (`old-DropItem.txt` = `new-DropItem.txt`); the manifest flags it because its IL changed:
  the call `DropTechPoints(pos, r, g, b)` now passes the new optional `followPlayer = false` (DropSystem.cs:53, 269).
  The behaviour change is in `DropItemInternal`, which it calls.
- The queue: a queued small (`ItemSize.Small`, not WGO-linked) item merges into a queued drop of the same id within
  0.5 (xz) (GameSceneData.cs:214-232); otherwise a new `DropData` for **the same Item instance**, with its rot timer
  started (`TryStartAutoDestroyTimer`, 236; new: queued bodies rot like placed ones, DropSystem.cs:143,
  `SpawnQueuedCorpseGrave` 192). The old merge (by id, any size, whole scene) is gone.
- `QueuedDropPlacer` (new) registers a chunk proxy per queued drop; when its spot becomes visible it calls
  `PlaceQueuedDrop` (GameSceneData.cs:241): out of `queuedDrops`, `AddDrop` (into `droppedItems`, view spawned). Up to
  8 a frame, from `GameScene.Update` (GameScene.cs:339). `ProcessQueuedDrops` (all queued drops placed at scene init) is
  removed.
- `GameSceneData.RemoveDrop` (291) removes from both lists (as before) and the placer unregisters the proxy
  (`HandleDropRemove`). New `FindDrop(SGuid)` (272) searches both lists; the game's own `Flow_RemoveDrop` and
  `Flow_SetDropPosition` now use it.
- A save loaded: drops in `droppedItems` get their views with `restoreFromSave: true` (GameScene.cs:529): **no world
  placement any more** (DropView.cs:544), they stay exactly where saved. Before, every load re-ran the placement.

### Our calls of `dropSystem.DropItem`, one by one

| Call | What follows | Queued drop effect | Verdict |
|---|---|---|---|
| `Cargo.cs:298` (Attach: an item that does not fit the re-summoned cart, standing cart, at `CartPoint`) | nothing | lies queued until the spot is on screen, then appears | no effect: the item is in the save (queuedDrops is serialized, GameSceneData.cs:23) and appears when seen |
| `Cargo.cs:1197` `SetDownHeld` (riding, hands emptied, the keeper's drop spot) | `RemoveOverheadItem` | the keeper's own drop spot is never queued (exact `GetPlayerDropPosition` result) | no effect |
| `Cargo.cs:1244` `DropBehindCart` (spot from `GetPlayerDropPosition` run from an anchor behind the cart) | `MeasureSetDown` (1298) looks for a `DropView` after 1 s | not the keeper's spot, so judged by visibility: queued when the spot is outside the camera frustum (cart at the screen's edge) | no effect on items; the measuring log line is silently skipped (view null, 1311). Log only |
| `Cargo.cs:1353` `DropAtKeeper` (keeper's drop spot, or his own position) | nothing | keeper's spot: never queued; his position: always on screen | no effect |
| `MountInstance.cs:811` `SetDownCargo` (standing cart, `CartPoint`) | `CargoRig.Forget` | may be queued (a mod removing an off-screen cart) | no effect: queued with its item, placed when seen |
| `MountRegistry.cs:746` (cleanup) and `:993` (removal, zombies) | `Forget` / count | as above; at a scene teardown the scene is not ready, queued (as before for unloaded scenes) | no effect |
| `MountRegistry.cs:1150` **lend to the save** | looks up the `DropData` by reference in `droppedItems` **then `queuedDrops`** (1165); `TakeCargoBackFromSave` `RemoveDrop`s it (1207) | a cart standing off screen now lends into `queuedDrops` instead of `droppedItems`; found by the second lookup; `RemoveDrop` clears both lists and the placer's proxy | no effect. The queue's merge (a Small item into a queued one of the same id within 0.5) gives the same outcome as 1.012.9's placed path, which already merged Small items into a drop within 0.75 (`TryAbsorbIntoNearbySmallDrop`, unchanged) and which the "dropped as copies" branch (1171-1174) covers |
| `Persistence.cs:872` (a restore that failed puts its taken items back down) | nothing | as above | no effect |
| `Corpses.cs:236` the body at the crossroads point | `RaiseCorpseLeft`, notification | the crossroads is almost always off screen: **every redirected body is now a queued drop** until the keeper looks at the point. Its rot timer runs (as on the ground; `NeverRot` adds `NeverAutoDestroyDropSerializedItemProperty`, honoured for queued drops too, DropSystem.cs:143-) | no effect in play: the game's own delivery (`Flow_DropItem`) goes through the same queue. **The self-tests need a change** (below) |

Lookups by GUID: `Persistence.TakeDropBack` (Persistence.cs:1058) and `SelfTest.Corpses.FindDrop` (Dev/SelfTest.Corpses.cs:50-51)
already search both lists. Nothing of ours reads `droppedItems` alone in shipped code.

### Where it would bite

- **Corpse self-tests (code change, tests only).** `CorpseDelivery` passes on a view (Dev/SelfTest.Corpses.cs:154-157) and
  fails "no view although the keeper is near" when the keeper is within 60 of the point; the cluster test expects
  `views.Count == took` (271) under the same rule. A queued body has no view by design now whenever the crossroads is
  off screen, near or not. Judge by "in `queuedDrops` (off screen) or has a view (on screen)" instead of distance; the
  "placed at the point" check (< 1) still holds (queued = raw point) and the rot-timer check holds (started in the queue).
- **Showcase director (dev tool, code change).** `tools/GK2ShowcaseDirector/Shots.cs:1449` and `:1498` find the items it
  made by GUID in `droppedItems` only; a queued one is missed and its cleanup leaves it in the world. Use
  `GameSceneData.FindDrop(SGuid)` (new) or scan `queuedDrops` too.
- **Lent cargo on the first load of a 1.012.9 save** (`SaveCodeFixes.Apply`, `< 1013`): `RequeueSavedDrops`
  (SaveCodeFixes_Helper.cs:4225) moves **every** saved drop into the queue with `PreferSavedPosition`; `RelocateSunkenDrops`
  (4160) first moves any drop lying more than 2 below the lowest enabled GD point within 10 (xz) **onto that GD point**.
  `TakeDropBack` finds a requeued item (both lists). A cart parked well below nearby GD points (a pit, a lower terrace,
  inferred to be rare) would have its cargo moved to the GD point, beyond `ReclaimRadius` 3 (Persistence.cs:77): the item
  "stays where it is" on the ground, not lost. In-game check below.
- **Duplication / loss:** none found. Every path that drops then forgets the item leaves it in exactly one list; every
  path that drops then takes back finds it in either list; `RemoveDrop` clears both.

### The other drop diffs

- `DropData` (diff 59): `IsPlayerDropPosition` split out; `PreferSavedPosition`; `AddItem`/`CanAddItemCount` now use the
  field `this.item` (they compared the argument with itself before: the old queue merge was broken). No effect.
- `DropView` (662): placement on spawn skipped for restored/saved spots; small drops spawn toward the player; big-drop
  footprint blocked check; `WaterSensor` on big drops and "unwater" only within 8 of the keeper (a big item that falls into
  water far from him waits there instead of being moved to his feet); fall recovery for drops (2.5 below the ground
  sampled at spawn: returned); drops lying on a hidden/removed WGO fall (`WakeDropsSupportedBy`, called from
  `Wgo.WakeDropsLyingOnThis`); `CheckCollectDistance` (DropView.cs:1087): collecting only within 4 of the keeper, an
  Error line otherwise. Our cart cargo is drawn with our own copies of `DropViewAtomMesh`, not `DropView`s: no effect.
  Items set down behind the cart: placement may differ by a few hundredths (log line of `MeasureSetDown` only).
- `DropSearcher` / `DropCollector` (11 each): the 4-unit collect distance. Auto-collect only. No effect.
- `BigDropViewPools` (13): `Release` resets the borrowed element's selection tint. Our `Detach` gives the cargo views'
  pictures back with `Deactivate` (Cargo.cs:796-806), so a panel tint left on is now cleared by the pool. Positive, no action.
- `Flow_RemoveDrop`, `Flow_SetDropPosition` (28/36): find queued drops too; `SetDropPosition` places a queued drop first.
  Game scripts only. No effect.
- `CrowNest` (36): quest items collected after 1 day (others 2); queued drops are collected too; still Small items only and
  never `NeverAutoDestroy` (CrowNest.cs:117-141). Cargo is big; crossroads bodies with NeverRot are exempt. No effect.
- `Flow_TryToAddCorpseToPallet` (15): skips a pallet being demolished. Our `PalletPrefix` (Corpses.cs:409) either takes the
  body to the crossroads or lets the game's (new) code run: no effect.
- **The overhead item (big-drop carrying):** `PlayerData` overhead members, `BigDropInteractionHandler`,
  `PlayerInteractionComponent.CanInteractWithDrop` unchanged (the PlayerInteractionComponent diff is a ladder hint only).
  No effect.
- **Persistence's side file:** names GUIDs only; the items live in the save as drops (above). `SaveSystem` unchanged in this
  update. No effect beyond the first-load fixers above.

---

## 2. The keeper's body

### What the game does now

- **Fall recovery** (PlayerPhysicalBody.cs:636 `UpdateFallRecovery`): runs only while the body is **dynamic**
  (FixedUpdate returns early and resets it while kinematic, 612-614). It samples the body position every 50 physics steps
  once he has been grounded 10 steps in a row; off the ground and 25 or more below the last sample, it logs
  `#FallRecovery#` (Warning) and calls **`PlayerController.SetPosition`** (663) with the sample before last.
- **Any placement resets it:** `PlayerPhysicalBody.SetPosition` (293) calls `ResetFallRecovery` (329) unless it is the
  recovery's own call; `ResetSimulationState` too (264). After a reset nothing can fire until he has stood 10 steps on
  ground again.
- `MoveByPosition` (378) uses `rb.MovePosition` with a pending kinematic target, optionally snapped to the ground below;
  `PlayerController.MovablePosition` (the game walking the keeper on a path) goes through `SetMovablePosition` (885) with
  `snapToSurface: true`. The pending target is applied when the body turns dynamic or by the next `SetPosition`.
- `SetControlTakenType(ByTeleport, false)` (PlayerController.cs:356) now also makes the body kinematic through the new
  `PlayerDynamicType.ByTeleport` (appended at the enum's end: the existing values, `ByLadder` among them, keep their
  numbers). `TakenControlType.ByTeleport` itself is old. `Flow_TeleportPlayer` gives control back if the teleport did not
  start.
- `PlayerLocalAreaMovement` reads the body's `Rb.position` instead of the transform. `PlayerView` drops an unused
  `movementAdjustComponent`. `PlayerAnimation`: blink fix. `SpecialPhysicsCastUtils`: the drop fallback search
  (`TryGetFallbackDropPosition`) lands only on ground layers 11/12 and not inside an obstacle; new
  `TrySnapDropPosToReachableGround`, `IsBigDropFootprintBlocked`. `GetPlayerDropPosition`'s ring search is unchanged.
- `LadderInteractionHandler`: "climb up/down" hints. `LadderPlayerState` (unchanged) still sets `PlayerDynamicType.ByLadder`.

### Against our code

- **Jumps and flying (`Flight.cs`):** the flight takes the body with `SetNonKinematicFlag(ByLadder, false)` (1279): kinematic,
  so the recovery is reset every step and can't fire in the air. The landing hands it back with `pb.SetPosition`
  (PlayerPhysicalBody's, 1386: resets the recovery again) then `ByLadder` true (1396). After landing nothing can fire for
  10 grounded steps. `GiveBack` making the body dynamic calls the new `ApplyPendingKinematicTarget`, which only acts within
  a step of a game `MoveByPosition` (a game path walk, which ends the ride anyway). **No effect.** The flight's own
  comment on `MovePosition` and the smoothing (Flight.cs:1388-1394) still describes the game's `SetPosition` correctly
  (rb.position, transform, playerData).
- **Doors while flying/riding:** a door now makes the body kinematic for the teleport (ByTeleport). `ForceDown(move:false)`
  hands the body back; it stays kinematic until the game gives control back. `SafeSpots` already resets its clocks while
  kinematic (SafeSpots.cs:155). Mount.cs:1011 already ignores `TakenControlType.ByTeleport` for the dismount rule. **No
  effect** (the flight log line "the body is the game's again (kinematic True)" can now read True at a door: harmless).
- **The ladder flag:** `Flight` borrows `ByLadder`, "the one type the game never sets (its ladder is unused)". The ladder
  state still sets it (LadderPlayerState.cs:22/39, unchanged); the new climb-up/down hints suggest ladders are in use in
  1.013 (inferred, no asset read). A ladder can't be entered from the saddle (the ladder state is not `FreePlayerState`:
  `WhyMustDismount`), and the interaction is paused while flying (docs/flying.md:1417-1424). **No effect expected**; noted.
- **Never lost (`SafeSpots.cs` + `PlayerController_SetPosition_Patch`, Patches.cs:404):** our watchdog catches "falling
  into nothing" after 1.2 s with no ground within 30, "under the ground" after 0.5 s, "below the world" 5 under the
  scene's lowest spot after 0.3 s. The game's recovery needs a 25-unit fall from a grounded sample. In practice ours
  fires first; our `Return` uses `pc.SetPosition`, which resets the game's recovery: no double teleport. When the game's
  fires first (FallGuard off, or a fall into a pit with ground 25-30 below, where our "falling" rule sees ground), it
  calls `PlayerController.SetPosition`, so **our postfix sees the game's recovery teleport and calls `NotePlaced`**
  (record quiet 1 s, watch quiet 0.3 s). **That is right**: it is a placement, and the spot it puts him on is a sample of
  his own ground, then judged by our watchdog like any placement. The game's spot is not run through our `Verify`
  (inferred harmless: it is where he stood grounded). **No code change.**
- **The self-tests of never lost** place the keeper with `PC.SetPosition` (Dev/SelfTest.cs:591): every placement resets the
  game's recovery, so "a unit under the ground", "fifty under", "dropped from 25 up" are not interfered with (read).
  A `#FallRecovery#` warning line would only come from a real walk-off fall.
- **Mounting, seat, hitch** (`MountInstance.cs:619`, `:932` `pc.SetPosition`): now also clear `movablePathPosition` and the
  recovery. No effect.
- **HeadReroute, mounted combat:** patches on `PlayerData` overhead members, `PlayerInputHandler.UpdateInput` (its diff is
  the hotbar loop only), `Projectile.Launch`, the player states: unchanged. `PlayerPhysicalBody.LockMovement` and
  `StopMoving` (our patches) unchanged. No effect.

---

## 3. Views

- **`WgoPart` (237):**
  - `SetSelectionTint` now tints only cached `Object3D`s that are children of the part (WgoPart.cs:361) plus registered
    "borrowed drop views". We never move a game `Object3D` out from under its part (all our `SetParent` calls move our own
    objects: Cargo.cs:1974/2006, CartChest.cs:711, LampHang.cs:166, Looks.cs:3132, RiderLeg.cs:66). No effect.
  - **New: `DropViewAtomMesh.Activate` registers itself with the nearest parent `WgoPart`** (DropViewAtomMesh.cs:574,
    `RegisterBorrowedDropView` WgoPart.cs:385). Our cargo views are `DropViewAtomMesh` copies inside the cargo holder,
    which hangs under the cart parts (Cargo.cs:1970-1974, 2003): they now register with the donkey's `WgoPart` and take
    the part's selection tint when the game tints it. The game tints WGOs **only in build mode** (callers of
    `Wgo.SetSelectionTint`: BuildController.cs:923, BuildObjectSelectionPointer.cs:330 for remove/move selection,
    WgoBuildPointer.cs:1083/1108 for the zone's objects while an extension is placed); never on hover in play. Our Cargo
    tab's tint (`ApplyTints`, Cargo.cs:744-770) can't meet it (the journal and build mode are not open together). Our
    `Detach` calls `Deactivate`, which runs `ReleaseBorrowed` -> `UnregisterFromTintOwner` (DropViewAtomMesh.cs:339-343,
    625-): **read, no entry is left in a pooled part's list**. No effect.
  - The part's capsule collider waits for the keeper to step out before it is switched on again
    (`EnableCapsulePhysicsColliderWhenPlayerLeaves`), and `disableCapsulePhysicsColliderWhileMoving` (new serialized flag,
    every WgoPart MonoBehaviour in the asset diff grew 4 bytes) lets a walking WGO drop its collider while its
    `MovementComponent` moves. Our donkeys move by our own code (no `MovementComponent` path); only the game's delivery
    donkey uses one. We never touch capsule colliders. No effect expected (the flag's value on `npc_donkey` is not read:
    inferred).
- **`Wgo` (452):** walker collider binding (above); fishing-station handler; zombie "no rod" icon; pinned-recipes chest
  bubble; `WakeDropsLyingOnThis` on destroy/hide/despawn; conveyor link repair; `IsBuildRemovable` refuses an object whose
  data isn't the world's (`GetWgoData(uid) != data`) and custom-tag `alchemy_chest`; the destroy craft no longer moves the
  inventory into the craft output (WgoData now drops it at the craft's end). `CompleteVisualPartsLoad` gained one conveyor
  call (manifest). Our patches on `Wgo.CompleteVisualPartsLoad` / `OnDestroy` and our use of `Spawn`,
  `UpdateChunkVisibility(bool)`, `TryRegister/UnregisterInChunkManager` are unchanged. No effect.
- **`WgoData` (117), `WGODef` (39):** `isChangingId`; alchemy boost expressions; destroy-craft inventory drop;
  `FishingStation = 49` appended (existing values unchanged); `UsesHeroPortrait`. No effect.
- **`ConstructorPartPool` (83):** a path that fails to load is never retried (an Error line). We don't use the pool directly
  (no reference in our code); our donkey views borrow parts the game loaded. No effect.
- **`AnimationComponentBase` (187), `AnimationEventReceiver` (23):** a "wait for the clip to finish" service
  (`AwaitClipFinished`, animation events `SubscribeAndAwait` / `InvokeAndRelease`), cleared on pool reset and disable. Our
  patches (`SetDirection` x2, `SetState`, `SetTrigger`, `OnAnimationStepCompleted`, `PlaySound`) are on members the manifest
  calls identical and none of them is touched by the diff. Sounds (Sounds.cs:1273/1298) unaffected. No effect. (Inferred:
  if a 1.013 clip on the donkey's animator carries the new events, the game's receivers handle them; we add no animator of
  our own.)
- **`Object3DSubMesh` (58):** `SetSelectionTint(…, 0)` on a submesh without a tint is skipped; clearing a tint on an inactive
  renderer re-applies the material (`ApplyMaterial`). Our colours live in the game's material cache that `ApplyMaterial`
  re-applies (Colors.cs:25, 1323-1336), so a re-apply keeps them. No effect.
- **`PlayerSkinHelper` (35):** `playerStandardCustomizationData` is a property now (a new default each read);
  `GetPortraitPreset`. We don't use it. No effect.
- **`UISkinColorMaterialSync` (new):** copies the skin colour shader values onto UI graphics (used by `UIWorkerIcon`). UI only.
  No effect.
- **`SetWgoVariationAction` (new):** a conditional drawer action applying a part state to a WGO found by definition id.
  Could only reach a donkey if a drawer targets `npc_donkey` (inferred: none). No effect.
- **Lantern / LampHang:** the lighting classes we touch (`LightEnvironmentPreset`: `KeepStaticAcrossPlayMode` attributes
  only; `LightRTManager`, `DayNightLight` named in comments only) — no effect. `FireSourceLight`, `LightFaker`,
  `SwitchLightPolicy` changed; we don't use them.
- **`ChunkManager` / `Chunk` (280/22):** unregister by set and per-chunk height rebuild; dead objects skipped; new
  `QueuedDrops` layer, `IsBoundsVisibleNow`, `IsCullingEnabled`. Our donkeys spawn with `ignoreChunkRegistration: true` and
  are shown by `UpdateChunkVisibility(true)` (Mount.cs:1300-1305, CartChest.cs:127-128 for the stand-in); the chest on the
  cart goes out of and back into the chunk system through the game's own `Wgo.TryUnregister/TryRegisterInChunkManager`
  (CartChest.cs:29-30). We don't rely on chunk culling. No effect. (`Wgo.IsCollidersPending` makes a queued drop wait up to
  15 frames for a WGO near it whose colliders are pending; a hidden chest returns false: no effect.)

---

## 4. Zombies and corpses

- **`ZombieType.Fisher` (new, appended)** and the whole fisher behaviour in `ZombieWgoData` (most of its 1,232 changed lines:
  states, bait, an 8-slot fisher cargo moved along on the data copies like the gardener's, fishing to `chest_fishing`).
  The rest of the ZombieWgoData diff: gardener cargo 4 -> 8 slots (`ExpandGardenerCargo` fixer), a caretaker stuck-target
  abandon, `CrafterStopCraftActivity` / mastery fixes, quarryman/fighter cases filled in. What our zombie code calls —
  `ZombieSystemData.GetZombie`, `ZombieWgoData.ZombieItem` / `SetZombieItem` / `Name`, `ZombieType`,
  `CaretakerCurrentTargetUniqueId`, `ConveyorTransporterCurrentTargetUniqueId`, `PutZombieFromStoreToGameScene` — is
  unchanged (`ZombieSystemData` has no diff).
- **`FishingStationInteractionHandler` (new): needs a code change.** It is a zombie station built like the others
  (FishingStationInteractionHandler.cs): `Interact` takes the worker back with `MainGame.PlayerData.HasFreeOverheadSlot` as
  the only gate, then `UnAttachFromWgoData` and `PutZombieFromGameSceneToStoreForPlayer`; `HasInteraction` and
  `FormInteractionInfo` ask the same. It is the one new caller of `PutZombieFromGameSceneToStoreForPlayer` (old vs new
  caller list compared). Our `ZombieStations_TakeBack_Patch` (HeadReroute.cs:400-433) lists every station handler so that,
  riding the cart with `CargoZombies` off, `HasFreeOverheadSlot` says no for the station's question
  (HeadReroute.cs:464-468). Without the fishing station in that list, riding the cart with room and zombies off the cart,
  "[E] Take" on a fishing station is offered and taken: the zombie goes to the head and the empty-hands rule lays it on the
  ground (the bug of 2026-10-05 through a new door). With `CargoZombies` on it goes onto the cart (right). Add
  `FishingStationInteractionHandler` `Interact`, `HasInteraction`, `FormInteractionInfo` (all three declared by the class)
  to `TargetMethods`. The class is core (game-code.txt:19): the next manifest lists the new members; fine on a rebuild.
  Taking a fisher off its station also drops its fisher cargo at the station (`FisherDropCargo`, the game's).
- **Putting a zombie onto the fishing station from the cart** uses the base `TryGetInsertableZombieOverhead`
  (`PlayerData.TryGetOverheadItem`, patched by us to look at the cart) and `PutZombieFromStoreToGameSceneAsCommon`, the same
  pair the other stations use. Expected to work as at the others; in-game check below.
- **The chest on the cart vs. zombies (`CartChest.ZombieTargets`, CartChest.cs:351):** fishers deliver to and take bait from
  `chest_fishing` only (`FisherGetChest`, ZombieWgoData.cs:7714), which is not one of our three chests (CartChest.cs:155).
  Caretakers (the target we guard) gained `CaretakerAbandonStuckTarget` (diff hunks `-4361`, `-4601`, `-4613`): a caretaker
  drops its target only when `CaretakerCurrentTarget` is **null** (the WGO no longer in the world) or it was waiting on
  other caretakers; a chest riding the cart is still in the world (hidden), so nothing changes for it; and we refuse the
  pickup while a caretaker targets the chest anyway. No effect. (Pre-existing, unchanged: gardener and quarryman targets
  aren't checked either.)
- **`ZombieWorkerStateCondition`, `ZombieType`:** Fisher case. No effect.
- **`UINewBodyNotification` / `UINotificator`:** the body notification has a name label; any notification whose text wraps to
  three lines gets tighter line spacing (not for Asian fonts). Our crossroads notification is
  `ShowSimpleTextWithIconNotification` (Corpses.cs:578), unchanged in signature; it just gets the tighter spacing when
  three lines long. No effect.
- **`Flow_TryToAddCorpseToPallet`:** above (§1). No effect.
- **`CrematoriumCremation`:** the zombie limit comes from a player flag (`IsZombieLimitActive`, migrated by
  `MigrateZombieLimitFlag`). Not ours.
- **`RiverDumpInteractionHandler`:** throwing bodies in the river is refused while `disallow_throw_bodies` > 0 (set early in a
  new game, `EnableDisallowThrowBodiesBeforeFirstGraveSign`). We don't use the river. No effect.
- **The crossroads delivery (`Corpses.cs`):**
  - The bodies are queued drops when the point is off screen (§1). The game's own drops go the same way.
  - **The walk (`GoToPrefix`, Corpses.cs:465):** `Flow_GoTo` now passes `teleportIfUnreachable: false` (diff-Flow_GoTo),
    so the game's walks no longer jump over long or unreachable legs (`CanTeleportOverLongLegs`, MovementComponent). Our
    replacement call (Corpses.cs:514-515), rebuilt, binds the new 10-parameter overload with the default **true**: our
    walk to the stand point keeps the old jump-over behaviour while the node's own walks lost it. The comment says it is
    "the node's own call with our destination". With `false`, an unreachable stand point ends in
    `OnDestinationReachFailed` (an Error line "MC: … cannot reach destination", the finish callback called, the
    `full_cycle_back` event of a success not fired: inferred from MovementComponent.cs:1123-1139) and the delivery could
    hang. Keeping `true` is the safer choice; **write it explicitly** (`…, null, MovementComponent.DestinationType.Position,
    teleportIfUnreachable: true`) with a comment, so the choice is visible and a later default can't flip it.
  - `MorgueHandover` reads `PlayerData.CurrentWorldZoneData`, set by `UpdateWorldZone`, which still runs every physics step
    before the kinematic early return (PlayerPhysicalBody.cs:608-614). Doors now make the body kinematic: the zone is still
    read. No effect.
- **Save fixers for zombies:** `ExpandGardenerCargo` (gardener cargo 8 slots, overflow placed nearby), `MigrateZombieLimitFlag`.
  A zombie on our cart at save time is lent to the save as a WGO-linked drop with its `ZombieWgoData` intact; neither fixer
  touches items. No effect.

---

## 5. Everything else near us

- **`MovementComponent.OnMovementStarted`** changed `Action<float>` -> `Action`: **we don't subscribe** (only Corpses.cs:514
  calls `StartPath`; no `OnMovementStarted` / `OnMovementStopped` anywhere in our sources). No effect.
- **`MovementSystem`** (24): each moving object updated in a try/catch (an exception no longer stops the others). No effect.
- **`PlayerData`** (240): hotbar 8 slots (`pinnedItems` 4 -> 8, `EnsureHotBarSlots`), `pinnedRecipes`, using items from a
  clicked bag stack, tech points on use dropped as following orbs, `IsZombieLimitActive`. Nothing of the overhead members.
  No effect.
- **`WorldData`** (27): `ChangeWgoId` sets `isChangingId`. **`WorldZoneData`** (35): gardener check per zone, quality
  expressions only in game. Our `WorldZoneData.TryAddWgoData` patch (CartChest.cs:1267) target unchanged. No effect.
- **`GameScene`** (91): the queue (§1). **`ChunkManager`/`Chunk`**: §3.
- **`CraftComponent`** (322): repair of a lost current craft (`TryRepairLostCurrentCraft`, fixer `RepairLostCurrentCrafts`),
  crafts finished by the player notified, waiting-for-result. Our chest guard uses `IsDestroyingCraftActive`, `IsStarted`,
  `HasCraftsInQueue` (CartChest.cs:459-468), unchanged. No effect.
- **Save fixers** (SaveCodeFixes.cs, new blocks `< 1013`, `< 1013f`, `< 1013.1`, `< 1013.2`, and `ApplyAfterAssetFixes`
  `< 1013.3`): `RepairLostCurrentCrafts`, `RelocateSunkenDrops`, `RequeueSavedDrops` (§1), `EnableDisallowThrowBodies…`,
  `GrantMissedChurchDonationBoxInspiration`, `ExpandGardenerCargo`, `RestoreAlchemyChest`, recipe/tech revokes and unlocks,
  `HideNewAlchemyFormulas`, quest item gifts, `SpawnWgoOnGdPointIfMissing` (hypno charger), conveyor link repair flags,
  `CancelMarkedDemolitions`, `LowerCorpseCountToExisting`, `MigrateZombieLimitFlag`, `MoveHomeChimneySmokeToUpgradedHome`.
  - Our **hidden chest** (a chest riding the cart is at the save shown and zoned at the cart, taken back after:
    CartChest.cs:604-672): `CancelMarkedDemolitions` only clears demolish crafts (we refuse to load a chest with one);
    nothing else touches plain chests. No effect.
  - **Kept donkeys:** not in the save (side file). No effect.
  - **Cart cargo** (lent as drops): `RelocateSunkenDrops` + `RequeueSavedDrops`, §1: a check.
  - `LowerCorpseCountToExisting` (SaveCodeFixes_Helper.cs:1664) lowers `cur_bodies_count` to the `body_corpse` items it
    finds in drops (both lists), graves, pallets, tables, the head. A corpse on our cart is in the save as a lent drop:
    counted. A corpse at the crossroads is a drop: counted. No effect.
  - **`RestoreAlchemyChest`** (1085) spawns a plain **`chest`** with custom tag `alchemy_chest` in `RuinedTemple` when it is
    missing, and `BuildMoveHelper` now makes that tag not removable as well as not movable (the game's Move already
    refused it before this update). **Our chest pickup has no such check**: `IsChest` accepts any `chest`
    (CartChest.cs:155-157) and `WhyNotPickUp` (429-489) never looks at the custom tag or `Wgo.IsBuildMovable`. The cart can
    carry off a chest the game protects (pre-existing gap; the update shows the game cares about this one: it was lost in
    players' saves). `RuinedTemple` is the main outdoor scene (docs/portable-chest.md:72), so the cart can reach it.
    **Code change:** refuse when `BuildMoveHelper.IsCustomTagNotMovable(d.CustomTag)` (public static,
    BuildMoveHelper.cs:31; the game's own Move uses it through `Wgo.IsBuildMovable`, Wgo.cs:2465), with the "can't be
    moved" answer. docs/portable-chest.md's allow-list reasoning (60-72) assumed every `chest` is player-built.
- **`GameSaveVersion`** (88): postfix compared by numeric segments. We never read the save version. No effect.
- **`UISaveSlotsWindow`** (83): gamepad up/down navigation with looping. No new copy/rename/delete of slots. No effect on the
  side file.
- **`HUD`** (122): the keyboard hotbar (now 8 slots) moves in fight mode at 1280x720 and smaller. We draw nothing on the
  HUD. No effect (a look at the bottom of the screen at the end of the in-game checks is enough).
- **`UIGameSettingsWindow`** (114) + **`GameSettings`** (160): the FPS-lock row becomes a VSync frame-divider row with
  monitor-dependent labels when VSync is on; `UISwitchButton` clamps its index. Same rows, same `UISwitchButton` type.
  The library's `TemplateOf` (GK2DreasUI SettingsRows.cs:271) copies the first non-Language `UISwitchButton` whose value
  follows the language font: unchanged in kind (the FPS row's labels are plain numbers as before). The strip goes under the
  game's last setting row (SettingsRows.cs:309-). No code effect; a look in game (below). The API repo's `lib` copy is an
  older commit; the same classes are touched, so the same verdict.
- **LazyBear:** `TextStyleComponent.SetCustomLineSpacing` (new, used by the notifications), `UIButtonCollider` click order,
  `SmoothMouseWheelScroll` ignores the axis a ScrollRect doesn't scroll, `GameKey` gains `UseHotBarItem5-8`,
  `AlchemyRecipes`, `PinRecipe`, `BuildingDetails`, `TakePinnedItems`, `PinCountLess/More`, `AlchemyRemove`.
  `CodeModLoader`: `AssemblyResolve` unhooked before it is hooked again (no double handler after a domain reload).
  `LanguageModLoader`: hooks rebound for play mode. The Mods window's BepInEx check (`BepInExPluginHealth`) is unchanged.
  No effect. **The default keys of the new game actions live in assets (not read)**: check them against ours (below).
- **`ListenerVolume`** (new): the game sets `AudioListener.volume` to 0 while the window has no focus. Our sounds go through
  the same listener and nothing of ours sets the listener volume. No effect (a bench run in an unfocused window is silent).
- **`Flow_SetControlActive`**: a late "control on" from one flow no longer undoes another flow's "control off". Helps our
  talk-while-mounted reading of `ByFlow`. No effect.
- **`Flow_SetTriggerToAnimator`** (109): new option `useOnFinished`: the script waits for the started clip to fire the new
  `InvokeAndRelease` event (armed by `SubscribeAndAwait` at the clip's start) before going on. If the clip stops playing
  first, `MonitorClipAwait` drops the wait **without** calling it (AnimationComponentBase diff); a listener whose clip never
  started waits until the component is disabled/pooled. Ours: a trigger on the keeper's animator while mounted marks the
  scene as staged and the ride ends (`AnimationComponentBase_SetTrigger_Patch`, Patches.cs:200-213); the dismount's
  `RestorePose` (Mount.cs:1219-1234) sets Idle/Walk only when the shown state is Idle, Walk or the riding pose, and
  `UnfreezeRider` runs first. Whether that can cut a gesture clip before its end event (the script then never goes on) is
  not readable from code (the controller and which flows use the option are assets): **inferred risk**, check below.
- **`BuildController` / `BuildManager`** (18/24): `ByBuilding` control is now taken and given back by `BuildController`
  (moved from `BuildManager`). Our ride still ends on it (`WhyMustDismount` doesn't exempt `ByBuilding`); our
  `ZoneInventoriesHeld` reads `BuildController.Instance.IsBuildModeActive` and `UIBuildingWindow.IsShown` (CartChest.cs:
  383-389), both unchanged. No effect.
- **`FightingGameController`** (11): automatic turrets act only in an active fight. Mounted combat untouched. No effect.
- **`GameBalance`** (268): fishing defs added, alchemy mix sources; what we read (`GetData`, `GetDataOrNull`, `bodyDefs`,
  `itemDefs`, `wgoDefs`, `buildingDefs`, `questDefs`) unchanged. No effect.
- **Docs now stale** (by reading): docs/never-lost.md §"What the game does (nothing)" (line 9-) — the game has its own fall
  recovery now; docs/zombies-on-cart.md:315-321 — the station list ("all 21") lacks the fishing station; docs/flying.md
  (the ladder "unused") — ladders get climb hints in 1.013.

---

## New in the game (read from the new classes)

- **Pinned recipes**: pin a craft (`PinRecipe` key), a HUD list (`PinnedRecipesWidget`), "take pinned items" from a chest
  window (`TakePinnedItems`), a bubble over chests holding missing items (`PinnedChestWorldIconPresenter`). Overlap: none
  with the API (the stand-in chest on the cart is a temp WGO with its own empty inventory: no bubble; the riding chest is
  hidden). Near the QOL mods' Tech Tree Search / Owned Count / Global Storage (not studied here).
- **Fishing zombies**: `ZombieType.Fisher`, fishing station (`FishingStationInteractionHandler`), `ZombieFishingDef` (bait,
  weights), fisher cargo, `chest_fishing`, "no fishing rod" icon, `NpcFishingContainer` (rope, bob, splash). **Overlaps
  zombies on the cart**: the take-back gate (code change above).
- **Alchemy recipes window** (`UIAlchemyRecipesWindow`, keys `AlchemyRecipes`, `AlchemyRemove`), new alchemy formulas hidden
  for old saves.
- **Map milestones**: gamepad navigation between milestones (`MapMilestoneNavigation`, `UIMapMilestone`).
- **Hotbar of 8 slots** (keys `UseHotBarItem5-8`), placed differently in fights at 1280x720 and below.
- **Building details** key (`BuildingDetails`).
- **Keeper fall recovery** (25 under the last ground: put back). Overlaps never lost: complementary (above).
- **Drops placed on screen only** (queue, sunken drops relocated, saved drops kept where saved, drops falling out of the
  world returned, drops on removed objects falling). Overlaps cart cargo, lend to save, crossroads: §1.
- **Ladders**: climb up/down hints.
- **Home chimney smoke** on the upgraded home (`HomeChimneySmokeView`); fight ground puddles layered
  (`FightGroundLayerOffset`).
- **Sound muted when the game loses focus** (`ListenerVolume`).
- **FPS lock as a VSync divider** when VSync is on.
- **Bug reports with crash dumps** (`BugReportCrashDump`, server limits).
- **River dump closed for bodies** until the first grave sign; gardener zombies carry 8; the alchemy chest restored and
  protected.

---

## Ranked list

### (A) Must change in code

1. **`ZombieStations_TakeBack_Patch` (HeadReroute.cs:404-433): add `FishingStationInteractionHandler` `Interact`,
   `HasInteraction`, `FormInteractionInfo`.** Without it, riding the cart with `CargoZombies` off, a fisher taken off its
   station goes to the head and is laid on the ground.
2. **`CartChest.WhyNotPickUp` (CartChest.cs:429): refuse a chest whose custom tag the game won't move**
   (`BuildMoveHelper.IsCustomTagNotMovable(d.CustomTag)`, today only `alchemy_chest`, a plain `chest` the update restores
   and protects). Pre-existing gap, made pressing by the update.
3. **Corpse self-tests** (Dev/SelfTest.Corpses.cs:154-157 and 254-271): a body off screen is a queued drop without a view by
   design now; judge "queued or has a view", not "far from the keeper". Otherwise they fail near the crossroads.
4. **Corpses.cs:514 `StartPath`: pass `teleportIfUnreachable: true` explicitly** (keeps today's behaviour, which the
   rebuild already gives by default; the game's own node now passes false). A decision to write down, not a bug.
5. **Dev tool:** `tools/GK2ShowcaseDirector/Shots.cs:1449`, `:1498` look in `droppedItems` only: use `FindDrop` or add
   `queuedDrops`, or its cleanup leaves queued items behind.

### (B) Check in the game

1. **Fishing station from the saddle** (after A1): ride the cart, zombies off the cart (`CargoZombies` off), cart with room,
   stand at a fishing station with a fisher: no "[E] Take" hint, E does nothing, the fisher stays. Then zombies on:
   E takes the fisher onto the cart (log "picked up … straight onto the cart"), its fish lie at the station. Then put a
   zombie from the cart onto an empty fishing station: it starts fishing, the cart loses it.
2. **Lend to save with the cart off screen:** park a loaded cart (2+ items, one a corpse) so it is outside the camera, walk
   away in the same scene, save, look at the log: "Cargo: <cart>: N item(s) set down at the cart for the save" with no
   "left on the ground (dropped as copies)"; the cart still loaded after the save; load that save: "N cargo item(s) back on
   their carts", no "lies X from where its cart stood", no "not found on the ground", nothing left on the ground at the cart.
3. **First load of a 1.012.9 save with kept loaded carts** (do once, on a copy of a real save; the `< 1013` fixers run only
   then): Player.log lines `RequeueSavedDrops: queued …` and any `Sunken drop […]` for our cargo GUIDs; our line "Persistence:
   … N cargo item(s) back on their carts" equal to the count before the update; nothing of ours left lying at a cart.
4. **The crossroads:** with the delivery on, let a body be delivered while you are far from the crossroads: our notification
   shows, Player.log has no error; go to the crossroads: the body appears as it comes into view (not before), at the point,
   one per delivered body. With NeverRot off, a body left long enough off screen becomes a grave (the game's queued-corpse
   grave) and `cur_bodies_count` drops by one.
5. **The corpse donkey's walk** (UnloadAtCrossroads on): the donkey walks to the stand point and unloads; no "MC: … cannot
   reach destination" Error line in Player.log.
6. **Keys:** in the game's Controls settings, read the default keys of the new actions (Hotbar 5-8, Alchemy recipes, Pin
   recipe, Building details, Take pinned items, Pin count -/+, Alchemy remove) against ours (L, B, V, H, G, Space, Shift,
   F10, the ride/drive defaults). Any clash: press it while riding and see who answers. (Defaults are in assets: not read.)
7. **A script gesture while mounted (inferred risk, watch for it):** ride into a quest moment where the keeper gestures
   (an NPC scene that plays a keeper animation): the ride ends and the scene goes on to its end, control comes back. A
   scene that stalls with the keeper standing and no control right after our dismount is this case; note the quest and
   the last `Flow_SetTriggerToAnimator` / our "player trigger '…'" lines in the logs.
8. **Settings window:** open Settings with VSync on and off: our rows' strip still sits under the last row, no overlap with
   the FPS row, its labels readable.
9. **The whole API suite on the bench (F4)**, as after every update: the corpse scenarios (A3) and the jump/flight ones are
   the ones touched by this update.

### (C) Noted, no action

- `OnMovementStarted` signature: we don't subscribe.
- Flight/jumps vs the game's fall recovery: kinematic body = recovery reset; every placement resets it.
- Our `SetPosition` postfix now also sees the game's recovery teleports: correct (it is a placement).
- Door teleports make the body kinematic (ByTeleport): our watchdog and dismount rules already ignore that state.
- `PlayerDynamicType.ByTeleport` appended: `ByLadder` (borrowed by the flight) keeps its value; ladders still set it, but not
  from the saddle or the air.
- Every other `DropItem` call of ours: fire and forget, or found in either list.
- `DropView` placement/water/fall changes, `CheckCollectDistance`, `CrowNest`, `BigDropViewPools` tint reset: no effect.
- `WgoPart` tint only for child objects: we move no game `Object3D`. Capsule collider changes: we don't touch them.
- Cargo views now register with the cart's `WgoPart` for the selection tint: only build mode tints; `Deactivate`
  unregisters (read).
- The game's fall recovery against never lost, a real fall: our watchdog normally fires first (1.2 s "falling into
  nothing"), and the edge walls make a walk-off rare; when the game's fires, our postfix notes it as a placement. By
  reading; not practical to stage by hand (every placement resets the game's recovery).
- `BuildController` now owns `ByBuilding`; `FightingGameController` turret rule; `GameBalance` additions: no effect.
- Docs to bring up to date: never-lost.md (the game now has a fall recovery), zombies-on-cart.md (fishing station),
  flying.md (ladders).
- `AnimationComponentBase` clip-await, `AnimationEventReceiver` events: our patched members untouched.
- `ConstructorPartPool`, `PlayerSkinHelper`, `UISkinColorMaterialSync`, `SetWgoVariationAction`, lighting classes: unused.
- `ChunkManager`/`Chunk`: we don't rely on culling; the chest uses the game's own register/unregister.
- Save fixers: none touches kept donkeys or the riding chest; corpse count includes lent and crossroads corpses.
- `UINotificator` three-line spacing applies to our crossroads notification too (looks tighter when it wraps).
- `ListenerVolume`: the game mutes when unfocused; nothing of ours sets the listener volume.
- `CodeModLoader`/Mods window: no change in what the window says about us.
- `ZombieTargets` doesn't check fishers: they only use `chest_fishing`, never one of our three chests.
