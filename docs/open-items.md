# Open and deferred items

What is built but not yet seen in game, what is undecided, and what was put off. As of 2026-10-03, API 0.20.0,
Saddle Up 0.1.0. Tick items off (or delete them) as they're checked; add new ones at the end of their list.

## Next (decided, not built)

- **The journal's picture: DECIDED 2026-11-01, keep today's (nothing to build).** The user: "whatever there is, lamp or
  not, the entire thing should be centered accordingly." That is what it does: the picture is cut to what is drawn
  with even margins (with the lamp, the mount, cart and lamp centred within 3 px; without, the mount and cart within
  2 px; measured 2026-11-01 00:30) and `MountsPanel` centres it in its box (anchors and pivot at the middle). The
  lamp switched on or off moves and resizes the mount a little, as the whole changes. History below.
  (Asked 2026-10-29: frame as if the lamp were there, centre on the mount; the user, after 0.13.0's
  fixes; docs/per-skin-looks.md §7): today each picture is cut to what is drawn, so with the lamp the mount sits
  lower-left and about 18% smaller than without it. Measure with the lamp forced visible, record the mount+cart
  rectangle, centre the panel's picture on it at a scale that keeps the lamp's room (PreviewStage, MountsPanel.Fit, the
  panel scenario's lantern check). Left for the next update.
  Studied 2026-10-31 (not built). **One question to measure first:** does "as if the lamp were there" include its
  glow? The glow is a big soft sprite drawn only when lit, and the 371 vs 320 px of 2026-10-29 were lantern:lit
  against lantern:off; there is no width for lantern:dark (the lamp without its glow). The measure counts pixels
  with alpha over 8, so a dim glow by day counts for less.
  **Measured 2026-10-31 23:31** (the Measurements group, GK2-lamp-framing.tsv), the donkey's skins Default, Armored and
  Royal Parade alike:
  - with the lamp: the picture 371x243, the mount and cart about 281x163 at (18 to 22, 62), their centre 25 px left
    and 22 px low of the middle; the lamp adds about 50x40 at the top right;
  - without it: 320x198, centred within 2 px.
  "Dark" (on, not lit by day) stayed lantern:lit on the noon stage, so the glow wasn't separated. The probe now also
  photographs with only the glow off (TestHide.Glow) and reports the lamp's parts (TestLampReport).
  **Measured 2026-11-01 00:14:** the glow adds nothing to what is drawn (with and without it the same rectangle, every
  skin): "as if the lamp were there" is the lamp alone. With the lamp, what is drawn (the mount, the cart and the lamp,
  323x204) sits centred in today's 371x243 picture (margins 24/24 and 21/18); only the mount and cart are off-centre,
  because the lamp takes the top right. "Dark" is still lit on the noon stage (the stage lights the lamp by day).
  **What the choice means, in numbers (the Default skin):** framing centred on the mount and cart with room for the
  lamp on all four sides needs about 420x277 (half-widths: 192 to the lamp's right edge, 120 to its top, from the
  mount and cart's centre, plus the margins). The mount then shows about 12% smaller than with today's lamp picture,
  and about 24% smaller than without the lamp, the same with the lamp on or off.
  The other ways:
  - frame the mount and cart alone (320x198, always centred, the lamp cut at the top right when on);
  - keep today's.
- **Hellfire's lamp: RESOLVED 2026-11-01 00:30, not a bug (the probe's timing).** With the settle wait, the probe's
  "before" said: Hellfire wanted, Armored still worn, Hellfire's sheet building (not ready), the picture settling and
  rightly holding its last photo. 22 frames later Hellfire was worn and framed for the lamp (371x242, like every other
  skin) and nothing was cut. The runs before measured during the build. History below.
  (found 2026-10-31 by the lamp framing measure): with Hellfire's lantern switched on, the stage
  said lantern:off (pole not shown), yet a lamp part drew at the top right, reaching the picture's top edge
  (299x180 against the mount's 278x162). Hellfire's skin.cfg says nothing of the lantern. Not changed.
  **Measured 2026-11-01 00:14:** the lamp's parts all draw (the pole, `gk2_hanging_lamp`, both lights; the paper's
  LanternShow override on, the rig's pole shown and glow drawn), so the lantern is on; what is wrong is the picture's
  framing, still the one taken without the lamp (`FramedVariant` lantern:off, 320x198): the lamp is cut at the top and
  the right. The other skins framed again for the lamp (371x242). `PreviewStage.RenderLit` frames again when the
  variant changes, so for Hellfire it didn't run, or ran without seeing the change; which gate held it (settling, the
  render frame, not asked) is not known yet. The probe now writes the stage's state with each measurement
  (`PreviewStage.TestCartState`) for the next Measurements run. The likely cause, from the code: the probe moved on
  after 6 frames, and a look whose sheet is still building (`Settling`) keeps its last photo and frames nothing, so
  Hellfire may have been measured before it was worn. The probe now records the stage at that moment, then waits up to
  10 s for the look to be worn and framed (counting the frames) and measures after: "settled after N frames" = a probe
  artifact, "NOT settled in 10 s" = a real bug, with the stage's state. Not changed.
  **Sketch:**
  - `Lantern.LanternRig` gets a force switch that `ApplyLight` honours: the pole shown, and the glow if the answer
    is yes.
  - Each measuring step (`PreviewStage.TightenStep`) takes two photos:
    - one with the lamp forced: the outer extent;
    - one with the lamp's renderers off: the mount and the cart.
  - The frame is centred on the second, as wide and tall as the farthest edge of the first on either side.
  - The lantern state leaves the framing key and the disk key (`FramingFileVersion` 3), and the variant re-measure in
    `RenderLit` goes.
  - The panel scenario's lantern check changes to: toggling the lamp leaves the picture's size and framing as they
    are.
  - Cost: two read-backs a step (2 to 3.6 ms each) over 20 frames, once per look.
- **DONE 2026-10-31: the key that opens the Mount Journal is labelled "Mount Journal"** (it said "Mounts panel"),
  its description and the Mounts button's "Opens the Mount Journal.", Saddle Up's README table with them; the cfg key
  stays. Ships with Saddle Up's next release.
- **The Jester: a later Donkey Skin Pack update** (decided 2026-11-06, the user, at the 0.16.0 hand-off: "Ship now,
  Jester later"). Not in 0.16.0 or the packs' 1.2.0. It goes into the pack (1.3.0) once the user has approved its
  look; open from its last review: the in-between lip frames (lips 04 and 06) and a bell on the tail tip (a tail-tip
  point in the rig first); then its name and parts in the 11 languages, the pack's notes, pages and pictures
  (docs/sprite-tools.md, "Into the pack").

## To check in game (built and deployed, not yet seen)

- **A baby with no room beside its lead, and the stuck report on resting babies** (built 2026-11-06, deployed 03:51;
  docs/foals-catch-up-loop.md section 5). The user's choice: A + B2 and the report fix. Since then, the `Taken` fix
  (deployed 14:34): a parent that doesn't shuffle took its baby's own slot. Open:
  - the F11: GREEN 2026-11-06 23:40 (2009/0/0, nothing skipped; the story hold worked). Before: With the `Taken` fix the no-room test passed,
    but 14 others were refused: a story event the yard's jump test started took the keeper's controls. Now held for
    every run (`Dev/GameQuiet.cs`, docs/self-tests.md "Safety"). To run the whole F11 again;
  - by hand: a mount left by the yard's house door with its babies. They stand or trot, with no jump in view and no
    stream of "[foal]" lines.

- **A mount whose saved skin isn't installed** (found in rehearsal B, 2026-11-05: the dragon picked was drawn and ridden
  as the plain donkey). The user moved it into 0.16.0 ("as part of the same major update ... public release will wait").
  - Investigated and built 2026-11-05 night, deployed 22:13 (docs/missing-skin.md): one rule, `Looks.StandIn`, in all
    eleven places that fell back to the donkey.
  - The whole F11 green 23:20 (2000 passed, 0 failed, 0 warnings) with the twelfth place fixed; seen by hand ~23:03 (the
    user: "ok seems fixed now").
  - Rehearsal B again, PASSED 2026-11-06 01:41 with the rebuilt release zip: the dragon with `default-x` wore its own
    look and was ridden as the dragon, Larry the same, no warning (docs/missing-skin.md section 8). Asked for: the
    journal's picture and the ride are the
    dragon in its own look, and the Skin row still says "Default x (not installed)").

- **Seen by hand 2026-11-05 evening** (the user, after the F11 of 19:19: "hand tests ran well too"): the three entries
  of this release below (the five tabs, the mounts left in the world, a called mount's babies, docs/foals-called.md).
  Kept here till the 0.16.0 release's rehearsal has captured the fixture (the last line of the first entry): done,
  the rehearsals of 2026-11-06 confirmed it (the same keys); these entries go once 0.16.0 is public.
- **Saddle Up's options in five tabs** (2026-11-05 evening, deployed 17:19; docs/options-regroup.md): F11 green 17:55
  (1957 passed, 0 failed, 0 warnings; the scenario "options: Saddle Up's five tabs" with it). By hand:
  - the tabs Keys, Mount, Cart, Safe spot, Freeplay;
  - the Mount tab's two headings, Mount Behaviour and Sound, the first headings this window draws (bold, a faint line
    under each), and no scrollbar;
  - the button reads "Mount Journal" and opens the journal;
  - "Send your other mounts home" is gone while "Leave your mounts in the world" is off and comes back when it's on;
  - Keys: Send your mount away right after Drive the cart;
  - the first start's log: one "carried over" INFO line per moved key (six) and per renumbered section, no warning.
  At the next release, the fixture of this cfg (docs/release-checklist.md 3b): six keys changed section and the
  sections after Colours renumbered, so "no new fixture, the same keys" (0.14.0's reasoning) doesn't hold.
- **The options window** (2026-10-30, API 0.42.0, deployed 21:05; docs/options-window.md): F11 done (the full run 1402
  passed, its one failure the stale integration-tests DLL; the garbage survey rerun 3 of 3; the final build's full run
  21:50: 1412 of 1412, the framework installed; a start without the framework 21:54: clean, the Settings window's
  button and the journal's opened the window and came back). Seen in the log by
  hand: the Mods menu's Settings button, the Settings window's button and the journal's Options button open the
  window and come back where they were. Still to look at by hand:
  - the pause menu, Settings: the "GK2 Saddle Up options" button above OK (its look next to OK, the gamepad reaching it);
  - the window: the sections left, the rows right, the line at the bottom under the mouse and on the gamepad;
  - a key box: click, press Ctrl+G; click, press and let go Left Shift alone (Climb's default); Backspace; Esc;
  - two pressed keys alike (Ride on G): "Same key as Drive the cart" under both; set back, it goes;
  - overlaps: seen by hand 23:13: Send your mount away on Ctrl + G sent the mount away, riding and driving, with no
    cart called; G alone drove the cart. (The user then set it to Enter: the key box takes Enter as a key.)
  - the journal's buttons (Options centred under the list, Customize under the picture, Drive the cart and Ride on
    the right, no Done; 23:32): seen by the user, Skins and effects 634 of 634 at 23:44;
  - by hand, 23:44 (the user, from the main menu through the Mods menu): a lone Left Shift set, Backspace to None,
    Esc, Defaults on Keys and Freeplay (Set back: 2 and 3 changed), the main menu, the gamepad: all done;
  - Defaults on a section: asked, Cancel keeps, Set back sets it back;
  - the Mounts button: the journal over the options, Escape back to them, Escape back to the Settings window;
  - the journal (L): its Options button, the options over it, their Mounts button back to it;
  - the main menu, Settings: the button, the window, the Mounts and safe-spot buttons greyed ("Only in a game");
  - GK2 Mod Framework (installed here): Saddle Up and the API listed as registered (a check mark, no "Imported
    settings"); Saddle Up's Settings button opens the options window, Escape back to the Mods menu on Saddle Up;
    the log line "GK2 Mod Framework's Settings button opens the options window of our pages";
  - among other mods (built 21:24; F11 628 of 628 at 21:35): at Saddle Up's defaults no key clashes with the 11 keys of
    other mods or the 30 game bindings installed here; with other mods, watch for "Same key as" lines that are noise;
  - screenshots of the window for the Nexus and Workshop pages: the old Mods-menu pictures are out of the page texts
    (media/GK2ModFramework-Mods.png, settings.gif, NoGK2ModFrameworkSettings.png stay in media/ until replaced;
    so does Donkey-Cart-Colors-Editor.png, out of the page texts 2026-10-31 for journal-donkey.png and colours-donkey.png).

- **The keys wait while any text box has the cursor** (2026-10-30, KeyActions.TextBoxHasCursor; the user: L typed in
  the Tech Tree Search box opened the Mounts panel): typing an L in that box leaves the panel shut, L outside it
  still opens it; F11 `PanelSmoke`'s three text box checks. Not covered: IMGUI text fields (BepInEx's Configuration
  Manager), whose focus is `GUIUtility.keyboardControl`, not the selected object.

- **Fixed 2026-10-30, to see in game: the window under the panel was set aside only for 18 of the game's 62 windows** (2026-10-30,
  from the decompiled 1.011): `HideUnder` and `RestoreUnder` match `LazyWindow<LazyWidgetDataBase>`, and C#
  classes have no generic variance, so every window with its own data type (44, the Character window with the Tech
  Tree, the inventory, chests, the input dialog among them) stays shown and live under the panel; the log then says
  "opened over the game" (so it did for the opening from the Tech Tree in the user's session of 19:01). What that does in game (Escape, Ride or
  Drive from the panel over the Character window) is not yet seen. F11's way-back test caught it (2 FAILs); fixed
  (`under` is a `LazyWidgetBase`, closed through its `LazyWindow<T>.Close`, MountsPanel.CloseWindow). To see: L on
  the Tech Tree, Escape: the Tech Tree back as it was (the search box too); L, Ride: the window gone, riding.

- **Built in or external** (2026-10-26, docs/making-a-mount.md): the Mounts panel lists the donkey, Larry, the
  dragon, rat, snail and worm; the dev world's dragon and colours came back through `Catalog.renamedMounts` (gone
  since 2026-10-27: an old id finds nothing now) and a save writes the new ids; an F11 Mounts tab edit lands in the repo's `packs/` (GK2MountsSourceDir); a pack's DLL moved out of
  `plugins\` -> its mounts "(not installed)", the choice kept, no warning; back -> back; a pack's plugin folder renamed
  to sort before `GK2SaddleUp` (and after) loads the same; the release rehearsal with each pack's own zip.

- **The Donkey Skins pack and the integration tests** (2026-10-27, docs/making-a-mount.md, docs/self-tests.md): an F11
  run with `tools/GK2DonkeyAPI.IntegrationTests` deployed (`-p:Deploy=true`), all groups, the API's 95 and the plugin's
  33; a run without the plugin (the API's alone); a run with `GK2SaddleUpDonkeySkinPack` left out (its scenarios skip
  with the reason); in game, the donkey's Skin list offers Hellfire and Royal Parade from the pack, and without it a
  donkey that wore one shows the game's donkey with the choice kept; `dist/` rebuilt with the fifth DLL, the release
  scans with the layering scan, and the zip rehearsal.

- **Content from many mods** (API 0.40.0, 2026-10-26): F11's new scenarios (Never lost: the held side file, records
  carried forward, handle ownership; Skins and effects: hostile files, no throw, order and identity, versions and ids)
  and the updated "ids" scenario; a normal load and save keep every parked cart (the log's "Persistence:" lines, a
  `.bak` next to the side file after the second save).

With GK2 Mod Framework installed:

1. **Choice labels in the Mods menu** (`MenuLabels.cs`): the framework shows each value's plain name, so the API
   writes the page's labels over its dropdowns.
   - Riding speed: Normal (x2 walking speed), Faster (x2.25), Fastest (x2.5).
   - Cart speed: Normal (x1.5), Faster (x1.75), Fastest (x2).
   - Coat, Harness, Paint, Lantern light: "Game default" (not "Game"), "Dark wood", "Warm (game default)".
   - A picked value still sticks after closing and reopening the menu.
   - Every dropdown list of our pages is at most 8 rows tall and scrolls (`MenuLabels.MaxListRows`; the 24 palette
     colours ran off the top of the screen, 2026-10-03).
2. **"Setting a key" note** sits right under Status, before the first key (`MountSettingsPage.AddKeyHelp`).
3. **Backspace clears a key in the Mods menu:** the framework's capture takes Backspace as a key; the API clears it
   at once (`MountSettingsPage.ClearIfBackspace`). The field should show no key, not "Backspace" (if it does, leave
   the page and come back to see whether it's really cleared).
4. **GK2 Donkey API in the Mods list** (its own entry, no Settings button), and Saddle Up's details show
   `Dependencies: dreas.gk2.donkeyapi`.

In a game:

5. **The two speeds** feel right: riding at Normal (x2) as before; Faster and Fastest noticeably faster.
6. **Baby donkeys 2 to 5:** more than one foal at a time has never been seen in game (the siblings' spots around
   the parent exist in `Foals.cs` but are untested). Also: the count going down removes the extra foals, and the
   first foal keeps its save key `"foal"` (the others `"foal2"` to `"foal5"`).
7. **Defaults** (Saddle Up's cfg was reset 2026-10-03): bell key B, bell when setting off off, both speeds Normal,
   no baby donkeys, keys H and G.
8. **Keys:**
   - J does nothing (Saddle Up sets the API's `HitchKey` to None).
   - E (interact) hitches a cart you ride up to ("Hitch the cart").
   - H while driving leaves the cart; when it can't, the keeper says why in a thought bubble.
   - H and G work while walking (the API polls them: `KeyActions`).
9. **Building doors** always dismount (Saddle Up forces `DismountIndoors`; the setting is gone from Saddle Up).
9a. **The door bug, fixed 2026-10-03 (API 0.18.0):** ride into the house and come back out. You shouldn't be stuck
    in the doorway behind the parked donkey and foals. The likely cause is navmesh cuts and holes the donkey views
    left behind. They're now removed, and the log measures them and the colliders around the keeper at each door
    ([foals-indoors.md](foals-indoors.md), "The door bug").
9c. **The "double donkey"** (a still head over the walking donkey): settled 2026-10-03 by measurement, see
    [pooled-parts.md](pooled-parts.md), "The double donkey, settled". To confirm over normal play: no
    `[heads] ... a still head` warning in the log, with and without the cart, foals included.
9d. **The pooled-parts guard** (`DonkeyPrefab.cs`, [pooled-parts.md](pooled-parts.md)), built 2026-10-03:
    - check the log for `Mount: the donkey prefab's clean state read`;
    - `[pool] ... leftover(s)` warnings should not appear (each one names a change the mod didn't undo);
    - `[pool] ... left as it is` lines name objects the prefab hasn't: confirm they're the game's.
9e. **Wheel and hub colours** (API 0.19.0): Saddle Up's Cart section, "Wheel colour" and "Wheel hub colour", each
    with a Custom colour. The presets are first guesses (judge them in game, and the picture). Paint's Dark wood no
    longer darkens the wheels.
9f. **Foals at doors** (2026-10-03): coming in and going out, no two foals in the same place, and none on top of the
    keeper. If one is, the `[foal] ... caught up with` line says "no slot with a clear line" and why.
9g. **Lively foals** (API 0.20.0, [foals.md](foals.md) "Lively foals"): more movement around the parent: varied
    steps and speeds, strides in a row, a quick trot now and then. Judge the values (the `ShuffleFoal*` keys, live
    on the dev panel), and watch for foals caught up in view (wedged) more often than before.
9h. **Fishing while mounted, and ground the keeper is put on** (2026-10-03, [safe-ground.md](safe-ground.md)):
    - ride to a fishing jetty and press E: the ride ends where you stand (`Dismounted (the game walks the keeper)`),
      the keeper walks to the spot on foot, and the fishing pose shows, not a walk on the spot;
    - the donkey stays on land; if the ride had left it off the navmesh the log says `was left off walkable ground`;
    - the donkey still standing in the lake from the bug: E on it brings it to you (`its seat is no place for the
      keeper ... it comes to him instead`), and you don't fall;
    - an ordinary dismount next to a fence or a wall: the donkey doesn't move and there's no `left off walkable
      ground` line;
    - after fishing, getting on again works (no "I'm busy.");
    - hitching a standing cart on plain ground still works.
    - (confirmed 2026-10-03.) Second round, water and carts ([safe-ground.md](safe-ground.md), "Other places
      checked"): drive the cart onto the jetty and get off: the donkey and cart move to land (`with its cart off
      walkable ground`); H there to leave the cart: "The cart can't stand here."; donkeys and foals idling by the lake
      don't wander into it; ordinary dismounts and leaving the cart on plain ground work as before.
    - Fence regression (fixed 2026-10-03, safe-ground.md): riding along a fence, G brings the cart and hitches it;
      a cart standing by a fence hitches when you ride up to it; no `hitching ... refused` lines.
9i. **Rig flickering left-right after getting on while moving** (2026-10-03): the user's repro, donkey (or cart)
    facing left, keeper holding right, E while still moving: the rig flipped every frame until the key was let go.
    Cause: `SetFacingDirection` at getting on leaves `PlayerData.Direction` stale (the game copies the animator's
    direction into it only when that changes), and `Follow` read it. `Follow` now reads the keeper's animator
    (`KeeperDrawnDirection`). Confirmed in game and in the log 2026-10-03 (one turn, the stored direction stayed
    stale underneath); the temporary `[facing]` probe is removed. Still to see: hitching while moving.
9j. **Rider motion** (API 0.21.0, [rider-motion.md](rider-motion.md)): riding at a walk, the rider bobs a little more
    and a step late, his hands stay steadier and move with the strides, his head settles after the body. Judge the
    amounts on the dev panel (and whether 0.5 px hand sway shows at all). Check both facings, stopping mid-stride
    (everything back in place at once), getting off (no hand or head left out of place, then walking on foot looks
    normal), the cart style unchanged, and no `rider motion found ...` warning in the log.
9k. **Foals cross the bridge by the house** (2026-10-03, [foals.md](foals.md) "The bridge by the house"): both ways,
    with no `no step fits` or `no way around` line at (-21, 6, 19); they walk on the deck, not in it (`StandHeight`, built 2026-10-03), and ordinary ground looks as before.
9l. **The cart on a hill** (2026-10-03, the user's video `2026-10-03 11-48-07 PM`): going down, the cart seemed to
    float; going back up, a wheel went into the ground. None of the day's changes touch the ridden cart (its height is
    `FollowCartParts`, unchanged since WholeCartPitch, 2026-09-29). Measuring first: Debug tab, "Log the cart's wheels
    against the ground" (`Dev/CartGroundProbe.cs`, session only), then drive down and up that hill. Each `[cartground]`
    line gives every wheel's drawn bottom against the navmesh and the raycast surface under it.
    **Measured 2026-10-04**, three runs of the probe on the same hill. Where the root's height comes from, in Cart
    style: SnapToGround is off, so the root keeps the keeper's height. But the root stands about 0.4 away from him
    (Depth 0.24, CenterOffset 0.48, RiderOffsetPx −8): log, keeper at (20.81, 15.51), root at (20.49, 15.75). On the
    slope the root is therefore 0.1 or so above or below the ground under itself. The cart's parts hang from the root
    (on the flat, the wheels' bottom is the root's height).

    Two lift rules failed, each taking a ground difference against a point that isn't the root's ground:
    - against the donkey's body point: wheels +0.10 going down, −0.06 going up;
    - then against the root's own spot: −0.12 going down, +0.17 going up (the user's video `12-04-44 AM`: the reverse).

    **Fixed** (deployed 2026-10-04, 00:11): the lift is the walkable surface under the cart (layers 11 and 12, as the
    game's own `RaycastUtils.TrySnapToTheGround`) minus the root's drawn height, whatever gave the root that height
    (ridden, parked, unhitched, reloaded). Checked against all four measurements before building:

    | Run | Lift then | New lift | Predicted error | Measured |
    |---|---|---|---|---|
    | 1st, down | 0.387 | 0.294 | +0.093 | +0.098 |
    | 1st, up | −0.387 | −0.327 | −0.060 | −0.065 |
    | 2nd, down | 0.170 | 0.296 | −0.126 | −0.122 |
    | 2nd, up | −0.166 | −0.336 | +0.170 | +0.165 |

    The surface is searched from 0.6 above the root (`CartRiseWindow`: the slope climbs about 0.35 to the cart body
    here) down to a unit below it, so another level beside the road isn't taken.

    The probe's wheel gap is now nearly true by construction (same raycast; only the wheels' 0.42 sideways offset
    differs), so the video is the test:
    - the hill both ways;
    - the cart on the bridge;
    - a cart left standing on the hill after getting off.

    **Confirmed 2026-10-04** (the user: "looks great"; 55 probe lines, down and up twice each way): every wheel gap is
    between −0.005 and +0.005 on the slope and the flat, the applied lift always equals its target (no lag), lifts
    are 0.26 to 0.31 down and −0.21 to −0.35 up, and there are no warnings in the log. The pitch touched its 20° cap
    once (lift −0.353, it needed 20.3°). Still to see: the cart on the bridge, and a cart left standing on the hill.

    Known, not touched: in Cart style the donkey sprite itself is off its ground by the same ±0.1 on this hill
    (SnapToGround off); nobody has reported it. The earlier note that the pitch hits its 20° cap came from the wrong
    0.387 lift: the right lift (about 0.33) needs about 19°.
9m. **The ridden donkey on the ground surface** (2026-10-04, [slopes.md](slopes.md) "Built instead: A"): on the
    hill, ridden without the cart, the donkey's middle is on the ground (no float of a few pixels going down); flat
    ground and the bridge look as before. (The slant, B and C, was tried and removed.) Confirmed by the user 2026-10-04.
    Then the same for foals and standing donkeys (`StandHeight` takes the surface slightly below the navmesh too):
    - foals at the foot of the hill stand on the ground;
    - the bridge deck still holds them;
    - a lake shore doesn't drop them onto the bed.
9n. **Never locked in behind a wall** (2026-10-04, [safe-ground.md](safe-ground.md) "Locked in behind a rock"):
    - first, next to that ore in RuinedTemple (and by a fence, a wall, a building): Debug tab "Write what the move
      check says around the keeper". Every `[reach]` spot behind the rock must be refused, the open ones allowed;
    - mine the ore while riding, then get on again: the donkey is moved to the keeper's side (`... where the keeper
      can't reach it`), and getting on logs `the keeper may move from ... to ...` or the donkey comes to him;
    - ordinary getting on and hitching still work; any refusal says why (watch for one test refusing everywhere, e.g.
      `the game's walk grid has no free cell`);
    - riding along a fence and hitching there still works (the 10-03 regression).
    - ride into the house and into the church (with and without the cart): the donkey stays on the doorstep outside
      (`... stays where it stood ...: the keeper is not on it`), never inside next to you. **Passed for the dungeon
      door with the cart, 2026-10-05** (log: `stays where it stood at (23.87, 3.60, 20.56): the keeper is not on it
      (..., a door)`, the foals came in and went back out). House and church still to see.
    - after the second fix (footprint, levels): mining the ore while riding parks the donkey fully clear of the ore,
      on the floor (`moved ... to (..., 6.00, ...)`, never on the rock), or on the keeper's spot.
9o. **One hint at a time** (2026-10-04, `InstanceControls.Find`): the mod's hints ("Ride", "Load on cart", "Take
    from cart", "Hitch the cart") show only while the keeper walks freely (the game's `FreePlayerState`; not working,
    building, planting, on a ladder or attacking) and only when the game shows no hint of its own at his target or at
    what he works on, for either key (`Wgo.GetWidgetData`'s test: E, F, events). Check:
    - holding F at a crafting station next to a donkey: only "[F] Craft";
    - facing an ore or a tree with the donkey beside it: only the game's "[F]"; turn or step to the donkey and "[E]
      Ride" shows (and E rides only while it shows);
    - normal "Ride", carrying a body to the cart ("Load on cart"), "Take from cart" and "Hitch the cart" still show.
9p. **Zombies step 1, safety** (2026-10-05, [zombies-on-cart.md](zombies-on-cart.md) §6 step 1). **Passed in game
    2026-10-05** (the user: "looks good"; log: Ride and Cart, no warnings, no zombie set down). The Debug-tab and
    sheet guards weren't exercised:
    - riding (Ride style, and Cart style), a zombie at its job shows only "[F] Inspect", no "[E] Take"; E does
      nothing, and it stays at its job. On foot, "[E] Take" works as before;
    - inspect (F) on that zombie still opens its window while riding;
    - the Debug tab's test unload never discards a zombie, and the test load refuses `body_zombie`;
    - the cargo sheet: piles and scripts don't see its test items, and a save during a run aborts it (`[sheet]
      aborted (save)`);
    - no warnings from `zombie take check` or `hiding the zombie's take hint`.
9q. **Zombies on the cart, steps 2–6** (2026-10-05, [zombies-on-cart.md](zombies-on-cart.md) §6 and its test
    list). Watch the log for `linked to its copy`, `drawn lying`, `zombie box`, and never `LOST`, `no zombie behind
    it` or `stands in the world … instead` (that last one means a rescue ran: report it).
    **Round 1 passed (2026-10-05, log):** no warning or error of any mount, game included.
    - Both zombies (`zombie_name_14` head 1059 / `hed_lut_02`, `zombie_name_28` head 1055 / `hed_lut_04`) went on
      the cart and were drawn lying. Each relink kept `9 item(s) inside`: after pickups, doors (re-summon), loading
      on foot and the save.
    - Measured box 0.98 × 0.32 × 0.60, as the asset bundles said.
    - Handed off the cart by the game twice (station), set down behind the cart (spot from the zombie's own length,
      came to rest 0.3–1.4 behind), taken into the hands on foot and loaded back with E.
    - Through doors with 1 and 2 aboard. Saved and woke with both on the standing cart: lent to the save, back on
      the cart after it.
    - Saddle Up's donkey parks with its cargo at a dismount (not an API summon), so zombies stay on the standing
      cart; test 7's "set down" applies to API summons only.
    - **Found (the user, round 2):** with two zombies aboard a working zombie showed no "[E] Take" (right), but
      after setting one down it came back only after turning away and back. The game rebuilds a hint only when asked
      (`Wgo.DrawWidgets`); now asked at every change of the ridden cart (`Rig.RefreshTargetHint`). Built, to test:
      set one down while facing the worker, and "[E] Take" appears at once; load one back and it goes.
    - **Round 3 (2026-10-05, log):** no warnings or errors. The test zombie (`zombie_name_29`, made from the body
      definition `zombie_fighter_pike`, 13 items inside) lay on the ground. With the cart full, E on it gave `cart
      full, body_zombie dropped in front of the keeper` each time, the same as any ground item (the zombie's own
      hint "[E] Take / [F] Inspect" shows there; kept, so "The cart is full." still explains it). All three
      zombies swapped on and off the cart (station hand-ins, set-downs behind the cart) with their item counts
      unchanged (9, 9, 13).
    - Perf in that session: the mod at 1–2.4 ms a frame, all of it the open dev panel (Window 0.8 ms, Debug tab
      ~0.5 ms and 60–110 KB/frame of GUI garbage). Dev only; the core's own Tick stayed at 0.2 ms.
    - **Round 3 passed (the user):** the hint redraw (set one down facing a worker: "[E] Take" at once; load one:
      gone) and the setting off (the cart refuses zombies; no worker taken while riding).
    - Fixed on the way (2026-10-05): a quit-time warning, `the donkey prefab could not be read (not found)`. The
      prefab audit reads the prefab on the first view release, which in that session was at the quit, with the asset
      system torn down; `DonkeyPrefab.Ready` now skips while `Plugin.Quitting`.
    - **Found while tuning (the user's video, 2026-10-05 00:53):** moving the top zombie of a tuned
      `body_zombie+body_zombie` pair swapped the two (their heads changed places). The packer orders a pair by
      footprint area, then id, then load order. Each view is measured on its own, through world space, so two equal
      zombies differed by float noise that moved with the views, and the order flipped on every slider move. Areas
      are now compared in whole square centimetres, so equal items fall through to the load order, which doesn't
      change. Also: the `zombie box` line is logged only when a view is (re)drawn, not on every repack.
    - **Found while tuning (video 2026-10-05 01:04):** dragging the lower item's "up" past the other swapped the
      two slider blocks under the mouse (the panel lists the higher item first), so the drag went on with the other
      item and the two leapfrogged up. An old panel bug, seen now because zombie pairs get tuned upwards. First fixed
      by re-sorting only while no slider is held. Then, at the user's request (re-sorting after each release was
      still confusing), the blocks follow the pair's arrangement, never the live heights: stacked, the item the
      packer put on top first (as on the cart; the packer's order is fixed), otherwise packing order. The "(on top)" /
      "(bottom)" tags, read from the current heights, are gone too (they flipped as one item passed the other); two
      of the same item are labelled "(1)" and "(2)" by their fixed block.
    - **The sheet's stand-in zombies (built 2026-10-05, to test):** with an empty cart, Debug tab, "Photograph all
      cargo combinations". Check:
      - `[sheet] stand-in zombie … made` twice;
      - a `body_zombie` row and column, and the 10-head strip;
      - `stand-in zombie … removed (the sheet ended)` twice;
      - no `left the cart`.
      Then dismount mid-run once: `[sheet] aborted (dismount: …)`, both stand-ins removed, nothing left on the
      standing cart.
    - Not yet: tuning. Already done: a third zombie with a full cart (only two in the save; a Debug-tab "Spawn a test zombie" button is
      built for it), the setting off, and tuning.
9b. **Baby donkeys come indoors** (0.18.0): the test list in [foals-indoors.md](foals-indoors.md). Check especially
    the `[indoors]` timing line ("control not back yet"), small rooms, and doors to other scenes and the church.

Without GK2 Mod Framework (move `GK2.Framework.dll` and the `GK2.Framework` folder out of `BepInEx\plugins`, game
closed):

10. **The new paging** (`SettingsRows.PlanPages`): 12 rows a page like the game's own; only shown rows count;
    the fewest pages; a section continues on the next page ("(more)") only when keeping it whole would cost a page;
    at least two rows on each side of a cut. Expected with the defaults: 3 pages (Keys + first 4 of Behaviour |
    Behaviour (more) + Donkey | Cart + Sound); more with Custom colours on, fewer again when they're off. Checked
    only in an offline copy of the planner. With "Baby donkeys come indoors" (0.18.0), page 2 has 8 rows (10 with
    Custom colours), so still 3 pages. The 0.11 regroup (Keys, Mount, Colours, Effect, Behaviour, Cart, Sound; the
    Colours section's two heading rows count as rows) changes the cut points: look at the pages again without the
    framework, nothing was re-planned. (The Effect section is gone since 2026-10-25, which moves them again.)
11. **Speed labels fit** the game's narrow value field ("Fastest (x2.5 walking speed)"); if they're cut off,
    shorten them for that window only.
12. **The dependency check** (2026-10-14, `docs/dependency-check.md` §"Testing it"): the three tampered-manifest
    starts (core stop with the mod-removed load and the force switch, features frozen, dev tools locked), and the
    plain start on the real manifest (nothing logged, "Compatible"). **Passed 2026-10-14**, all six starts; one
    finding (the chest left standing blocks its cart, under Undecided).
- **Switching mounts, the rest** (docs/mount-switching-performance.md; the panel's picks seen clean 2026-10-25 15:00:
  click frames 9 to 13 ms, framings from disk, the world's switch in three frames):
  - the 2.5 ms in a sound rig's tick every few frames: the next log's SndResolve / SndEmit / SndSurface say where;
  - hear the clips now kept compressed: the dragon's take-off, flaps, glide and landing, and a looping sound;
  - F11 Sounds group again (its embedded-.wav check now waits for the queue);
  - the panel-close trace: no PickSave in its first frame (written half a second later);
  - the 55 ms frame at game load when the companion's mount spawns (Prepare 11.6, the session's first web request
    10 ms);
  - waiting on the above: trimmed sheet cells, non-blocking read-backs (lower priority since round 1).
- **Babies of the ridden mount through a door** (fixed 2026-10-24, the user: Larry's babies stayed in the house when
  he was ridden out): ride Larry with his babies out of the house and back in; they come along each time (the log:
  "[indoors] N foal(s) came through the door with the mount he rides").
- **Skins built on their default, by eye** (built 2026-10-24, docs/skin-layering-plan.md; F11 green): no shipped
  mount has a second skin yet, so only the self-tests' temp packs have worn one. Make a variant of the dragon with a
  few repainted frames (and one with `layer = over`), wear it, check the Mounts tab's "built on" line and that a
  save from the tab writes only its own lines.
- **The Mounts panel with a gamepad** (built 2026-10-21): never tried with a real controller.
- **The foundation build of 2026-10-20 night** (docs/mounts-foundation-2.md 8; API 0.35.0, Saddle Up 0.12.0):
  the **Mounts panel** (Esc, Mods, Saddle Up, the Mount section's Mounts button; or set the Mounts panel key):
  the six mounts listed, the chosen one drawn with its description and lines, its Skin and colour rows
  under it (the Effect rows are gone since 2026-10-25); pick the dragon: the picture follows and the rows change; Done keeps, Cancel after switching puts
  the first mount back; the Mods menu has no Mount, Skin, Effect (nor its toggles) or colour rows any more, and
  the Colours and Effect sections each say where they went; the Mounts button while the panel is open brings it
  forward with the menus closed, the key closes it; Larry's portrait (if its pack names one) under its name; the
  description lines one line each, not spilling past the rows column (else: Ellipsis, or a shorter WrapAt). The **F11 set**: the five new scenarios
  (tuning ownership, ids, format, the sheet through a hitch and sleep, the settings rows' panel checks) and
  everything under the new rules; the mount-pack scenario now expects the mount to go with its withdrawn skin.
  A **mount's stride**: the dragon's legs at its speed look the same as before (nothing sets the key yet). A
  **sleeping mount's sheet** freed: ride far from a standing dragon (past 35 units), the log says its sheet is
  "unloaded (no donkey wears it)", and it wears the dragon again when you come back; unhitch a dragon next to
  you: no flash of the plain donkey. The **pinned speed row**: a mount that sets SpeedMultiplier in its file leaves
  the Speed rows out of the Mods menu for it (none of ours does; the self-test covers it). **Esc with the panel
  open**: the pause menu opens under the centred panel (the look bar sat at the bottom); if it covers the pause
  menu's buttons, close the panel on the pause menu opening. **Paging** (more than ten mounts: register temp
  mounts from the F11 Mounts tab): Up and Down page without a log line. **Larry at game-ready**: the log's
  "named game frame(s) are there" line, not "set aside" (an unannounced warning that would fail four scenarios).
  **A stale loose copy** of a Saddle Up pack under `BepInEx\plugins` (rat, snail, worm, dragon, gerry from when
  the API shipped them) would log "replaces the one from" at start: delete it.
- **The panel's first row group is headed "Mount"** over a lone Skin row (the Skin row's section); "Skin" would
  read better. Cosmetic; judge in game.
- **`IsAbilityOwner` is a substring match** (`.ability.` anywhere in the owner): a plugin GUID containing it would
  have its instance values neither saved nor restored. Far-fetched; a stricter shape (`<guid>.ability.<mount>` with
  `<guid>` a loaded plugin) when an ability owner is ever logged for one.
- **A reloaded embedded skin keeps its sources** (2026-10-20 night, docs/mounts-foundation-2.md 7): F11 Mounts
  tab on the dragon, "Reload from the file" twice; the save path under the rows stays the repo's
  `src/SaddleUp/assets/mounts/saddleup.dragon/skins/default/skin.cfg` (since 2026-10-26 the dragon is an external
  pack: through the link, `packs/GK2SaddleUpDragonsMountPack/gk2mounts/saddleup-dragon.dragon/skins/default/skin.cfg`; the mount's
  rows its `mount.cfg` two folders up) and a slider change still saves (before: "no file" after the first reload).
- **Flying for players** (switched on 2026-10-25, API 0.38.0; docs/flying.md): the hand tests of step 2 (cross
  water and come back; over a fence and a building; off a cliff and land below; a refused landing over water holds
  and says why; a save in the air; H in the air lands first; a door while flying), the sections marked "not seen in
  game" (the jump against things, the floor risen to, jump and fly on one key, the platformer jump, climbing and
  diving shown), the open "through the ground on the high rock table" (nothing built; the fall guard catches it),
  Saddle Up's four key rows (Jump, Fly, Climb, Descend) in the Mods menu and the Settings window (a lone modifier
  can't be set in the latter: expected), the dragon's card says "Flies", a player's log holds event `[flight]` lines
  only (no `[flight-probe]`, no `GK2-jumps` files without the dev marker), and the first take-off's walk-grid scan
  time in the log.

- **One panel check failed once on the Workshop build** (F11 on the 0.41.1 release DLLs from the Steam item,
  2026-10-30: 1314 passed, 1 failed, the 2 warnings the fixture scenarios that cannot run on a release build):
  "settings: the Mounts panel ...: donkey, which pulls the cart: Drive the cart and the Cart colours are back",
  checked two frames after the picture switched from the dragon to the donkey, on the path where the donkey's
  kept skin (Armored) is not installed (the Donkey Skins pack was the 1.0.0 Workshop item): the log has
  "no skin 'donkey/saddleup-donkey-skins.armored' is installed" right before the FAIL, and the panel shot one
  second later (`GK2-panel-shots\journal-donkey.png`) shows Drive the cart and the cart in the picture, so the end
  state is right and the failure is the moment of the check. The same code passed on the dev build at 12:54
  (1355/0) with Armored installed. To pin down on a dev build: a run with the Donkey Skins pack aside and a kept
  Armored choice, with the frames of `BuildRight` and the colour groups logged around the switch; then either the
  check waits for the rebuild or the panel rebuilds its colour groups with the look.

- **Mounts left in the world** (2026-11-05 night, Saddle Up's "Leave your mounts in the world", off by default, and
  "Send your other mounts home"; docs/leave-mounts.md): F11's three "mounts left in the world" scenarios (two in "API, side
  file, carts, colours", one in "Flying") and the integration row check, then the hand list in docs/leave-mounts.md section 5 with the
  option on: another mount chosen while riding (the one ridden stays with its babies, a step aside), chosen back (the
  same one comes), the cart left and fetched, a save and load, the journal reaching a left one, the option off, E on a
  left one, the send-home button.

- **Doors to another scene, the rest** (0.18.0 / API 0.46.0, built 2026-12-19, docs/scene-doors.md; the door scenarios
  green in the full run of 2026-12-19 03:41, 2668 passed, 0 failed): the two map scenarios were skipped (the test save
  has no quiet map point in another visited scene), so **map travel to another scene, riding, and other scene to
  other scene are not yet seen**, though the 0.18.0 notes name map travel. By hand (scene-doors.md section 6): the
  parked spot at a door looked at, quitting to the menu mid-crossing (`"left the game"`, no warning), and foals set to
  follow on foot going through a cross-scene door with the keeper when the ride ends there.

## Undecided

- **Mounts left in the world: the choices taken for the first build** (2026-11-05; docs/leave-mounts.md section 3):
  off by default; a left mount ridden by hand (E) doesn't become the chosen one; turning the option off sends the
  mounts left home (the user's call, 2026-11-05 afternoon; one ridden by hand once he is off it, a load with it off too); a left one keeps the skin it was left in until chosen again; a choice in the air waits for the
  landing; a load never sends the mount out home. Each is the user's to change.

- **The settings picture at night is blue-lit** (found 2026-10-19 by the colours self-test: the worm's outline 36141C
  read back as 1E0A1C, red and green halved, blue kept). PreviewStage.cs says its own point light makes it "lit the
  same in the main menu and at night"; the scene's ambient or sun reaches it anyway. Decide: keep (the picture
  follows the game's light, like the look bar over the game) or shield the stage (its own ambient, or an unlit
  material). Probe first: read the picture's pixels by day and at night at the same spot.
- **Changed defaults never reach existing players** (docs/compatibility.md section 3): BepInEx writes every key
  with its value, so a player who never touched a key keeps the old default when the mod's default moves. The
  mechanism on the table: a version stamp in the cfg plus the released defaults per version
  (`tests/fixtures/released/<version>/defaults.cfg`), moving a key whose file value equals the old default to the
  new one, one log line each, once. Not needed for 0.10.0 (no default a 0.9.1 player holds changed); decide before
  the first release that changes one.
- **Rebinding in the Mods menu may fire the key's action:** e.g. setting Ride to G might also bring the cart. The
  API's key actions pause only during the game window's own capture (`SettingsRows.CapturingKey`), not the
  framework's. If it happens, extend the pause to the Mods menu's capture.
- **Version numbers:** GK2 Donkey API's plugin version is still 0.1.0 while its API is 0.17.0; the Mods list shows
  0.1.0. Align them before release (and decide whether Saddle Up's dependency should then name a minimum version).
- **The game's Settings window has no text row:** the donkey's name can't be edited there (only in the cfg or in
  the Mods menu).
- **Mount sounds system** ([mount-sounds-design.md](mount-sounds-design.md), [mount-sounds.md](mount-sounds.md)):
  **phase 1 built and F11-green 2026-10-24** (the probe, a Sounds.Rig per instance, packs' own files with [Sounds] /
  [Mount.Sounds], the API); **phase 2 built 2026-10-24** (the flying and jumping events; the embedded-pack route
  proved with the API's own test pack: .ogg via the cache file, .wav in place, a loop, a reload; F11 2026-10-24 green);
  **phase 3 built 2026-10-24** (the herd's calls and the babies' answers, [Sounds.Baby], Saddle Up's row; F11 pending). Open: the
  built-in skins' own sound files (the user's), the by-ear checks. Done before: phase 3 (a standing herd's calls, the babies' answers, [Sounds.Baby]), the built-in
  skins' own sound files (none yet: the dragon's roar and the rat's squeak are the user's picks or recordings; the
  game's donkey_default_* lines are free by id), a Saddle Up row for StandingSounds, the by-ear check of the probe
  tone (3D, the Sounds slider, the pause).
- **Foal sounds:** investigated, nothing built ([foal-sounds.md](foal-sounds.md)). Waiting on the audition
  (`C:\ClaudeCodeTemp\GK2-foal-sound-audition\`): the pitch, whether a filter is worth it, which calls.
- **The game's sounds:** all 6,393 clips extracted 2026-10-04 ([game-sounds.md](game-sounds.md)); a 66-clip donkey
  shortlist waits for the user to listen (talking-donkey lines, footsteps by ground, cart loops, bells).
- **Showcase video** ([showcase-video.md](showcase-video.md), revised 2026-10-04): shot list updated, automation
  planned (a dev "director" plugin for each shot's setup, OBS and ffmpeg scripts), nothing built. To decide:
  landscape or vertical, music or game audio, Saddle Up only or the API too. Shot 7 waits for the door fix (9n).
- **Getting-on, getting-off and hitching sounds (built 2026-10-05, the user's picks):**
  - Each style has its own (keys `Mount*`, `Dismount*`, `Hitch*`): the donkey alone `donkey_lips#1` on getting on
    and `donkey_lips#2` on getting off; with the cart `ladder_climb_start` and `ladder_climb_finish`.
  - Hitching plays `equip_tool`.
  - No getting-off sound at doors, scene changes, failed re-summons or style changes.
  - A sound id `id#n` plays only clip n (`MountSounds.PlayClip`: only that sample is enabled for the play call).
  - Rows and previews are on the Sounds tab. To hear in game.
- **The cargo thump when loading on foot (found 2026-10-05, fixed, to test):** loading a standing cart with E made no
  sound. `MountSounds.CargoLanded` asked only for the ridden cart (style and position). It now plays for the bound
  instance (`Mount.Current`: the ridden cart, or the standing cart being loaded), at that cart, with its settings.
  Test: load on foot, and the thump plays at the cart; pickups while driving still thump.
- **Label over the wrong donkey (found 2026-10-05, fixed, to test):** walking up to Saddle Up's donkey showed
  "[E] Ride RSK" (its name, right) over a panel-spawned donkey (wrong place). `Instance.HintPoint` cached the view's
  `BubblePoint` and never let go. When the view was parked in the view pool (Tiers) and handed to another donkey, the
  cache still pointed into it. Now cleared when a view is parked, and only used while it is inside this donkey's
  current view (`IsChildOf`). Test: with several standing donkeys (some far enough to be parked and woken), every
  "[E] Ride" sits over its own donkey.
- **Showcase director, time and weather** (built 2026-10-05, [showcase-video.md](showcase-video.md)): Shift+F9 window,
  untested. Check: the presets change the light and the HUD wheel; the real time stays (the label); back to the real
  time; the weather list (`[director] N weather states: …`), holding one, back to normal.
- **Zombies on the cart** ([zombies-on-cart.md](zombies-on-cart.md), investigated 2026-10-04): possible with
  changes listed in the doc. Decided: two at once, fully tunable like every item, setting on by default. Key catch:
  the inventory add copies a zombie's organs and gear away from it, so every add needs a relink. Second-round audit
  done; the build plan (§6) waits for approval. Found on the way, in the current build: in Ride style (or with a
  full cart), E on a working zombie pulls it off its job and lays it on the ground (§5 finding 4). Zombies are now unlocked in the user's save, so the old zombie tests can run.
- **More than two items on the cart** ([cart-capacity.md](cart-capacity.md), investigated and built 2026-10-10, API
  0.28.0): `CartSlots` (2 / 4 / 6 in Saddle Up's "Cart capacity"), the packer in layers of two, the door re-add and
  the chest restore fixed, self-tested. **Six aboard seen in game by the user 2026-10-14.** The listed checks were: four crates, four logs, two bodies and two logs, four
  zombies (the lantern pole, the rider), the two-item pictures unchanged, a door and a save with four aboard. Then
  the shipped default is 6 (decided 2026-10-13; 2 before) and whether the Carrier perk should count (option B, not built).
- **Tuning stacks by hand** ([cargo-layout-layers.md](cargo-layout-layers.md), investigated 2026-10-10): a pair entry
  holds one relation (beside or on top), so six logs need both. Recommended: both relations per pair as the unit
  of tuning, support-aware placement, relation blocks and an isolate button on the panel, the sheet picturing
  each pair twice. Steps 1-4 built 2026-10-10 (file v2 and migration, packer from relations, the sheet's second picture per pair, the panel's relation rows with Isolate). To check in game: the sheet (two-item pictures unchanged), six logs, four crates, three logs, a crate over a log and a slab; then calibrate the on-top relations.
- **A hitched cart takes the donkey's colours** (seen 2026-10-14 during the dependency-check test): a cart spawned
  from the Instances tab (the game's plain art) hitched to the Saddle Up donkey shows that donkey's paint and wheels,
  because cart colour keys travel with the cart and a plain cart carries none, so the donkey's own cart keys stay
  (docs/instances.md "Settings per instance"). The user does not want that: a game can have many spawned carts, each
  should keep its own look when hitched. To decide and build: a free cart's look is its own (a plain cart brings
  "game default" keys that replace the donkey's cart keys on hitch, or the donkey's cart keys only ever apply to the
  cart it was summoned with), and what Saddle Up's Paint/Wheels settings then mean for a foreign cart. **Built
  2026-10-14:** the companion applies its cart look to its own cart only; a hitched foreign cart keeps its look and
  stays its own when left (`MountCompanion.foreignCart`, kept in the donkey's data). **Seen in game 2026-10-14.**
  **Bug found the same evening** (the director's status said "no cart" after E hitched the companion's own parked
  cart and H left it again): `MountInstance.Hitch` raised the old cart's `InstanceRemoved` (the companion's
  `OnRemoved` nulls `Cart`) before `Hitched`, so `OnHitched` saw `c != Cart` and marked the own cart foreign; the
  next unhitch then left it without the key and the next G would have spawned a second cart. The G path
  (`BringCart` → `Mounts.Hitch`) had the same order. Fixed: `Hitched` first, then `InstanceRemoved`
  (`MountRegistry.Unregister(i, raiseRemoved: false)`), checked by the cargo self-test. **To see in game:** H while
  driving, then G: the same cart comes back (one cart in the Instances list, the Paint setting still applied). A
  save made while the donkey's data said "foreign" for its own cart heals at the next unhitch (the flag is cleared
  there) or hitch of its own cart.
- **A chest left standing blocks its cart** (seen 2026-10-14, round 4 of the dependency-check test): with the chest
  feature frozen (or forced off) the chest stays where the save holds it, which is the cart body's spot, so the keeper
  cannot reach the cart's seat ("hitching refused: his body hits Obstacle") and nothing can lift the chest. No item
  at risk; the cart is unusable until a re-audited build (Move Building can move the chest). Suggested: when a load
  leaves a chest standing at its cart (`Persistence.ReclaimChest` false with the chest within the cart), place the
  restored free cart one step behind the chest (the chest's set-down offset); the cart is the mod's temp object,
  nothing saved moves. Same for the forced run. **Built 2026-10-14** (`Persistence.ClearCartOfChest`: the game's
  drop-spot search one cart length ahead of the chest, in the loaded scene only). **Seen in game 2026-10-14.**
- **A town battle while mounted** (seen 2026-10-14, game 1.010): the quest's talk starts the pre-fight, which puts the
  keeper into his armour view (`PlayerController.SetArmorView`) with his state machine still free, so the ride went on
  and the keeper showed as a blue shape (the armour animator layers have no frame for the rider pose). Investigated in
  full: [mounted-combat.md](mounted-combat.md) (the fight flow, the attack states, the focus stance, the frames, the
  hit box and arrows, where the mount collides). The first answer (armour ends the ride) was replaced the same day by
  mounted combat step 1, below.
- **Mounted combat** (wanted 2026-10-14: attack while mounted, sword and bow; the focus stance's strafing and its
  halved speed noted). **Step 1 built 2026-10-14, not yet seen in game** ([mounted-combat.md](mounted-combat.md) §8):
  the armour view rides with the Walk/Idle frames, the attack states and `ByAttack` no longer end the ride, the focus
  stance is a side-facing strafe (the donkey slides when the keeper backs away), the weapons are held at ground level
  under the lifted seat, the cart is refused in armour. **Morning 2026-10-14:** the deeper investigation (§9: aim
  paths, reversed walk, enemies/physics/death/fight end, sounds and parts) corrected two claims (the pre-fight
  teleport is the quest script's own node; the donkey comes along at a win, stays only after a death), found and
  fixed three things (weapon hold lost during swings, armoured arm drifting off its weapon, idle-freeze speed during
  an attack) and built step 2 (reversed donkey walk + hoof sounds in reverse). First in-game test 10:01: blue shape
  while idle in armour (pose not re-applied when the armour goes on mid-ride) and the cart riding into the arena
  (refusal inconsistent across paths): both fixed, §9.6; the blue shape's real cause (the static pose accessor the
  prefix reads) found by probe and fixed, §9.7. Five fight self-tests (§9.8) found and fixed the fifth cart path.
  Seen in game 2026-10-14 11:01: cart left at the talk, armoured rider, swings/arrows, strafe with the reversed
  donkey walk (confirmed in the log), fight end ridden through, barricade dismount, death (ByDeath dismount, donkey
  stays in the arena). All of §8 seen. The cart-at-the-talk bubble was dropped on the user's word (the cart simply
  stays outside; whether it comes along is decided later). **Afternoon:** §10 (measurements, the art from the atlas,
  the composite `docs/img/mounted-combat-rider-on-donkey.png`); built: Idle pose in armour with the bob, up/down
  facing during attacks and focus in armour (the game's own aiming), side-flip hysteresis. The back view settled 13:25 (side-saddle: legs
  hidden, seat +5 px, `BackSeatExtraPx`), the user: "beautiful". The arrow's origin fixed 14:12 (§10.6: it
  leaves the drawn bow and flies level; the enemies' hit capsules measured 0.04..1.44, both heights inside); the focus
  speed is a setting (`FocusSpeed`, default 0.5, §10.7). **Seen in game 14:30**, the user: "looks good now"; the log
  confirms the arrow from the drawn bow (y 4.60 = 4.38 + 0.22), the reversed walk and the back view, no warnings.
  Committed. **Left to decide:** the shipped `BackSeatExtraPx` (the user rode with 0 in Ride, the default is 5), and
  whether the cart ever comes along into a fight (parked: it stays outside).
- **Over skins registered from code have no erase colour and no base recolour yet** (2026-10-19 evening): the pack
  format got `erase = FF00FF` and `[Base.<Region>]` (docs/skins.md), used by Hellfire; a mod's `MountSkinDef` with
  `Over` can't say either. Add `Erase` and `BaseRegions` to `MountSkinDef` when a mod asks, with the same meaning.
- **Sprite tools** (investigated 2026-10-19, docs/sprite-tools.md): after 14 Hellfire rounds, move shape work from
  recipes to painted overlay packs (`layer = over`, reload in game). To decide: the editor (Aseprite ~$20 or free
  Pixelorama), whether to build an "erase here" colour for overlays (the tail removal), and whether Hellfire moves
  to overlay plus a small recipe.
- **Effects on skins** (2026-10-25, API 0.37.0): how a skin consumes a registered effect. The API keeps the
  registration and the particle engine (`Mounts.Effects`, `MountEffectDef`, docs/api.md "Effects"); everything that
  picked or showed an effect is gone (the instance keys, `MountDef` / `MountSkinDef.Effect`, `EffectRows`, the
  `[Effects]` section, Saddle Up's Effect section, the pack keys). The user: "The ability would be available from the
  api and then we will consume it from the skin consumer", and of the skin hook: "Remove it and we'll think about how
  to implement properly". Until then nothing shows Hellfire (Saddle Up still registers it); only the self-tests light
  it, through a test hook.
- **Translations, step 1 BUILT 2026-10-31** (localization.md section 7): the English templates are in `src/*/Languages/`
  (synced 2026-10-31 22:53 from the second dev start: Saddle Up 142 lines, the API 61; deployed beside the DLLs). The
  Translations group's first F11 23:08: 37/0/0. The long-text rule built since (OwnButton labels shrink to 80% before
  the "...", checked by the windows scenario). **TESTED 2026-10-31 23:31** (Translations 74/0/0, localization.md
  section 7): German read back, all 11 languages' fonts right (the font fix was needed), no text likely to overflow.
- **French translation BUILT 2026-11-01** (Saddle Up, the API and the three packs' `fr.csv`; deployed): the user's look
  in the game (Settings > Language > Français): the options window, the journal, the colours window, bubbles, prompts,
  the packs' names. The versions that ship it are the user's (all five plugins now).
- **Every game language BUILT 2026-11-01** (localization.md section 10; deployed): de, es, pt-br, ru, pl, tr, ja, zh_cn,
  ko besides fr, all five plugins. **Open:** the Translations group's Fonts check of our characters (zh_cn uses 22 and ko
  13 the game's own text never does: boxes if the fonts are cut); native speakers' reading (section 10 lists the agents'
  doubts); the versions that ship them.
- **Review rounds 2026-11-01** (localization.md section 11; deployed 2026-11-01, all five plugins): every language
  proofread until two rounds in a row changed nothing (German once more after its harness word); the code review's 18
  findings fixed, then its second round's 14, its third's 19 with a change of method (an encoding is the file's) and
  its fourth's 12, its fifth's 6, its sixth's 15, its seventh's 9, its eighth's 7, its ninth's 12, its tenth's 6 and its eleventh's 10 (the last: the user ended the rounds there); the mod now repairs nothing (code pages, garbled letters, a key by
  its English, a text across its separator: OFF, four switches); the rule: never a text that isn't in the file; the
  catalogue 63 to 231 cases; the sweep, the edited lines (with the blast: no other key lost), the headers and the game-table corpus (some 123,000 reads), 0 wrong; all passing offline; the Layout scenario
  now measures every description-box text, the Defaults question and every mount's colours window. The first F11
  Translations run (the user's, 2026-11-01: 350 passed, 10 failed, 14 warnings) is fixed (localization.md section 11,
  "The fonts"); the third run (17:12): 362 passed, 0 failed (the files scenario, the Keeper's bubble measured in
  every language, the Fonts check for zh_cn and ko), 3 warnings. The 3 were the measurement's (the label takes one line; a CJK line is taller than the 12-high label, which draws over
  its edges): TextRoom judges a label that doesn't clip by its lines. The fourth run (17:42): 362 passed, 0 failed, 0
  warnings; the prompt's label Overflow with no mask in every language, as measured;
  Saddle Up's `en.csv` written by the next dev start (the chest keys' English); no further code-review round (the user ended them after the eleventh; its known limits are in localization.md section 9).
  **Decisions (the user's), four switches, all off, each with its cost measured in localization.md section 11:**
  `ReadCodePages` (Excel's plain "CSV", MS-DOS, Macintosh files read: wrong texts in mixed and rare-sign corners, or 15 to
  47% of a correct file's lines lost in the safe variant), `RepairGarbled` ("Ã©" repaired: a wrong letter after a literal
  \n, garbled Polish capitals), `RescueByEnglish` (a mistyped key found by its English: a line of a multi-line text taken
  for a row), `JoinSeparator` (a text split by its unquoted comma joined back: a stale line joined to a reference column).
  Also limits: transliteration ("Czesc"), a file copied from another language, a column sorted alone, garbled text the mod
  doesn't see (shown as written).
- **Translator mistakes BUILT and TESTED 2026-11-01** (localization.md section 9): 63 cases pass offline
  (`tests/TranslationScan`) and in the game (the Translations group 01:30: 162/0/0, the catalogue in a 34 ms frame).
  French SEEN by the user 2026-11-01 (the Mount Journal in French, everything fitting; the log: all five fr.csv read whole,
  147/144/6/2/3 lines, no warning, read ahead one mod a frame). Open decisions: key names
  (D8) and the GK2 Mod Framework's entry.
- **Translations: CSV only since 2026-11-01** (the user: "less to maintain"): built, deployed, the 15 `en.txt`
  deleted (repository, game plugin folders, the dev dumps); the repository's `en.csv` converted from the `en.txt`,
  confirmed by the dev start of 2026-11-01 01:29 (`l10n-sync.py --check`: all 5 the same).
- **Translations, steps 2 and 3 BUILT 2026-11-01** (the user: "lets do a lot so we get this translation finished and
  ready"; localization.md section 8): the keeper's bubbles (71 sentences, 6 templates; `MountResult.Reason` stays
  English), the 8 prompts on foot, the crossroads notice, the mounts' and skins' names, descriptions and abilities by
  their owner (the packs' own `Languages/`). Built, deployed, scans green (Cecil, ApiSurface, NoLinq, layering, the
  new literal check). **Open:**
  - **TESTED 2026-11-01 00:13** (Translations 98/0/0); the templates synced (`packs/*/Languages/` new, each pack's
    CHANGELOG has it under Unreleased, deployed); the 8 never-drawn skin descriptions trimmed by hand to match the
    fixed code, confirmed by the dev start of 2026-11-01 00:28 (`l10n-sync.py --check`: all 10 the same);
  - the versions that ship the Languages folders (the API, Saddle Up, the three packs): the user's.
  - The bubble's coordinates and "1 items" (found 2026-10-31) are done with it: the four rewordings, each in CHANGELOG
    "For players" to undo on its own.
- **Text written but never shown** (found 2026-10-31): the descriptions of the journal's and colours window's rows
  (Saddle Up 20, the API 6: only the options window draws descriptions; they are cfg comments), the picture row's
  "Your mount", and the journal entry's `Lines` ("Pulls the cart", "Speed: ...", `[Stats]` lines; only self-tests
  read them). Proposal: keep the descriptions (the cfg's comments) and "Your mount" but leave them out of the
  translation files; take `Lines`/`Extra` and their self-test checks out the next time the journal is worked on.
  Not changed.

## Deferred

- **Content from many mods, what is left** (docs/multi-mod-loading.md section 10, 2026-10-26): D3 (1.0 when the
  mounts switch opens), D5 (the author stamp), D7 (how the mounts ship); `for_canvas` in skin.cfg for a skin pack of a
  mount whose canvas changed; a version-rule loser brought back when the winner is withdrawn (now: at the next start);
  pruning the sound cache and `framings.txt`; `PackStamp` only with the auto-reload on; mod data back to the cart at an
  unhitch; forgetting a dormant record outside the dev tab.
- **The doorstep bug:** found and fixed 2026-10-03 (see 9a above). The donkey is still parked on the doorstep after
  "Dismounted (indoors)". That's harmless now it no longer blocks the way, but it could be parked a little off the
  door if it looks odd.
- **"Take from cart" and the several-items perk:** load-on-foot is built (API 0.12.0) but not tested in game. The
  zone outlines draw only while the dev panel shows (`InstanceControls.MeasureZones`), so players never see them.
- **Preset colours are first guesses:** judge them in game (Coat, Harness, Paint, Lantern light presets).
- **No offline test for the game's Settings-window row names:** the native pages rely on the game's row and
  component names, guarded only at run time (a failure logs once and leaves the settings in the cfg).
- **Cargo review strip** ([cargo-review.md](cargo-review.md)), built 2026-10-14 22:25, dev build deployed, offline test
  12/12 (PackerScan `--review`, in the release scans). **To see in game:** mark three loads ok, restart, they are still
  ok and the strip opens where it stopped; tune a contact one of them uses, it flips to re-check and Next to re-check
  reaches it; undo, it flips back; mark one wrong with a tag, Next wrong finds it; the keys step and mark and do
  nothing while the note field has the focus; the file's diff shows only the lines touched. **Then the dist must be
  rebuilt** (the Dev folder ships in the DLL): check-dist, the scans, the self-tests.
- **`dist/` at release:** API rebuilt 2026-10-14 18:41 (the hitch event order fix and the rewritten isolate self-test checks; 24 scans green; Saddle Up 0.9.0 of 16:59 unchanged, now named GK2 Saddle Up without the mark; 24 offline scans green, check-dist
  identical manifest, 692 entries) ([release-checklist.md](release-checklist.md)); the QOL repo's dist is current (03:02).
  Rebuild again after any change. The player rehearsal (checklist §5) has not been run on this dist.
- **The herd test mod** (`examples/GK2DonkeyHerd`) still polls its own keys and clears its tuning in `OnDestroy`;
  it could use the API's key actions instead.
- **Earlier showcase tests:** zombie, scene-door and save-while-mounted tests, and the persistence check J8
  ([persistence-tests.md](persistence-tests.md)).
