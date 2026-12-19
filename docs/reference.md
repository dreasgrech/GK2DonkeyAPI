# GK2 Donkey API: settings and internals reference

The full reference behind [the GK2 Donkey API README](../src/GK2DonkeyAPI/README.md): the source layout, every cfg key, how
the mount works inside the game, the safety audit and the in-game test list. The README lists the features; this
file says how each one is set and built.

## Source layout

| Where | Lines (approx.) | What |
|---|---|---|
| `Api/` (+ `Tuned.cs`) | 760 | The public API other mods call ([`docs/api.md`](api.md)). |
| the files at the top | 6,400 | The mount itself: `Mount.cs` (spawning, following, the cart on slopes, dismount rules), `Cargo.cs`, `CargoLayout.cs` and `HeadReroute.cs` (the cart as the keeper's hands), `Lantern.cs` and `LampHang.cs`, `MountSounds.cs`, `RiderLeg.cs`, `Patches.cs`, `Plugin.cs` (settings, the game-update guard), `Defaults.cs` (the mod defaults). |
| `assets/` | (data) | The lantern's mesh (`lantern-*.bin`) and the self-tests' embedded pack `testmounts/donkey/skins/selftest.embedded-sound-test/` (embedded as `GK2DonkeyAPI.testmounts.`). The API ships no mounts or skins: Saddle Up's are in `src/SaddleUp/assets/mounts/<mount>/` (`mount.cfg`, `sounds/`, `skins/<skin>/`; docs/skins.md). |
| `Dev/` | 11,800 | The dev panel (`TuningWindow.cs`) and the investigation tools behind it: probes, dumps, the cargo photo sheet. They're in the same DLL, but only reachable with `Debug.TuningWindow = true`. |

A mod built on the API needs none of this code itself; Saddle Up is about 160 lines.

## Settings (`BepInEx\config\dreas.gk2.donkeyapi.cfg`, read at game start)

### `[General]`

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | true | Master switch. Off: no mod can mount. It's the kill switch if a mod built on this misbehaves. |
| `MountWgoId` | `npc_donkey` | Which world object's looks to use. Only the donkey is tested. |
| `StayMountedThroughDoors` | false | Keep riding through a door that loads another scene and the map's travel to another scene (the mount made again there, its babies and cargo with it; a cart not allowed indoors stays at the door). Off: the ride ends at every such door, at the arrival, the mount parked at the door where it stood (`"scene changed"`). A house door isn't one. See [scene-doors.md](scene-doors.md). |
| `DismountIndoors` | true | Dismount on entering a building, church or dungeon (the game's indoor lighting presets), and refuse to mount indoors. The cart is a 3D object that would cut through furniture and door frames. |
| `ShowMessages` | true | The keeper's thought bubble when he can't mount ("I'm busy.", "Not in a co-op game.", a mod's own reason). |
| `CargoZombies` | true | Zombies ride on the cart like any other load, as many as it holds, and go to their work straight from it ([`docs/zombies-on-cart.md`](zombies-on-cart.md)). Off: the cart refuses zombies, and they can't be taken while riding. |
| `CargoChest` | true | A plain storage chest (rough, normal or good) rides on the cart, alone ([`docs/portable-chest.md`](portable-chest.md)): the action key on it while driving lifts it, contents and all; the interact key with nothing in front sets it down where cargo would go; on foot at the standing cart the chest on it offers the game's "[E] Open" and "[F] Set down". Off: chests stay where they are. |
| `CorpseIntoMorgue` | true | Driving the cart through the morgue door with a corpse aboard: the ride ends at the door as always and the cart stays outside with its load, but the corpse goes into the keeper's hands, so he walks in carrying it (one; more with the game's extra hand slots). Zombies and the rest stay on the cart; a body the hands refuse goes back onto it. Off: it stays on the cart. (0.27.0, [`docs/api.md`](api.md) "A corpse into the morgue") |
| `CorpseIntoMorguePlaces` | `morgue, tp_RT_morgue_exit, tp_morgue_to_graveyard` | Where `CorpseIntoMorgue` applies, comma-separated: building area ids (the keeper's area after the door, as the game tracks it) and door destinations (the teleport point ids the game's door expressions pass). Either one matching is enough. Empty: nowhere. |
| `CartSlots` | 6 | How many items the cart carries, 1 to 6 (6 by default since 2026-10-13, 2 before); three and more ride in layers of up to two (the packer's own rules; a tuned pair applies to exactly two items). Applied to every cart at once, standing ones too, and never below what a cart holds: lowering it drops nothing, the cart stays full until unloaded. A chest aboard still takes the whole cart (0 slots while it rides). (0.28.0, [`docs/cart-capacity.md`](cart-capacity.md)) |
| `CargoSeatOnShapes` | true | Upper layers of cargo rest on the items' measured shapes (`cargo-shapes.cfg`, embedded) instead of their boxes: a layer on a round log or a zombie sits on it, not on its box. Tuned contacts keep their values. Off: the boxes only. (In `[Debug]` until 2026-10-13.) |
| `InstanceControls` | true | Donkeys and carts standing in the world ([`docs/instances.md`](instances.md)). The interact key rides a standing donkey you walk up to with empty hands. While riding a donkey without its cart, it takes a free cart you ride up to. On foot at a standing cart ([`docs/load-on-foot.md`](load-on-foot.md)): holding something, it puts the top item onto the cart ("Load on cart", one per press; "Cart is full" when it is); with empty hands, at the donkey it drives, at the cart it takes the top item into your hands ("Take from cart"). A label over it says so. Off: only mods can. |
| `CartZoneSide` / `CartZoneRear` / `CartZoneFrontShift` / `DonkeyZoneAhead` | 0.6 / 0.8 / 0 / 1.2 | On foot at a standing cart: the two areas that decide what the interact key does. The cart's area runs from the cart body's front edge (shifted by `CartZoneFrontShift`) to `CartZoneRear` behind its back end; the donkey's from `DonkeyZoneAhead` ahead of the donkey's body to the cart's area. Both are as wide as the cart body plus `CartZoneSide` on each side. The Instances tab draws them on the ground while the panel is open. |
| `HitchKey` | J | While riding: leave the cart standing where it is (a free cart with its cargo and settings), or take the free cart in reach. None: the key is off. |
| `JumpKey` | Space | Riding plain: the mount jumps (hold for a higher jump; over what is lower than the jump). The same key as `FlyKey`: a second press in the air takes off a mount that flies. Not in a fight, where Space is the game's attack. None: no jumping ([`docs/flying.md`](flying.md); on for everyone since 0.38.0). |
| `FlyKey` | Space | Riding plain a mount that flies (`[Mount] flies = true`, the dragon), outdoors: take off, and land again; the same key as `JumpKey`: jump, then press again in the air to take off. None: no flying by key. |
| `ClimbKey` | LeftShift | Flying: held, the mount climbs, up to the flight's highest. The main key alone counts (a modifier can be the key; the game's Settings window can't set a lone modifier, the Mods menu and the cfg can). None: no climbing by key. |
| `DescendKey` | LeftControl | Flying: held, the mount descends; at the ground it has landed. The main key alone counts. None: the fly key lands. |
| `IdleShuffle` | false | Donkeys standing in the world without a cart take a few slow steps now and then, inside a small area around where they were left ([`docs/roaming.md`](roaming.md)). Never with a cart, while ridden, or with the keeper close. Saddle Up switches it on. |

`[Shuffle]` says how: `ShuffleAreaWidth` (1) and `ShuffleAreaDepth` (0.5), the area either way; `ShuffleStepMin` /
`ShuffleStepMax` (0.3 / 0.9); `ShuffleSpeed` (0.5 units/s); `ShuffleAnimSpeed` (1); `ShufflePauseMin` /
`ShufflePauseMax` (5 / 15 s); `ShuffleMaxAngle` (35°, from the screen's horizontal); `ShuffleTurnChance` (0.25);
`ShuffleKeeperDistance` (2); for foals, `ShuffleFollowSpeed` (4), `ShuffleFollowMaxDistance` (10) `ShuffleFollowGap` (0.9) and `ShuffleFollowKeeperIndoors` (off: come through doors with the keeper, [`docs/foals-indoors.md`](foals-indoors.md)), `ShuffleFollowKeeperOnFoot` (off: follow the keeper while he walks outdoors on foot, [`docs/foals.md`](foals.md) "Following the keeper on foot"), `ShuffleFollowAlways` (off: follow however far, stopping only when blocked), `ShuffleFollowRoutes` (on: find a way round obstacles, [`docs/foals-pathing.md`](foals-pathing.md)) and `ShuffleRouteRange` (8); lively foals (0.20.0, [`docs/foals.md`](foals.md)), `ShuffleFoalLively` (on) with `ShuffleFoalAreaWidth` / `ShuffleFoalAreaDepth` (2 / 1), `ShuffleFoalStepMin` / `ShuffleFoalStepMax` (0.4 / 1.5), `ShuffleFoalSpeedMin` / `ShuffleFoalSpeedMax` (0.5 / 1.2 units/s, picked per step), `ShuffleFoalPauseMin` / `ShuffleFoalPauseMax` (1 / 4 s), `ShuffleFoalChainChance` (0.5), `ShuffleFoalBurstChance` (0.12), `ShuffleFoalBurstSpeed` (2.5) and `ShuffleFoalHopChance` (0.2: a hop in a step, and now and then while trotting or standing), `ShuffleFoalJumpAlongChance` (0.75: jumps when the keeper jumps on its parent) and `ShuffleFoalVariety` (1: a companion's babies each their own size, shade and temperament; all 0.40.0, [`docs/foals.md`](foals.md) "Hops"). They're on
the dev panel's Instances tab. Foals (small donkeys that stay with a parent, `Mounts.SpawnFoal`):
[`docs/foals.md`](foals.md).

**Standing sounds** (`StandingSounds`, on): standing mounts and babies near the keeper make their sounds (steps,
grazing, the lip smack, at the mount sounds' volume; a grown one calls now and then, one voice at a time in the
scene, and the babies answer it; a baby higher and softer). Off: only the ridden mount sounds,
and a standing one's lip smack is the game's own ([`docs/mount-sounds-design.md`](mount-sounds-design.md)).

**Freeplay** (`FreeplayMaxCargo`, off; `FreeplaySameSpeed`, off; `FreeplaySpeed`, Normal): every cart holds the most
(6) whatever its mount's cargo; every mount, the donkey too, goes at one speed, named as the Mounts panel names speeds
(Very slow to Very fast against the donkey's; with the cart times its ratio) ([`docs/api.md`](api.md), Behaviour).

**Never lost** (`FallGuard`, on; `ReturnKey`, None): the keeper fallen out of the world is put back on the last ground
he stood on; the key does it by hand ([`docs/never-lost.md`](never-lost.md)).

**Behaviour switches with Saddle Up:** `StayMountedThroughDoors`, `DismountIndoors`, `ShowMessages`,
`CargoZombies` and `IdleShuffle` are the core's defaults. Saddle Up sets them from its
own settings (its cfg or the Mods menu) as session overrides, so the dev panel shows them locked.

**Cargo (Cart style), no key of its own:**
- **Loading:** anything the keeper picks up goes straight onto the cart, which holds two items like the game's own
  delivery cart (`CartSlots`: four or six, in layers). That covers logs, stone, ore, crates and corpses from the ground, piles, pallets and tables. Piles,
  pallets, tables, graves and quest hand-ins take their items from the cart as if he held them.
- **Setting down:** press the game's interact key with nothing in front to set the top item down.
- **A chest on the cart:** the action key on a plain storage chest while driving lifts it (nothing else rides with
  it); the interact key with nothing in front sets it down; on foot at the standing cart, "[E] Open" and "[F] Set
  down" on the chest ([`docs/portable-chest.md`](portable-chest.md)).
- **A full cart** puts a ground pickup back down ("The cart is full.").
- **Zombies** ride on the cart like any other load (`CargoZombies`), as many as it holds; a working zombie offers no "Take"
  while the cart can't take it. In Ride style they're refused like everything else.
- **Handing back:** cargo goes back to the keeper at every dismount, and before every save, because it lives in a
  temporary inventory that no save contains. Through doors, it stays on the cart.

### `[Ride]` and `[Cart]`: position, pose, animation, legs, speed

Both sections hold the same keys; the values differ because the two looks differ. The tuning panel edits the
section of the style you are currently mounted on. The table shows the values shipped at the time of writing,
Ride / Cart.

**Where a value comes from**, the first that has one wins (the panel's Sources tab shows each, live). Since 0.35.0 a
value belongs to the owner that set it: another mod's `Set` or `Clear` on it is refused and said once in the log;
the mount's own values (the skin system's) are the one layer any mod may replace (docs/mounts-foundation-2.md 2.1):

1. **The donkey's own values:** set on one donkey by a mod (Saddle Up's looks and name) or on the Instances tab;
   kept with the save when the donkey is. A donkey with its **own look** (`Instance.OwnLook`, set by the companion)
   reads no colour from 2 to 4: its colours are its owner's presets on top of the game's art.
2. **Another mod, this session only:** `Mounts.Tuning(...).Set` and `Mounts.Behaviour.Set`. Cyan, locked rows; never
   saved. The worn skin's geometry (`seat`, `[Tuning]`, `[Tuning.Ride]`, `[Tuning.Cart]`) and its mount's creature
   values sit here too, owned by the skin system (docs/mounts-design.md §2), orange and locked; never saved.
3. **Your settings:** `BepInEx\config\dreas.gk2.donkeyapi.cfg`, written the moment a row changes.
4. **Mod defaults:** `defaults.cfg`, built into the DLL. **No colours**: the button leaves them out and
   `tests/DefaultsScan` fails if one gets in, so every player starts with the game's own art. (Found 2026-10-02: a
   colour test still set when the button was pressed had shipped a green donkey and a pink lamp.)
5. **The code's own values:** for anything the mod defaults leave out (all colours).

Other mods' own settings (e.g. `dreas.gk2.saddleup.cfg`) reach this mod only as 1 or 2.

**Your settings and the mod defaults** (3 and 4 above) are the two you edit on the panel:

- *Your settings* are in `dreas.gk2.donkeyapi.cfg`. BepInEx writes that file the moment a value changes, so there is
  no save button: what you set on the panel is kept.
- *Mod defaults* are what a fresh install starts with, and what right-click and the reset buttons go back to. They
  come from `defaults.cfg` next to the sources, embedded into the DLL at build time.

A panel row shown in yellow differs from its mod default; the footer counts them and the Sources tab lists them
(yours and the default). On the machine with the sources (the build records the source folder), the mod reads
`defaults.cfg` from the repo itself, and **Make these the mod defaults** (click twice to confirm) writes every
current value of both styles into it. The yellow marks clear at once, and a rebuild ships the new defaults in the
DLL. On any other machine the built-in copy is used and that button is not shown. A new default never overwrites
a value already in someone's `dreas.gk2.donkeyapi.cfg`: that row then shows yellow until it is reset.

| Key | Ride | Cart | Meaning |
|---|---|---|---|
| `SpeedMultiplier` | 2 | 1.5 | Walking speed while mounted, times normal (measured to scale exactly linearly). The donkey's: a mount names one of the API's speeds (`[Mount] speed = Fast`, `MountDef.Speed`: Very slow 1.25 to Very fast 2.75; with the cart times this column's ratio, Cart over Ride), which wins over this; a mount may not pin this key. |
| `WalkCycleSpeed` | 1.5 | 1.5 | How fast the walk animation plays for each unit of walking speed: the stride. 1.5 is the donkey's (the game's own rate; a constant until 0.35.0). A mount with a longer stride sets less in its `mount.cfg`'s `[Tuning]`, a scurrying one more, so its legs match its speed. |
| `FocusSpeed` | 0.5 | 0.5 | In armour, while aiming (right click held): the mount's speed times this (the game halves the keeper's own). |
| `Depth` | 0.32 | 0 | Donkey towards the camera (negative, drawn in front of the keeper) or away from it (positive, behind). |
| `CenterOffset` | 0.48 | 0 | Above 0: keep the donkey centred under the rider (its sprite's sideways offset is measured and cancelled every frame). 0: leave it where the game draws it, half a body to the side. A toggle in the panel. |
| `RiderOffsetPx` | -6 | -8 | Whole rider along the donkey, in art pixels: positive towards the head, negative towards the rear. |
| `TorsoOffsetPx` | -3 | 0 | Upper body only along the donkey; the legs stay put. |
| `AutoSeat` | false | false | Torso height computed from the sprites (hip on the donkey's back line). Off: `SeatOffset`. |
| `SeatAdjustPx` | -6 | 0 | Fine adjustment in art pixels (positive = higher) on top of the automatic seat (`AutoSeat`). On a skin that declares its seat (`seat = <row>` or `seat = picture`, every built-in creature does) the player's own value does not count (its defaults differ by style, and the row is for every player): only a skin's own `SeatAdjustPx` (its `[Tuning]`, Larry's -16) or a mod's override nudges from the row. Without AutoSeat on the plain donkey the seat is `SeatOffset` alone (docs/seat-investigation.md). |
| `SeatOffset` | 0.22 | 0.22 | Without `AutoSeat`, on a skin without a seat row: torso height in world units (0 = standing on the ground; 0.0333 per art pixel). A player's key; a mount declares its seat as its skin's row instead. |
| `Bob` | true | false | Rider moves up and down with the donkey's back through its walk cycle (the back moves 1 px either way). |
| `BobScale` / `BobLagFrames` | 1.5 / 1 | 1 / 0 | With `Bob`: the rider bobs this many times the back's movement, this many walk frames behind it (his weight follows the step). 1 / 0 = exactly with the back, as before 0.21.0 ([rider-motion.md](rider-motion.md)). |
| `HandsSteady` / `HandsSwayPx` | 0.5 / 0.5 | 0 / 0 | While walking: the share of the body's bob the hands (the arm layer) don't follow, and how far (art px) they move forward and back with each stride. |
| `HeadLagFrames` / `HeadSettle` | 1 / 0.3 | 0 / 0 | With `Bob`: head, hair, beard and eyes settle this many walk frames after the body (0 = with it), showing this share of that late movement. All of it (1) is a bobble head: the back's cycle is 4 frames, so the late head steps against the body. |
| `BobInFlight` | false | false | While the mount shows its skin's own flying pictures (take-off, beat, glide, landing, a jump on its wings): the rider keeps the walk's motion (bob, hands, head). Off: he sits still on it and rises and sinks with it. The game's walk goes on under those pictures whenever a direction is held, so on, he moves as when walking. A mount without flying pictures walks in the air, and its rider with it. A mount sets its own in `mount.cfg` `[Tuning.Ride]` (docs/rider-motion.md "In flight"). |
| `Pose` | `FishingIdle` | `Walk` | Keeper's body pose: `FishingIdle` (hands forward as if holding reins, legs still), `Idle`, `FocusedWalk`, `Walk` (unchanged). Tool, work and planting states are not offered: they take player control and force Idle on exit, which would loop. |
| `FreezePoseWhenIdle` | true | false | Pause the keeper's animation while standing still so the arms stop moving; resumes when moving. |
| `IdleFidgetEverySeconds` / `IdleFidgetSpeed` / `IdleCrawlSpeed` | 7 / 0.45 / 0.05 | 7 / 0.45 / 0.05 | With the freeze on: instead of a dead stop, the pose plays for about a second every 7 s (randomised by half either way) at 0.45× speed, so the rider shifts now and then, and runs at a 0.05× crawl in between so the keeper's own breathing layer keeps a barely visible life. Interval 0 = the hard freeze; crawl 0 = fully still between fidgets. The freeze stops the whole animator, breathing included, which is why a frozen rider looked like a still image. |
| `PoseSpeed` | 1 | 1 | Playback speed of the pose animation while the donkey moves (1 = the clip's own speed). |
| `PoseSpeedFollowsDonkey` | true | true | Also multiply the pose speed by the riding speed multiplier, so it keeps pace with the donkey's walk animation. |
| `NearLeg` | false | false | Draw the rider's legs in front of the donkey while his own (baked-in) legs are hidden inside it. |
| `LegSource` | `Body` | `Body` | `Body`: his own trousers and boots re-sliced from the current body frame (outfit-exact, follows the pose). `Drawn`: a hand-drawn bent leg in outfit colours. |
| `LegHeightPx` | 15 | 10 | With `Body`: how many bottom rows of the body frame are legs (feet to belt). |
| `LegAdjustXPx` / `LegAdjustYPx` | 3 / 1 | 0 / 0 | Legs along the donkey relative to the torso (positive = towards the rear) and up/down relative to the back line (positive = higher). |
| `BackSeatExtraPx` | 0 | 5 | In armour, facing up (seen from behind): the leg renderer is hidden (he sits side-saddle, legs on the far flank) and the seat is lifted by this many art pixels on top of `SeatOffset`. |
| `SnapToGround` | true | false | Place the donkey at the ground height under its own position, as the game does for walking objects. Off: it takes the keeper's height and digs into slopes when beside or behind him. The ground under the donkey and under the keeper always come from one source (the navmesh for both, else the raycast for both), so stacked levels such as a bridge deck over the navmesh can't be mixed; a difference over 0.5 is ignored and logged as `[ground]`. Cart style keeps it off: the cart follows the ground itself (`CartFollowsGround`). |
| `CartFollowsGround` | true | true | Cart style only: the whole cart (wheels, cart body, lantern) is raised or lowered every frame, as one, by the difference between the ground under the cart body and the ground under the donkey, so the rigid 3D cart no longer sinks into a slope behind the donkey. The bars between donkey and cart take half of that shift. Sprites stay upright; nothing rotates. A sample that would move the cart by more than 0.15 from one frame to the next (without the cart having swapped sides on a turn) is a ledge under the cart, not a slope: it is held off, logged as `[cart]`, and the cart keeps the mount's level until the sample agrees again (the mount walks the step itself). |
| `CartSlope` | WholeCartPitch | WholeCartPitch | Cart style, with `CartFollowsGround`: how the cart meets a slope. `WholeCartPitch`: the wheels follow the ground and the cart body, shafts, pole and cargo pitch about the axle (the point the walk animation rocks the cart about), so the shafts stay at the donkey; the lamp keeps hanging upright at the pole head. `ShaftsTilt`: the cart is lifted level and only the shafts turn about their harness end. `HalfLift`: the cart is lifted level and the shafts by half (a gap at both ends). The Riding tab has a button that switches between them live, to compare. |
| `CartPitchMaxDegrees` | 20 | 20 | `WholeCartPitch`: the steepest pitch; steeper ground leaves the shafts short of the donkey instead of tipping the pole and cargo further. |
| `CartGroundMaxShift` | 0.8 | 0.8 | Largest shift the cart may get, in world units, either way. |
| `HitchGapPx` | 0 | 0 | Cart style only: the whole cart (shafts, wheels, body, lantern, load) sits this much further behind the mount than the prefab puts it, in art pixels (negative: closer). 0 for the donkey; a longer body sets its own in its skin's `skin.cfg` (`[Tuning.Cart]`, the red dragon: 24; the skin owns its drawing's geometry), so its body isn't drawn inside the cart. A cart left standing stays where it was drawn, and a mount taking a cart stands its gap ahead of it. |
| `CargoDrawCorpse` | true | true | Cart style only: the mod draws every corpse itself with the game's corpse mesh, so corpses go through the same packer as any item, and the game's loaded-cart body stays off. Off: the first corpse is the game's own loaded cart body with the shroud (not movable); further items ride on top of it. |
| `CargoSwaysWithCart` | true | true | Cart style only: the cargo rocks with the cart while it rolls, as the game's own loaded corpse does. The game's corpse hangs under a cart node that the walk animation rotates about the axle by up to 3°; the mod's cargo holder copies that rotation about the same pivot every frame instead of being reparented, because the game's drawer switches those nodes on and off. Off: the cargo stays level. |
| `CargoSetDownBehindCart` | true | true | Cart style only: the interact key sets the top cart item down behind the cart, with the game's own drop-spot search run from the cart's back end outwards (rings 0.75 to 1.95 out, fanning out 15° at a time; walls, water and other drops are avoided). The keeper's interaction box is in front of him, so the item is out of reach and a second press sets the next item down. Off: in front of the keeper, as the game drops a held item, where the next press picks it up again. No free spot behind the cart: in front. |
| `CargoSetDownGap` | 0.1 | 0.1 | Cart style, with `CargoSetDownBehindCart`: the gap between the back end of the cart body and the near end of the item set down behind it. The item's own measured length (the same box the cargo packer uses) decides where its centre goes, so a log and a sack both keep this gap. Measured from the cart body, not the lantern, which hangs out past it. A taken spot moves the next item 0.1 further out. |
| `CargoBedDepth` | -0.26 | -0.26 | Cart style only: the cargo floor relative to the measured top of the empty cart body (negative = below the rails, on the bed floor). Every item's measured bottom is put on this floor. |
| `CargoSideGap` | 0.02 | 0.02 | Cart style only: gap between two items lying side by side across the bed. |
| `CargoOverhang` | 0.12 | 0.12 | Cart style only: how far two side-by-side items may together exceed the bed's measured width (0.75) before the second stacks on the first instead. |
| `CargoNestle` | 0.03 | 0.03 | Cart style only: how far a stacked item sinks into the one below. |
| `CargoLayerShift` | -0.03 | -0.03 | Cart style only, with more than two items (`CartSlots`): how far each layer above the bed is moved along the cart, per layer, world units; positive = towards the back, negative = towards the donkey. The default leans the load a little away from the lantern pole, which the Cart defaults put at the back (`LanternAlong` 0.47). (0.28.0) |
| `LanternAlong` / `LanternUp` / `LanternAcross` | 0 / 0 / 0 | 0 / 0 / 0 | Cart style only: move the lantern pole with its lamp and light, in world units: along the cart (positive = towards the back, away from the donkey), up, and across (positive = towards the camera). The prefab has the pole at the front rail, where the rider's head hides it. |
| `LanternTilt` / `LanternLean` | 0 / 0 | 0 / 0 | Cart style only: turn the pole about its own foot, in degrees: tilt in the screen plane (positive = top towards the back of the cart) and lean towards the camera (positive) or away. The lamp and its light follow the top; the lamp's sprites stay upright; the cart's walking sway (the game rocks the whole cart by up to 3° while it rolls) is kept. |
| `LanternSwayDegrees` / `LanternSwaySeconds` | 1.5 / 2.6 | 1.5 / 2.6 | Cart style only: a slow pendulum sway of the pole about its foot (degrees either way, 0 = off; period in seconds), with a slowly drifting amplitude, scaled by the game's wind value (about half in still air, up to one and a half times in a gale). The lamp and its lights follow, so the light pool shifts. The game itself never sways the pole except by rocking the whole cart while it rolls; this adds to that. |
| `LanternShow` / `LanternScale` | true / 1 | true / 1 | Cart style only: show the pole and lamp at all; size of the pole, scaled about its foot (the lamp moves to the scaled top, its pixel art is not scaled). |
| `LanternLightOn` / `LanternLightIntensity` / `LanternLightRange` / `LanternLightShadows` | true / 1 / 1 / true | same | Cart style only: the lamp's main point light. The game's values (range 4.5, intensity 3, soft shadows) are kept and the numbers multiply them, so a prefab change in a game update still shows through. |
| `LanternLightColor` | `FF9600` | `FF9600` | Cart style only: colour of both lights as hex RRGGBB (the game's orange). Three sliders on the Lantern tab edit it. Empty = the game's colour. |
| `LanternLightDayDim` | 1 | 1 | Cart style only: brightness of the lights and glow in full daylight, as a fraction of the night value. The game lights the cart lantern around the clock (1); its own hand lantern goes out by day (0). Follows the game's sun value through dusk and dawn. |
| `LanternSelfLightOn` / `LanternSelfLightIntensity` / `LanternSelfLightRange` | true / 1 / 1 | same | Cart style only: the lamp's second light, which lights only characters and sprites nearby (the game's: range 2, intensity 10). |
| `LanternGlowOn` / `LanternGlowAlpha` / `LanternGlowScale` / `LanternGlassOn` | true / 1 / 1 / true | same | Cart style only: the additive glow sprite around the lamp (switch, opacity and size multipliers) and the lit lantern-glass sprite. |
| `LanternFlip` | false | false | Cart style only: mirror the pole in the plane through its foot, so the slanted pole leans out over the back of the cart instead of forward over the donkey; the foot stays put. The lamp, glow and lights are mirrored with it (a mirrored sprite is how the game itself draws the donkey facing the other way). |
| `LanternHangs` | true | true | Cart style only: the iron lamp hangs straight down from the pole's hook, with its lit glass, glow and lights, while the pole tips on a slope, rocks while walking, or is tilted or leaned. The pole model is one baked mesh, so the mod carries a copy of its geometry (`assets/`, from the game's bundle), checks it against the live model and splits it into pole and lamp; any mismatch (a game update) turns this off and the lamp turns with the pole as in the game. |

**How cargo is placed.** The game never arranges items on a pile (every pile in it is hand-made art switched by item count), so the mod packs the cargo itself. Every item's mesh box is measured at runtime; the larger footprint goes to the bottom or the far side, so the picture does not depend on load order; two items lie side by side across the bed, touching within the gap and centred as a pair, when their widths fit within the bed (0.75) plus the overhang, the density of the game's own timber stockpile; when the widths do not fit but the lengths do (two crates, 0.52 each on the 0.90-long bed), they lie end to end along the cart instead; and they stack otherwise. A load is composed of two relations between two items ([`docs/cargo-layout-layers.md`](cargo-layout-layers.md)): *beside* (the two in one layer, across when the size classes' widths plus the gap are under the bed plus the overhang, in whole centimetres, else end to end by the same test) and *on top* (an item over its support, the layer below's first item, placed over it, or over the middle of a same-class pair, at the highest point of the layer below less the nestle, moved by `CargoLayerShift` when the layer below is a pair). A layer holds up to two items. Each relation of a pair is tunable on its own in the two-item view (the arrangement buttons pick which the two-item cart shows; a tuned beside relation is both places in the layer's frame, a tuned on-top relation is the upper item relative to the lower) and applies in every load where the two meet that way. One and two items are laid out exactly as before layers existed. The 27 carryable items fall into seven size classes (log; flour sack; tall crates; bodies; 15 low crates; slabs = stone and ore; the two without a mesh, marble shown as a slab and the engineering crate as a generic crate). Corrections on top of the packer live in `cargo-layout.cfg` (embedded in the DLL; on the machine with the sources the repo file is read and written instead): `[item <id>]` entries apply to the whole size class of that item, with offsets for the base role (bottom of a stack or beside another item), for the on-top role, and optionally for the alone role (the only item on the cart; `alone_along`/`alone_up`/`alone_across`, else the base offsets apply); `[pair <a>+<b>]` entries hold the arrangement a two-item cart shows (`mode`: `side` = across, `along` = end to end, `stack`) and, once either item is moved on the panel, the exact layout of that relation (`beside_a_*`/`beside_b_*` for the two beside each other, `top_a_*`/`top_b_*` for one on the other; file version 2). A tuned relation is frozen: class entries, alone places, gap, overhang, nestle, layer shift and pickup order no longer change it; only the cargo floor (`CargoBedDepth`) moves it. On the panel, one item shows its alone place, two items the sliders of the relation on screen, and more items list the relations the load is made of, each with an Isolate button that shows just those two in that relation for tuning (the real load stays on the cart). Lookups are deterministic: exact ids win over size-class matches, the first class match in the file wins, and a shadowed entry is reported once in the log. Equal footprints are ordered by item id, not by pickup order. The panel edits the entries for what is on the cart. On the machine with the sources they are saved to the repo's `cargo-layout.cfg` as you edit (the layout has no separate "yours"; the file is the default and a rebuild ships it); elsewhere they last for the session. The Debug tab's cargo sheet (`GK2-cargo-sheet\index.html`, every pair) and shapes page (`shapes.html`, every item by size class) are the visual checks; its coverage tools ([`docs/cargo-coverage.md`](cargo-coverage.md)) count every contact of every load of up to six items, tuned or not, list what to tune next and photograph the fewest loads that show them all (or every load).

### Sounds (`[Ride]` and `[Cart]`, the Sounds tab)

The game's donkey walks silently (its walk animation has no step events) and the game has no cart sound, so the mod
plays these itself through the game's own sound player: game sound ids, 3D at the donkey, in the game's mixer
groups, so the in-game volume sliders apply. No audio files ship with the mod. Volumes and pitches multiply the
game's own values for that sound. Every sound id is editable (any id from the game's list; an unknown id plays
nothing, is flagged on the tab and logged once), and each has a play button on the tab. Defaults below are Ride / Cart.

Since 2026-10-24 these keys are the **base layer** of a sound system per mount instance
([`docs/mount-sounds-design.md`](mount-sounds-design.md)): every mount sound is an event of a catalogue (`step`,
`wheel`, `graze`, `lips`, `voice`, `mount`, `dismount`, `hitch`, `unhitch`, `cargo`, `bell`, ...), each instance has
its own rig (its timers, its animator), and the keys below say what the donkey plays for each event and scale what a
mount or a skin gives instead. The table's old names stand: `Hoof*` are the `step` event's keys, `Bray*` the `voice`
event's, `CargoThump*` the `cargo` event's. Standing instances and babies sound too (`StandingSounds` above). How a
pack or a mod gives a mount its own sounds: [`docs/mount-sounds.md`](mount-sounds.md).

| Key | Default | Meaning |
|---|---|---|
| `SoundsOn` / `SoundVolume` | true / 1 | Master switch and volume for everything below. Off: the game's own behaviour. |
| `HoofOn` / `HoofSoundId` / `HoofSurfaceAware` | true / empty / true | Hoofsteps on each footfall of the donkey's walk cycle. Empty id: the game's footstep for the ground under the donkey (grass, dirt, wood, stone; dirt where the ground is untagged). |
| `HoofVolume` / `HoofPitch` / `HoofPitchVariation` | 1.3 / 0.8 / 0.06 | Louder and lower than the keeper's steps; a small random pitch change per step. |
| `HoofStepsPerCycle` / `HoofPhase` | 4 / 0 | Footfalls per walk cycle and their timing within it (fraction of a step). |
| `GrazeOn` / `GrazeSoundId` / `GrazeVolume` | true / `donkey_eating_grass` / 1 | Chewing when the donkey grazes. The game has this sound, exactly as long as the graze animation, and never plays it. Stops if the donkey sets off mid-graze. |
| `LipsVolume` | 1 | The game's own lip-smacking on the lips animation (0 = silent). |
| `BraySoundId` / `BrayOnMountChance` / `BrayIdleEverySeconds` / `BrayWhileWalking` | `voice_donkey` / 0.5 / 40 / false | Brays (the donkey's dialogue voice): a chance at mounting, and on average one per interval while standing (randomised by half either way; 0 = never). |
| `BrayVolume` / `BrayPitch` / `BrayInSfxChannel` | 1 / 1 / true | The game plays this sound in the dialogue-voice channel (speech volume); on routes it through the SFX volume. |
| `WheelOn` | false / true | Cart: a wooden wheel rumble once per walk cycle while the cart moves (a borrowed machine wheel; its samples last one walk cycle). `conveyor_assembly_wheel` is a chain-and-rev alternative. |
| `WheelSoundId` | `conveyor_furnace_wheel` | The wheel sound. |
| `WheelVolume` / `WheelPitch` / `WheelPitchFollowsSpeed` / `WheelEveryCycles` / `WheelPhase` | 0.6 / 1 / false / 1 / 0 | Wheel tuning. |
| `CargoThumpOn` / `CargoThumpSoundId` / `CargoThumpVolume` / `CargoThumpPitch` | true / `oh_wood_container_drop` / 1 / 1 | Cart: a thump when an item lands in the cart, on top of the game's own pickup sound. |
| `MountOn` / `MountSoundId` / `MountVolume` / `MountPitch` / `MountSoundStart` | true / Ride `donkey_lips#1`, Cart `ladder_climb_start` / 1 / 1 / Ride 0.42 s, Cart 0 | A sound when the keeper gets on, each style its own: the donkey alone a lip snort, with its cart the ladder's climb start. `id#n` plays only clip n of a sound (the game otherwise picks one at random). |
| `DismountOn` / `DismountSoundId` / `DismountVolume` / `DismountPitch` / `DismountSoundStart` | true / Ride `donkey_lips#2`, Cart `ladder_climb_finish` / 1 / 1 / Ride 0.42 s, Cart 0 | A sound when he gets off, each style its own. `…SoundStart` starts the donkey's clip that far in (a pack's own clip for the event starts at 0 unless its line says `start`): the lip snorts open with 0.44 s of silence (made for the donkey's animation). Not at doors, a scene change, a failed re-summon or a style change. |
| `HitchOn` / `HitchSoundId` / `HitchVolume` / `HitchPitch` | true / `equip_tool` / 1 / 1 | Cart: a sound when a donkey is hitched to a cart (the tool equip), riding or standing. |
| `UnhitchOn` / `UnhitchSoundId` / `UnhitchVolume` / `UnhitchPitch` | true / `unequip_tool` / 1 / 1 | Cart: a sound when a donkey leaves its cart standing (H while driving, J, a mod), the counterpart of the hitching sound. |
| `BellSoundId` / `BellVolume` / `BellPitch` | `donkey_bell` / 0.7 / 1 | The donkey delivery's bell. |
| `BellOnSetOff` | false / true | Ring the bell when setting off; see the next row. |
| `BellOnlyWithCargo` / `BellSetOffIdleSeconds` | true / 4 | Ring when the donkey sets off after standing at least that long (optionally only with cargo). |

### Colours (`[Colors]` and `[Colors.<Region>]`, the Colors tab)

One set for both styles, since it's the same donkey. The investigation and how it works are in
[`docs/colors.md`](colors.md). Nothing is touched while a region is at its defaults.

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | true | Master switch for everything below. |
| `SpriteMethod` | Palette | The mount's sprites: `Palette`, the game's exact colour swap (every region alone), or `Lut`, the game's 32-step colour cube (a fallback). A skin with more than 48 colours of its own (the snail, the worm), or one worn over the donkey with more than 64 counting the donkey's, always uses the cube, whatever this says. The cart is always done with the cube. |
| `GlowColor` | empty | Colour of the lamp's glow, hex `RRGGBB`. Empty = the game's. |
| `LitGlassTint` | empty | Tint of the lit lantern glass, hex. Empty = the game's. |
| `CharacterLightColor` | empty | The character light's colour, hex. Empty = the same as `Cart.LanternLightColor`. |

**Regions:**
- **Donkey:** `Coat`, `Dark` (mane, ears, legs, hooves; the outline is in no region), `Muzzle` (the muzzle, its nose), `Eye`, `Harness`.
- **Cart:** `CartBody`, `Shafts`, `Straps`, `Hooks`, `Wheels`, `Hubs`.
- **Lantern:** `Pole`, `Lamp`, `Glass`.

Each region has its own section, `[Colors.Coat]` and so on, with 10 keys named region + setting (`CoatHue`,
`HarnessSwaps`, ...):

| Setting | Default | Meaning |
|---|---|---|
| `Hue` | 0 | Hue shift, degrees (−180..180). |
| `Saturation`, `Brightness`, `Contrast` | 1 | Multipliers, 0..3. |
| `Colorize` / `ColorizeAmount` | empty / 1 | This colour's hue and saturation at each pixel's own brightness (the shading stays). |
| `Tint` | empty | A colour multiplied in. |
| `Overlay` / `OverlayAmount` | empty / 0.5 | A flat colour mixed over the result. |
| `Swaps` | empty | Exact replacements, `SRC=DST;...` (hex). A swapped colour ignores the other settings. |

**On the Colors tab:**
- region buttons, where `*` marks a changed region;
- swatches: the game's colour on top, the result below; click one to swap it;
- the sliders;
- **Test**: obvious colours everywhere for this session;
- **a colour report** written to the log.

### `[Corpses]`: the game's delivery donkey leaves its bodies at the crossroads

Off in the core; Saddle Up's "Donkey leaves corpses at the crossroads" (Cart section) sets the switch (a session
override, like its other switches). Full story: [corpse-delivery.md](corpse-delivery.md). Panel rows: General tab, "Corpses at the
crossroads".

| Key | Default | Meaning |
|---|---|---|
| `CorpsesAtCrossroads` | false | The switch. Off: nothing of the game's delivery is hooked. On: four patches go in (the pallet step, the graph's fallback drops, the delivery walk, the "New Body" notification) and come out again when it's switched off. |
| `CorpsesUnloadAtCrossroads` | true | The donkey walks out from behind its tree to `CorpsesStandPoint`, unloads there and walks back to vanish. Off: it walks to the morgue as in the game; the bodies still appear at `CorpsesDropPoint` when it arrives. A quest that keeps it at the morgue for a talk keeps the game's walk either way. |
| `CorpsesStandPoint` | `donkey_01_01` | GD point it walks to and unloads at (the road beside the nun). `crossroad_nun_corpses`: right beside her; `donkey_02`: further west; `donkey_01`: its own spawn point (then it unloads on the spot after `CorpsesUnloadDelay`). |
| `CorpsesDropPoint` | `nun_body_drop_point` | GD point the bodies are left at (the game's own spot by the nun). |
| `CorpsesNeverRot` | false | The bodies it leaves never turn into a grave mound (the game's rule: about 75 minutes of play out of sight). |
| `CorpsesNotification` | The donkey left a body at the crossroads | Shown instead of the game's "New Body", with the body's icon. Empty: the game's own. The shipped text shows in the player's language when a translation has it (`notice.crossroads`); a text of your own as you wrote it. |
| `CorpsesUnloadDelay` | 1.5 | Only when it unloads on the spot: seconds before the bodies appear. |
| `CorpsesLeaveDelay` | 1 | Only when it unloads on the spot: seconds before it vanishes. |

### `[Look]`: skins

Per instance (a look key: an instance with its own look reads only its override or this default). Saddle Up's Mounts panel
section sets the player's mount and skin. Full story: [skins-design.md](skins-design.md); packs: [skins.md](skins.md).

| Key | Default | Meaning |
|---|---|---|
| `Skin` | (empty) | The skin by its full name, `<mount id>/<skin>` (`saddleup-critters.rat/default`, `saddleup-critters.snail/default`, `saddleup-critters.worm/default`, `saddleup-dragon.dragon/default`, `saddleup.gerry/default`, `donkey/saddleup-donkey-skins.hellfire`, `donkey/saddleup-donkey-skins.royal-parade` with GK2 Saddle Up: Donkey Skins; a clear short name such as a mount's id finds its default too, a skin's own name, `saddleup-donkey-skins.hellfire`, the donkey's; no old name finds anything); the mount is the skin's; shown in Saddle Up as the Mount list and the mount's Skin row, docs/mounts-design.md; any pack or mod skin). Empty or `donkey`: the game's own look. A skin that isn't installed leaves the donkey as drawn and keeps the choice. |

**A mount's sounds.** A mount's and a skin's own sounds live in the `[Sounds]` of its `mount.cfg` and its `skin.cfg`
([`docs/mount-sounds.md`](mount-sounds.md)); the keys above are the base they sit on. The donkey's own sounds (the
bray, the lip smack, the chewing, the getting-on and getting-off snorts riding plain) never reach another mount: a
creature without its own is silent there, and the log at the game's start says what each skin is missing. A mount
may still pin a sound key in its `mount.cfg`'s `[Tuning]` (a volume, a timing); none of the built-ins does any more.

### `[Effects]`: retired (0.37.0)

Since 0.37.0 (2026-10-25) the cfg has no `[Effects]` section: nothing picks or shows an effect on a mount (effects
are registered only, [api.md](api.md) "Effects"). Its seven keys (`Effect`, `EffectWhen`, `EffectTrail`,
`EffectWithCart`, `EffectInFights`, `EffectOnFoals`, `EffectNightBelow`) are retired: the API removes their lines
from a player's `dreas.gk2.donkeyapi.cfg` at start (`Plugin.DropRetired`), and a side file's instance keys `Effect`
and `EffectWhen` are dropped on load. How a shown effect behaves is fixed in `Effects.cs` for now: the trail on, the
ring round the mount only, shown in fights, not on babies, never indoors.

### `[Debug]` and `[Safety]`

**The `[Debug]` keys are in the cfg only with the dev tools unlocked** (`DevTools.cs`, 2026-10-13): by the sources on
this machine (a dev build records the folder), or by the marker file `BepInEx\config\dreas.gk2.dev` (an empty file;
the same marker unlocks Move Building's `Debug.FaultInjection`). Without either, a player's cfg has no `[Debug]`
section, the keys answer their defaults from a scratch config that is never written, and the panel, F5, F11, the
tuning and nudge keys and the perf log do nothing. The log says `Dev tools unlocked by ...` when they are.

| Key | Default | Meaning |
|---|---|---|
| `TuningWindow` | false | **Dev tool for mod authors.** While mounted, a panel in the top-right corner with tabs General / Riding / Cargo / Lantern / Sounds / Colors / Instances / Debug / Performance (the last second's frame costs) / Sources / Mounts (one creature at a time, what you ride by default: its mount's rider seat per style, cart, foals, and its skin's picture offsets, saved into the creature's own skin.cfg; docs/mounts-design.md section 6). Changes apply live and are saved as you make them; yellow rows differ from the mod default; right-click a row to put it back to the mod default. Every row and button has a hover tooltip (rest the mouse on a row's label or a button for half a second): a settings row shows the setting's own cfg description, cut to whole sentences; buttons and the Cargo tab's controls carry their own short texts (`Tip(...)` in `TuningWindow*.cs`, drawn by `DrawTooltip` at the end of the window, outside the control order). `TuningWindowScale` (1.5) sets its overall size, `TuningWindowFontScale` (1) the text size inside it, `TuningWindowWidth` (470) its width; all three have - / + steppers on the Debug tab and the rows scale with the width. Rows another mod overrides this session are cyan and locked. In a release build (`-p:ForDist=true`) there is no "Make these the mod defaults" button. |
| `TuningWindowKey` | F11 | Hides / shows the panel (e.g. for screenshots). The game doesn't bind F-keys; Shift+F11 is left to its Workshop creator. `None` = no key. |
| `SelfTestSpot` | (empty) | Where the self-tests start, `scene|x,y,z`; written by the runner after a full run (every scenario) with no failures and no warnings, used at the start of the next run in that scene (the keeper is moved there and put back afterwards). Empty: from where he stands (2026-10-10). |
| `TuningWindowHidden` | false | Whether the panel is hidden right now; written as the key toggles it, so a panel left hidden stays hidden after a restart (2026-10-09). |
| `TuningKeys` | false | keypad 8/2 torso, keypad 4/6 legs sideways, Insert/Delete legs up/down (not PageUp/PageDown and Home/End: the Grave Zoom mod's keys), one art pixel per press, editing the current style's values. Turn off for normal play. |
| (Debug tab buttons) | | "Start a real delivery now" fires the game donkey's own `full_cycle` script event with its body roll forced to pass (a Harmony prefix on `Flow_Body.DoAction`, active for two frames after the press, drop chance untouched), so the real cart can be watched on the same ground as ours. "Dump the game donkey's script" writes the `npc_donkey` flow graph to `BepInEx/GK2-script-npc_donkey.json`; the text field sends any of its events. See `PROBE-FINDINGS.md` for the routine. "Dump carry facts" writes `BepInEx/GK2-carry-facts.txt` (the donkey prefab's drawer rules, its inventory filters, every big item, the overhead mesh elements) and "Put in cart inventory" / "Take first out" add or remove a plain test item on the mounted donkey's own inventory (`CartSlots` slots) to watch the game's loaded-cart mesh react (Round 7 of the findings; groundwork for carrying cargo). "Drop it here" spawns any big item in front of the keeper with the game's own drop routine (a normal, saved world drop; `<` `>` cycle through all of them; a corpse comes from the delivery script's body definition; zombies cannot be spawned from an id). "Photograph all cargo combinations" puts every distinct item shape alone and every ordered pair on the mounted cart in turn, each pair twice (beside each other, and the second on the first), screenshots and crops each, and writes `BepInEx/GK2-cargo-sheet/index.html`, two grids of all pictures (rows: first item, columns: second) with the settings used; the cart must be empty to start (a dismount mid-run aborts the sheet and discards its test copies). |
| (F5, with the panel on) | | Writes a `[held]` line: the keeper's held-item view and animator layers (Round 14 of the findings). |
| `DisableOnGameUpdate` | true | Do nothing if the game's code changed since the audit. |

## How it works

- **Speed**: `PlayerPhysicalBody.SpeedMultiplier` is a public property the game itself uses (the bow and sword states
  set it to 0.5 while aiming). The mod sets it to the configured value while mounted and to 1 on dismount. Movement
  is force-based with linear damping, and the probe measured top speed scaling exactly with the multiplier.
- **The donkey** is a temporary world object created the same way as the game's build preview:
  `new WgoData("npc_donkey", …) { isTempObject = true }` spawned with `Wgo.Spawn`. Temp objects are never added
  to `WorldData` or to any zone list, so they never reach the save file. Its colliders are disabled (as the game does
  for the carried fight flag and for the preview), and the cart parts are shown or hidden by name per style.
- **Following**: every frame the donkey's `Position` is the keeper's position plus the depth and centering offsets,
  its `MovableDirection` is the keeper's facing, and its animator state mirrors the keeper's walk/idle. The prefab's
  body sprite is drawn 0.48 units to its facing side, which the centering cancels.
- **Rider**: the keeper's sprites hang under one transform (the one carrying the Animator); its local height is
  shifted by `SeatOffset` while mounted and restored on dismount.
- **Side view** (second Harmony patch): the donkey's own clips are only `static/walk/graze/ear/lips` left and right,
  and its rotation preset knows only Left and Right; there is no up/down donkey art. Every path that sets the
  keeper's sprite facing ends in `AnimationComponentBase.SetDirection(Vector2)`, so a prefix limited to the
  keeper's `PlayerAnimation` turns any facing with a horizontal component into pure left/right and keeps the last
  horizontal facing for vertical movement. The donkey is given the same facing. Side effect: the game places the
  interaction box on the side the keeper faces, so while riding up or down you interact with things beside you,
  not above or below. This always applies while mounted; dismount for the normal behaviour.
- **Attached script suppression** (the one Harmony patch): `WgoData`'s constructor starts the definition's attached
  flow script, and the donkey's script would teleport it to its delivery point and walk its route. A prefix on
  `WgoDataScriptsManager.CreateScript` skips creation only while the mod is constructing its own `WgoData`.
- **Dismount rules**: anything that takes the keeper out of free walking dismounts automatically: work, ladders,
  building, planting, fishing, drawing a weapon, sleep, death, cutscenes, co-op. Opening chests or the inventory does
  not, and same-scene doors do not. A door that loads another scene is decided at the arrival, under the black screen
  ([scene-doors.md](scene-doors.md)): with `StayMountedThroughDoors` the mount is made again in the new scene, without it
  the ride ends there with the mount parked at the door in the scene left.

## Safety

- **No save changes.** The donkey is a temp object outside `WorldData` (never added to a scene list, so the save's
  object graph cannot reach it or the cart inventory); the speed multiplier lives on a MonoBehaviour; the seat offset
  on a transform. Nothing new is serialized. Saves made while mounted load without the mod exactly as they would
  otherwise (you are simply on foot). Round 11 of `PROBE-FINDINGS.md` is the full audit: every save path (the only
  one is the end of sleep), every item hand-over and its GUID bookkeeping, and the menu, load, death and door cases.
- **Cargo is always handed back before a save**: the state change that leads to sleep dismounts first, and a prefix
  on `SaveSystem.Save` is the second line. What the game refuses to drop goes to your hands, and anything the mod
  cannot place is named in the log as LOST (never seen so far).
- **`MountWgoId` is checked** before anything is built: definitions with town quality, an NPC life-sim group or
  start items would leave a mark in the save when constructed, so they are refused with a message.
- **Worst case** if the plugin crashes mid-ride: `ForceCleanup` hands the cargo back and restores the keeper; at most
  a donkey view lingers until the scene unloads. Nothing persists. Setting `Enabled=false` mid-ride does the same.
- The real `npc_donkey` NPC is never touched; the mod only reads its prefab.
- MVID guard, `Access.Verify()` of every game member used, and all-or-nothing patching as in the other mods.
  Refuses in co-op.

## In-game test list (with Saddle Up installed)

1. **Log:** `GK2 Donkey API 0.35.0 loaded; nothing happens until a mod uses it.`, then Saddle Up's line,
   with no errors.
2. **H:** the donkey appears under you and you sit on it. Walk in all four directions: it faces left or right with
   you, the walk animation runs, and you're clearly faster. **H** again gets you off, at normal speed and height.
   With the cart parked somewhere (G, drive off, G to get off), walk far away or into another area and press **H**:
   the donkey alone comes, the cart stays where you left it with its load; **G** then brings the cart. With the
   setting "Calling the donkey leaves the cart parked" off, both come and the cart is left next to you.
3. **G:** the cart, with its lantern. **H** in the cart switches to riding, **G** back to the cart, and **G** again
   dismounts.
4. **Stays mounted:** opening a chest or the inventory keeps you mounted.
5. **Automatic dismount:** a workbench, a ladder or a weapon. Mounting while working or in build mode is refused,
   with a bubble.
6. **Indoors:** a building door ends the ride (`DismountIndoors`).
7. **Cargo:**
   - two pickups go onto the cart;
   - interact with nothing in front sets the top one down;
   - in Ride style, ground items show no outline and can't be picked up.
8. **Quit to the menu while mounted and load again:** you're on foot at normal speed, with no errors.
9. **Sounds:**
   - hoofsteps on grass, road and wooden floor, and none of the keeper's own steps;
   - graze chewing and the occasional bray;
   - in the cart: the wheel rumble, a thump on loading, and the bell when setting off with cargo;
   - the game's SFX slider at 0 silences all of them.
10. **Without Saddle Up:** H and G do nothing.
11. **Colours:** the test list in [`docs/colors.md`](colors.md). The one that matters
    most: after recolouring, the game's own delivery donkey still looks normal.
12. **Donkeys and carts in the world:** the test list in [`docs/instances.md`](instances.md).
13. **Idle shuffle:** the test list in [`docs/roaming.md`](roaming.md).
14. **Foals:** the test list in [`docs/foals.md`](foals.md).
15. **A chest on the cart** ([`docs/portable-chest.md`](portable-chest.md)), all passed 2026-10-09:
    - driving the cart up to a plain storage chest shows "[F] Load onto the cart"; F lifts it, drawn on the bed, and
      the cart takes no other cargo ("The cart is full.");
    - with cargo aboard, or a zombie heading for the chest, F is refused with a bubble that says why;
    - E with nothing in front sets it down behind the cart; on foot at the standing cart the chest offers "[E] Open"
      (the real contents) and "[F] Set down";
    - sleep with it aboard, quit and load: it rides again (`restored with the save` in the log);
    - the mod removed (both DLLs renamed) and the save loaded: a normal chest stands by where the cart was, openable,
      with its items, removable; the mod back: lifted onto the cart again;
    - a door to another scene: "The chest stays by the cart." and the chest stands at the cart.

Still untested: a save while mounted
(the bed is indoors, so normal play always dismounts first).

## Probe (`tools/GK2DonkeyProbe/`)

Development-only plugin used to gather the facts above; it lives outside `src/` with its archived reports and logs.
Not part of `dist/` and not installed. What it dumps and its hotkeys: [`tools/GK2DonkeyProbe/README.md`](../tools/GK2DonkeyProbe/README.md).
