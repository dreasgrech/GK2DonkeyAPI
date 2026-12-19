# Release checklist

What to do before `dist/` goes public, in order. Written 2026-10-13 from the first release audit; keep it current.

## 1. The code

- Every warning in the game's log is fixed (`BepInEx\LogOutput.log` of the last session: no `[Warning` or `[Error`
  lines from our plugins).
- Nothing a player has on disk from a released version is lost: `docs/compatibility.md` (the four stores and the
  rules per store). The self-test "upgrade: a released version's player files are all read" (the API's files) and the
  integration tests' "upgrade: Saddle Up's cfg as every released version wrote it ..." (since 2026-10-27,
  `tools/GK2DonkeyAPI.IntegrationTests`, deployed for the run with `-p:Deploy=true`) are green against every
  folder in `tests/fixtures/released/`, and any `MovedKey` a released layout needs is still in place. (Pre-release
  migration code was removed 2026-10-13; compatibility code is for released data only.)
- `Plugin.Version` is the mod's one version (the plugin's and `Mounts.ApiVersion`, which reads it); bump it with every
  API change. Saddle Up has its own version and asks for the API twice (`NeedsApi` and the `BepInDependency` minimum in
  `src/SaddleUp/Plugin.cs`, kept equal), raised to the API version of the newest member it calls (an older API then
  says "too old" instead of a page failing on a missing method). A member called before its API is released may sit in
  a call kept out of line that catches `MissingMethodException`, but only until that release's bump, when the minimum
  guarantees the method (0.16.0 raised it to 0.44.0 and dropped three: `ToneRows`, `RegionRows`, `LeaveMountsRow`).
  And `tests/ApiSurface` is green (its snapshot is the public API).
- The audited game: the build embeds the dependency manifest against the installed game (`docs/dependency-check.md`;
  no pin to move). After any update `tests/GameDiff` and `DepManifest verify` give the audit its reading list, and
  `tools/game-asset-diff.py` the art and data the update changed, its donkey's-art line included (the audit notes are
  `docs/game-update-*.md`; a changed donkey frame: `docs/skins-design.md` section 11); `tools/ui-sounds-scan.py` that the window, button and tab sounds our windows play are still the game's (`UiSounds.cs`); `tests/CecilScan-DonkeyAPI` must report the manifest identical and every
  class sorted in `src/GK2DonkeyAPI/game-code.txt`.
- The dev tools cannot reach a player by accident: the `[Debug]` keys exist only with the dev tools unlocked
  (`DevTools.cs`: the sources on this machine, or the marker file `BepInEx\config\dreas.gk2.dev`); a player's cfg
  has no `[Debug]` section at all. Unlocked, `Debug.TuningWindow` is off by default and is the only way in;
  nothing else in `Dev/` runs without it (`TuningWindow.Showing()` gates the panel, the zone outlines, the probes;
  F5 and the F11 hide key need the switch too). Checked 2026-10-13: the 31 references from shipped code into
  `Dev/` (11 files) are all passive with the panel off (`CargoSheet.Running` false, `Abort` no-ops, the probe
  overrides null, `ScriptDump.ForceBodyRollUntilFrame` -1, `SelfTest.PollStart` waits for a panel request); the
  `GK2-*-facts.txt` files are written by panel buttons only.
- The first start writes the cfg once (`Plugin.Load` switches `SaveOnConfigSet` off while binding), not once per
  key.
- **The mounts, skins and effects are on for players** since 0.12.0 (0.10.0 shipped them off by the dev key
  `Debug.MountsPreview`, removed 2026-10-27): which mounts a player has is which packs they installed. The release
  rehearsal runs with and without the pack zips.

## 2. The offline checks (no game launch)

`bash tools/release-scans.sh` (after the release build of section 3: the manifest check reads its DLL) runs them
all and lists each as ok or FAIL, exit 1 on any failure, the output in `release/logs/release-scans.log`: the dependency
manifest verified against the installed game (`tools/DepManifest`), `check-dist.py`, the layering scan
(`tools/layering-scan.py --dist`, since 2026-10-27: no name of Saddle Up or its packs in `src/GK2DonkeyAPI`, Dev
included, or in the API DLL's strings, and no pack's name in `src/SaddleUp`), and in `tests/`
`CecilScan-DonkeyAPI`, `ApiSurface`, `DefaultsScan`, `SkinsScan`, `FrameworkScan`, `NoLinqScan`, `PackerScan` (plain,
`--shapes`, `--real --thorough`, `--review`, `--review-check`; the last lists the review's oks to look at again in
game), and the translations. Their tools are the window library's since 2026-11-17 (`lib/GK2DreasUI`: they serve
every mod that carries the windows; `tools/l10n.json` here names this repository's plugins and says their English
comes from the game): `lib/GK2DreasUI/tests/TranslationScan` (the translator mistake catalogue and every shipped
`Languages/*.csv` read as the game reads it and saved every wrong way, no warning allowed),
`lib/GK2DreasUI/tests/l10n-sync-merge-test.py` (the sync tool's writing, on scratch files),
`lib/GK2DreasUI/tests/l10n-write-test.py` (the translation writer's checks, on scratch files; since 2026-11-17),
`lib/GK2DreasUI/tools/l10n-sync.py --check` (since 2026-10-31: every plugin's `Languages/en.csv` is the English the
last dev start wrote, so start the game once with the dev tools after the last text change; the window's own words
in each file are the library's; every shipped translation's `{0}` matching its English, its counts of translated,
missing and changed lines listed) and this repository's own `tools/l10n-literals.py` (no bubble or prompt said with
a literal in the API's game code, docs/localization.md). After a text change: the dev start, then
`python -I lib/GK2DreasUI/tools/l10n-sync.py`, and commit the `Languages/` folders. All must
end green; `FrameworkScan`
also fails on any `Plugin` method named after a Unity message (a quit-time save once sat in `OnApplicationQuit`; it
is in the `Application.quitting` handler now).

## 3. The release build

The game may be running: a build is fine, only the deploy copy into the game needs it closed, and `dist/` is filled
from `bin/`, not from the game folder.

```
bash tools/release.sh              # all of it, in order, stopping at the first failure (since 2026-10-30):
#   python tools/release-versions.py check   every version line agrees, the editorial pieces exist
#   python tools/release-versions.py items   which DLLs this release raised, which stay released builds
#   bash tools/build-dist.sh                 the release build into dist/, kept DLLs back to their committed bytes
#   bash tools/release-scans.sh              section 2
#   python tools/make-release-zip.py         the raised items' zips and workshop/<Item>/ folders
```

**The release rule** (`release-versions.py items`): a DLL whose source version differs from the one committed in
`dist/` is in this release; one with the same version is a released build, so `build-dist.sh` puts its committed
bytes back and `make-release-zip.py` writes no zip for it. The baseline is the commit: commit `dist/` after the
release build (a rerun then says "nothing to release"), and raise a version to ship any change. A DLL committed in
`dist/` but never published (its version in no committed zip of `release/`) is rebuilt with `bash tools/build-dist.sh
--rebuild <DLL>` and its zip written again with `make-release-zip.py --only <item> --overwrite`, on the user's word
(0.15.0, 2026-11-01: `dist/` was committed mid-pipeline, then the API was fixed); `--rebuild` refuses a published DLL. This replaced
the by-hand `git checkout` of unreleased pack DLLs and the hand-picked `--only` (2026-10-30). No step of a release
lives outside `tools/`.

**`dist/` committed before the zips** (0.17.0, 2026-11-11: `release.sh` then said "nothing to release", and the zips
were first made by hand with `--only`; the user: fix the script, never leave it broken): a DLL whose version is
committed in `dist/`, in no committed release zip, with its release's player note written
(`docs/nexus/<name>-<version>-changelog.md`), is **pending**: in this release. `build-dist.sh` builds it, compares the
build with the committed one by `tools/same-build.py` (every byte but the build identity: the commit stamp of the
informational version, the MVID, the timestamps) and ships the committed bytes when they are the same code; when they
are not (a source changed after the commit) it stops and names `--rebuild`. `make-release-zip.py` zips pending items
like raised ones, and a rerun leaves a zip that holds every file as it is now ("written already") instead of
failing. A held item (Critters 1.0.0: committed, never published, no note) stays **kept**. So `release.sh` runs
whole either way, before or after `dist/` is committed.

`build-dist.sh` builds each with `dotnet build -c Release --no-incremental -p:ForDist=true -p:Deploy=false`, stops on
a failed build or any compiler warning, copies the DLLs into `dist/` and runs `check-dist.py` (build output in
`release/logs/build-dist.log`).

`-p:ForDist=true` leaves out the debug directory (its PDB path would hold this machine's user folder) and the
`GK2DonkeyAPISourceDir` marker (so the DLL reads its embedded `defaults.cfg`, `cargo-layout.cfg` and
`cargo-shapes.cfg`, and the panel has no "Make these the mod defaults" button). `check-dist.py` fails on any baked
path, a `.pdb` reference, the source-folder marker, an API manifest whose members changed or vanished in the
installed game, or a Saddle Up DLL that references a game assembly (it carries no manifest).
`--no-incremental` matters: after a dev build, a `ForDist` build of the unchanged sources reuses the dev output (the
property change doesn't invalidate the compile), and the check then fails on the PDB path (seen 2026-10-13).

`make-release-zip.py` (it runs `release-versions.py check` and `check-dist.py` first) writes
`release/GK2-Saddle-Up-<version>.zip` with `BepInEx/plugins/GK2DonkeyAPI/GK2DonkeyAPI.dll` and
`BepInEx/plugins/GK2SaddleUp/GK2SaddleUp.dll` (a folder per mod; Saddle Up's built-in Larry is a pack inside its DLL),
read back and compared with `dist/`; this zip is the Nexus upload and extracts into the game folder as before (the game's
Mods window lists only Workshop items; `Mods\Code` is the README's local test folder and our rehearsal, not a player
install). Besides it, one zip per external pack (`packs/<Pack>/`, the pack's name after
`GK2SaddleUp` with its words dashed: `GK2-Saddle-Up-Dragons-Mount-Pack-<v>.zip`, `GK2-Saddle-Up-Critters-Mount-Pack-<v>.zip`,
`GK2-Saddle-Up-Donkey-Skin-Pack-<v>.zip`, the version from the pack's
CHANGELOG.md, raised there when the pack changed): each its own Nexus file. There is no bundle of the packs (the user,
2026-10-27: "ill ship individuals").

**The translations** (docs/localization.md): each item carries its plugin's `Languages/` beside the DLL
(`BepInEx/plugins/<Mod>/Languages/`: the English template `en.csv` and every translation that ships, CSV only),
taken from the source folder's `Languages/` in the working tree, so the zip refuses while any of them is uncommitted.
A translation added between releases is a change like any other: `release-versions.py check` notes a kept item whose
`Languages/` differs from its released zip's ("raise its version to ship them"), and the release rule writes no zip
for it until its version is raised. A translator's file is credited in the release notes (README, "Translations"). `--only saddleup` (or a pack's folder name) writes one item's zip: a pack whose
number is public is not rebuilt. **The zips in `release/` are kept in git** (since 2026-10-30, after two public zips
were overwritten and lost while the folder was ignored): commit each new zip with its release; only `release/logs/`
is ignored.

The same run stages each item for the Steam Workshop in `workshop/<Item>/` (not in git; `--no-workshop` skips it):
the zip's content as a folder plus `modinfo.json` (id = the plugin GUID, name, version: the game's Mods window shows
name and version; no zip carries it, nothing reads it in the game folder), `Thumbnail.jpg` (from `media/workshop/<Item>/`, made by
`tools/workshop-thumbnail.py <picture> <Item>` from a square cut of a screenshot: Steam's tiles are square), `_description.bbcode` (from `media/..._Workshop.txt`, Steam's BBCode;
the tool warns while a `{{ }}` placeholder is left, and refuses a text over 8,000 bytes: Steam then fails the whole
upload, docs/mods-window-and-workshop.md section 12) and `_changenote.txt`
(`docs/nexus/<name>-<version>-workshop-changenote.txt`, else the Nexus note; the tool stops without one, the
developer changelog being no player note, and unwraps it: Steam shows every line break). The game's Workshop creator (Shift+F11 in the main menu with
`"workshopCreatorMode": true` in `Mods\workshop.json` in the save data folder) uploads that folder; the uploader
itself skips the three files. One item per zip, the same bytes on both channels; the Saddle Up item carries the API
(bundle, decided 2026-10-30: two items sharing a file path delete it for each other, so the API never ships twice).
The item's image gallery is uploaded by hand on its page (Add/Remove Images), from `media/workshop/<Item>/gallery/`:
full-size cuts made by `tools/workshop-gallery.py` (`media/README.md`, "Steam Workshop gallery"), not the 560-wide
page pictures, which the gallery's viewer blows up.

Afterwards build once more without `ForDist` (and with the game closed) so the DLL in the game is the dev build
again; `bin/` holds whichever was built last.

## 4. The texts

- `dist/README.md`: versions, API version, game build and date.
- `README.md` (the table), `src/GK2DonkeyAPI/README.md` (version line, the install step's log line),
  `src/SaddleUp/README.md` (version line, the key table): the API version and the game build.
- `docs/open-items.md`: what is built but not yet seen in game, so the release notes can say so.
- The translations: the README's Translations still names the files and the plugin GUIDs; a translation that ships
  names its translator in the player notes.

## 5. A first run as a player (this machine)

Since 2026-10-30 there is a second rehearsal, of the Workshop content as a local pack in `Mods\Code` (the game's
own install path, the same files the Workshop delivers): `bash tools/rehearsal.sh stage-pack` / `restore-pack`,
the run and its expected lines in `docs/mods-window-and-workshop.md` section 11.

Rehearse the first start on a clean config, with the game closed. `tools/rehearsal.sh` does the staging (`stage-a`,
`capture-a`, `stage-b <saddleup.cfg>`, `restore`; it refuses while the game runs, and refuses a cfg that would switch
the API off or has numpad keys); `tools/fixture-live.py` makes a fixture's Saddle Up cfg fit to stage (keys L/H/G, a
real skin worn with `--skin`); `tools/log-scenarios.py` lists the scenarios a run of the self-tests left no line
for (the runs are GK2 Mod Test Bench's since 2026-11-17: F4, Run on the suite "GK2 Donkey API"; every "full F11" below
is such a run from then on, docs/self-tests.md). By hand:

1. Move `BepInEx\config\dreas.gk2.donkeyapi.cfg` and `dreas.gk2.saddleup.cfg` aside (they come back afterwards).
   Move the dev tools aside too (a player has none): `plugins\GK2ShowcaseDirector\`, `plugins\GK2PerfRunner\`,
   `plugins\GK2AssetProbe\`, `plugins\GK2DonkeyAPI.IntegrationTests\` (the integration tests, when deployed) and the
   dev marker `BepInEx\config\dreas.gk2.dev`.
2. Extract the release zip into the game folder: its two DLLs replace the dev builds in their folders
   (`BepInEx\plugins\GK2DonkeyAPI\`, `BepInEx\plugins\GK2SaddleUp\`); then each pack's zip: `GK2SaddleUpDragonsMountPack.dll`,
   `GK2SaddleUpCrittersMountPack.dll` and `GK2SaddleUpDonkeySkinPack.dll` replace theirs in `plugins\GK2SaddleUpDragonsMountPack\`,
   `plugins\GK2SaddleUpCrittersMountPack\` and `plugins\GK2SaddleUpDonkeySkinPack\` (the DLL alone since 2026-10-29; the
   1.0.0 zips of 2026-10-28 also carried the pack's README and CHANGELOG, which nothing reads).
3. Start the game, load a save, call the donkey (H), drive the cart (G), load two items, press H (the cart is left
   standing), ride a few steps, press G: the SAME cart comes back with the two items (one cart in the world, its
   paint still on; the hitch event order bug of 2026-10-14 showed here as a second cart), quit.
3b. **Capture the released files** for `tests/fixtures/released/<version>/` (docs/compatibility.md section 4): copy
   the two cfgs BepInEx just wrote (then set every value in the copies to something other than its default, so a
   lost value shows: `python -I tools/fixture-flip.py`), the save's `<save>.gk2donkeyapi.dat` with the parked loaded cart, and `src/GK2DonkeyAPI/defaults.cfg`.
3c. **The upgrade rehearsal**: put the previous release's two cfgs back (a player's: the ones moved aside in step 1
   are fine when the previous release wrote them, else the previous fixture's), with a side file holding a parked
   loaded cart, start the new zip, load: the colours and keys as before, the cart where it stood with its load, the
   log's "Settings: ... carried over" lines and no warning; quit. **Never stage a fixture's API cfg live**: a fixture
   has every value off its default, the API's `[General] Enabled = false` among them, so the API is off in game and
   nothing works (seen 2026-10-29); stage Saddle Up's fixture cfg (its keys are on the numpad: set L/H/G first) with
   the API cfg rehearsal A wrote.
4. `BepInEx\LogOutput.log`: `GK2 Donkey API x.y.z loaded`, `GK2 Saddle Up x.y.z loaded (GK2 Donkey API x.y.z): ride H,
   cart G`, each installed pack's own line (`GK2 Saddle Up: Dragon 1.0.0: 1 skin(s) registered (the mount
   saddleup-dragon.dragon)`, `GK2 Saddle Up: Critters 1.0.0: 3 skin(s) registered (the mounts ...)`, `GK2 Saddle Up:
   Donkey Skins 1.0.0: 2 skin(s) registered for the donkey, and the effect saddleup-donkey-skins.hellfire`; the former
   `Mounts, skins and effects: on.` went with the 0.10.0 gate on 2026-10-27: the mounts are always on, which ones a
   player has is which packs they installed; the Mounts panel lists the donkey, Larry and every installed pack's
   mounts, and the donkey's Skin list Hellfire and Royal Parade with the Donkey Skins pack),
   `Cargo layout: ... embedded`, no `Dev tools unlocked` line, and no `[Warning` or `[Error` from either plugin. The
   new API cfg has no `[Debug]` section. A second run with the marker file in `BepInEx\config` shows the panel.
5. Put the config files and the dev DLLs back (or rebuild without `ForDist`).

Run 2026-10-30 23:56 with the 0.14.0 zip itself (`tools/rehearsal.sh stage-a`: the dev plugins, both cfgs and the dev
marker aside; the 0.14.0, Dragons Mount Pack 1.0.1 and Donkey Skin Pack 1.0.0 zips extracted; Critters, never
released, left out: the script skipped its missing zip since this run; GK2 Mod Framework 0.1.24 installed): API 0.42.0
and Saddle Up 0.14.0 loaded with both packs, the cargo layout from embedded, no `Dev tools unlocked`, the fresh API cfg
without `[Debug]`, no warning, error or exception in 588 lines; H, G, three items, H left the cart, G brought the same
cart back with 3 of 3 items; Settings, the options button, the window open and back; Saddle Up in the framework's Mods
menu with its Settings button pointed at the window. No 0.14.0 fixture: its cfgs have the 0.13.0 fixture's keys (the
fixture's extra lines are the Critters mounts', installed when it was captured). `restore`: everything back, the saves
identical.

Run 2026-10-13 with the 0.28.0 dist, without the framework and with a stock `BepInEx.cfg`: all seven plugins loaded,
layout `from embedded`, the save's donkey and foals restored, ride, cart, two logs loaded, a dismount at a build desk;
no warning, error or exception in 101 log lines; the fresh cfgs at defaults; no new file in the BepInEx folder.
Second run the same day with the marker-file lock built: cart, ride, two logs loaded; 132 lines, no warning or error,
no `Dev tools unlocked` line, the fresh API cfg has no `[Debug]` section, no scratch cfg file written. Both runs
were on the 1.009-hotfix dist; the 1.010 dist of the same evening (pins only: `docs/game-update-25910882.md`) has
not been rehearsed, nor the 0.29.0 dist of 2026-10-14 (mounted combat; the API rebuilt 18:08 with the hitch event
order fix).
Run 2026-10-16 14:21 with the 0.29.0 dist of that day (one-pair cargo offsets, 9 embedded) without the dev marker and
the director: H, G, two items, H leaves the cart, G brings the same cart back with both items and its paint, one cart;
all seven plugins loaded, layout `from embedded`, no `Dev tools unlocked`, no warning, error or exception in 387 lines,
the fresh cfgs have no `[Debug]` section.

Run 2026-10-16 18:05 with the release zip itself (`release/GK2-Saddle-Up-0.9.0.zip` extracted into the game folder:
`plugins\GK2DonkeyAPI\`, `plugins\GK2SaddleUp\`), as a true first start: no cfgs, no dev marker, no director, and the
save's side file moved aside with Steam Cloud switched off (with it on, Steam downloads the side file again before the
game starts). No donkey after loading; H spawned it, G the cart, six logs loaded, set down behind the cart, H left the
cart, G hitched the same cart, items taken off on foot; the Mods menu page; 460 lines, no warning, error or exception;
layout from embedded, fresh cfgs at defaults (6 slots, foals indoors on) without `[Debug]`. Nothing saved; every save
file verified identical afterwards.

Run 2026-10-16 23:20 with the zip rebuilt at 23:03 (two performance fixes after the 18:05 one: the Mods-window lookup
and the zone cache, docs/performance.md; self-tests 332/332, scans 12/12 after `ModsWindow` was sorted into
`game-code.txt`), the same true first start (cfgs, marker, director, perf runner, Performance Hog and the side file
aside, Steam Cloud off): no donkey after loading; H, G (cart 2), two items, H left it as 3, G hitched 3 with both items,
H left it again, on foot E loaded a log onto the standing cart and took one off (the zone path of the fix); the Mods
page's picture built; 369 lines, no warning, error or exception; layout from embedded; fresh cfgs without `[Debug]`.
Nothing saved; every save file verified identical; everything restored and the dev builds redeployed.
Run 2026-10-19 14:15, the 0.10.0 dev build (mounts switched off) over the **0.9.1 player files** (the fixture's two
cfgs staged in BepInEx\config with KeepWithSaves on, the user's own side file): the Mods menu showed every 0.9.1 value
(R/T keys, Bella, plum custom coat, red harness, blue paint, black wheels, brass hubs, green light, 3 babies, 4 slots,
every toggle off, volume 120) and the Mounts panel the same; 5 of 5 kept donkeys and carts restored; R brought the
donkey and the cart unhitched (CartStaysParked off in 0.9.1's file: as documented); 674 log lines, 0 warnings, the
seven "carried over" lines and "31 old line(s) left out"; the rewritten cfgs hold all 35 Saddle Up and 450 API
values of the 0.9.1 files (a key-by-key comparison, 0 lost; copies in `backup-dev-2026-10-19\after-upgrade-0.9.1`);
every save file byte-identical. The fixture gained the six `Custom*` palette keys 0.9.1 wrote (they were missing).
Final readiness check 2026-10-19 15:30: the fixture's key set compared with the 0.9.1 source itself (every `p.X(section,
key)` call of Saddle Up's Plugin.cs at 7ac9a6c: 33 keys plus the two speed rows, all in the fixture; the API's 118 literal
`Bind` keys: all but the 16 [Debug] ones in the fixture, as a player's file has them; the computed families, 14 colour
regions x 10, Ride and Cart 123 each, Shuffle 30, all present); the side file's reader unchanged since 0.9.1 and its writer
only leaves a skin's own tuning out; no debug marker in shipped code (TEMPORARY, FIXME, HACK, Console, Debug.Log: none;
0 TODOs); CecilScan (693 manifest entries identical, 67 classes sorted), DefaultsScan, SkinsScan, FrameworkScan and
ApiSurface green on this build. Before the rehearsal, out of `plugins\`: GK2DonkeySkins (the example mod) and gk2skins\
(worm-pack, royal-parade) if they were put back for a test (gone since 2026-10-19 23:30; Royal Parade is built in),
GK2AssetProbe, GK2PerfRunner, GK2ShowcaseDirector, and the dev marker.
Run 2026-10-19 15:45 with the release zip itself (`release/GK2-Saddle-Up-0.10.0.zip`, commit ab208b9) extracted into
the game folder, the dev marker, the dev DLLs and the dev-only plugins aside, over the 0.9.1 player cfgs (the fixture,
KeepWithSaves on) and the user's side file: the Mods menu with every 0.9.1 value, Mount = Donkey and Skin = Default
alone, the two "Coming in the next update" rows, Saddle Up and the API Compatible on framework 0.1.23; 5 of 5 kept
donkeys and carts restored; R, E to hitch, two items, R leaves the cart, E brings the same cart with both; the colours
bar; F11 nothing. 538 log lines, 0 warnings, no `Dev tools unlocked`, "Mounts, skins and effects: off in this version",
layout from embedded, the seven carry-over lines; the rewritten cfgs hold all 35 + 450 values of the 0.9.1 files, no
[Debug] section, no scratch cfg; every save file byte-identical. Nothing saved; everything restored, the dev builds
redeployed.
Step 3b was skipped at the 0.10.0 release; `tests/fixtures/released/0.10.0/` was made on 2026-10-19 16:30 from the
cfgs that rehearsal run wrote (kept in `BepInEx\rehearsal-aside-2026-10-19\after-rehearsal`), the keys new in 0.10.0
then set off their defaults, plus a real side file of the 0.30.0 build. Next release: capture at step 3b itself.
Run 2026-10-19 17:20, the 0.11 page regroup (Saddle Up 0.11.0 / API 0.31.0, dev build, mounts on) over the user's own
0.10.0-dev cfg: the seven sections in the new order with every value, 134 "is [...] now" lines (every colour key of six
mount sets, KeepWithSaves, the cart's six rows), Effect and Behaviour renumbered, 143 old lines left out, the rewritten
cfg equal to its backup key by key (164 keys, 0 lost, 0 changed; `backup-dev-2026-10-19-regroup`); self-tests 498/498
with the upgrade scenario green over the 0.9.1 and the 0.10.0 fixtures; no warning but the tests' own. Found and fixed
in that run: a heading with a picture row's label got a picture of its own (the headings are "Mount colours" and
"Cart colours" now; the page refuses such a row).

Run 2026-10-27 with the release zips of 0.12.0 / API 0.40.0 (`GK2-Saddle-Up-0.12.0.zip` and the combined packs zip of that day, since dropped), the dev
marker, the dev DLLs and the dev-only plugins aside (staged by a script: stage-a, capture-a, stage-b, restore).
**A, a first start** (no cfgs): 392 log lines, no warning, error or exception, no `Dev tools unlocked`, the four pack
mounts and Larry declared with their cargo (Larry 4, rat 2, snail 6, worm 4, the dragon no cart), layout from embedded;
H, G, two items, H left the cart, G brought the same cart with both; the Mounts panel listed six mounts; the fresh API
cfg has no `[Debug]`. Its cfgs are the `0.12.0` fixture (every value then set off its default). Found in it: the Mounts
panel key had no default (now L, the first Keys row; rebuilt and re-extracted before B). **B, the upgrade** over the
0.10.0 fixture's cfgs: 430 lines, 0 warnings; every moved row logged "carried over", the 7 [Effects] lines retired;
key by key 42 of 42 Saddle Up values and 453 of 453 API values kept (the 15 others the retired Effect and speed rows);
in the panel Bella, 3 babies, the 0.10.0 colours, the lantern off (the fixture's `Lantern = false`). Saves byte-identical
before and after; everything restored and the dev builds redeployed (`--no-incremental`).

Run 2026-10-27 14:20, again with the zips rebuilt at 14:08 (after the day's changes: Cart capacity retired, the Safe spot
section, the bell and the parked cart rows retired, the babies' look row retired, three volume sliders, the Mount Journal's
title bar, the pack DLLs named GK2SaddleUpDragonsMountPack and GK2SaddleUpCrittersMountPack). **A**: 377 lines, no warning, error or
exception, no `Dev tools unlocked`; the five pack and built-in mounts declared; H, G, two items, H, G: the same cart with
both; L the Mount Journal with six mounts; F11 nothing; no `[Debug]`, no `CartSlots` in either cfg. Its cfgs are the
`0.12.0` fixture again (210 + 473 values off their defaults). **B** over the 0.10.0 cfgs: 431 lines, 0 warnings, 29
carried over; key by key 38 of 38 Saddle Up values and 452 of 452 API values kept, the 20 others the rows retired on
purpose (Cart capacity in both, the babies' look, the parked cart, the bell, the speed and Effect rows). R indoors did
nothing (that file predates Allow mounting indoors and says no messages) and T opened the game's Tech Tree too (the
fixture binds the cart key to the game's own T on purpose). Saves byte-identical; everything restored.

Run 2026-10-27 15:50, with the zips rebuilt at 15:44 (after Freeplay and the speed words: a mount's speed is one of the
API's words). **A**: 392 lines, no warning, error or exception, no `Dev tools unlocked`; every mount declared with its
word (Larry Fast, the rat Very fast, the snail Very slow, the worm and the dragon Slow); H, G, two items, H, G: the same
cart hitched again with both; L the Mount Journal with six mounts; Freeplay the Saddle Up page's last section, its
speed dropdown shown with the switch on; no `[Debug]` in the API cfg. Its cfgs are the `0.12.0` fixture again (476 +
213 values off their defaults; only the Freeplay lines are new). **B** over the 0.10.0 cfgs: 427 lines, 0 warnings, 29
carried over, the old keys kept ("ride R, cart T"); key by key 38 of 38 Saddle Up values and 452 of 452 API values
kept, the 20 others the rows retired on purpose. The ride on R is in the log, a drive on T is not (the fixture's T is
the game's Tech Tree too). Saves byte-identical; everything restored.

Run 2026-10-28 00:00-00:40 with the four zips of 2026-10-27 23:56 (the 23:55 dist: Saddle Up with Larry alone, the
Donkey Skins pack's zip of its own, 23 of 23 scans green): A on fresh cfgs with all three packs: API 0.40.0 and
Saddle Up 0.12.0 loaded (ride H, cart G), each pack's own line, cargo layout embedded, no `[Debug]` section, no
`Dev tools` line, 0 warnings in 472 lines; H, G, items, H leaves the cart, G brings the same cart back (four
times, the last with 5 items); the Skin list Default / Hellfire / Royal Parade, Hellfire picked; a restart: the skin
"built ahead (the companion's choice)" at load and worn on the spawn, 0 warnings in 325 lines. The fixture
`tests/fixtures/released/0.12.0/` remade from A's cfgs (213 + 476 values, the same values as the 15:50 one: the
skins' move changed no key); its `Steam_1.gk2donkeyapi.dat` is still the 2026-10-22 file (no save in either
rehearsal, so step 3b's side file with a parked loaded cart written by 0.12.0 wasn't captured). B with the 0.10.0 fixture cfgs over the same DLLs: every moved key "carried over"
(KeepWithSaves, Volume, the Donkey and Cart colours into Colours), 1 retired General and 7 retired Effects lines
left in the file, ride R, cart T, the cart left and hitched back, 0 warnings in 474 lines; the saves byte-identical
after both. Earlier that night the full F11 without the Donkey Skins folder: 1293 passed, 0 failed, its five
scenarios skipped with the reason, the donkey's Skin list Default only (the kept choice shown as "Hellfire (not
installed)" since that run: the raw id showed). Not rehearsed: Saddle Up with no pack at all as a zip install (its
F11 equivalent, the pack-less setups, ran 2026-10-27 14:04).
Then the full F11 with all three packs on that code: 1331 passed, 0 failed, 0 skipped. At 00:29 the pack DLLs were
renamed (`GK2SaddleUpDragonsMountPack.dll`, `GK2SaddleUpCrittersMountPack.dll`, `GK2SaddleUpDonkeySkinPack.dll`; the
user), at 00:35 their source folders, namespaces, resource prefixes and zip names too (`packs/<DLL name>/`,
`GK2-Saddle-Up-Dragons-Mount-Pack-1.0.0.zip` and so on; the ids and GUIDs unchanged, the id-prefix rule keyed on the
GUID now), and the dist, the scans (23 of 23) and the four zips remade from otherwise unchanged sources; the zips were
not rehearsed again (the same layout, a folder named after each DLL). The full F11 on the renamed build (01:10, night,
the donkey and cart chosen): 1331 passed, 0 failed, 0 skipped, every pack's content from its renamed DLL; the one
fault on the way was the integration test's own ("built in or external" prepended GK2 to the folder name).
Run 2026-10-29 for 0.13.0 / API 0.41.0 (per-skin looks): dist 12:08, 23 of 23 scans, A on fresh cfgs with the three
packs (0.41.0 / 0.13.0 loaded, no `[Debug]`, no Dev tools line, 0 warnings in 383 lines; the per-skin keys written for
three skins; the fixture 0.13.0 made from it, 259 keys); B with the 0.12.0 fixture's Saddle Up cfg and Hellfire worn
(`tools/fixture-live.py`) over A's API cfg: the seed lines ("Hellfire's look took 9 value(s) of donkey's", "14 more"),
Hellfire in the fixture's colours, the plain donkey at defaults. B's screenshots showed the journal's picture off
centre for the skins (docs/per-skin-looks.md §7): fixed the same afternoon, full F11 1356 passed, 0 failed, 0 skipped;
the dist, scans and zip remade from the final sources after that (the zip not rehearsed again: the change is the
picture's framing and the stage's lantern, nothing in the cfgs or the install).
Run 2026-11-01 for 0.15.0 / API 0.43.0 (translations) with the Dragons Mount Pack 1.1.0 and the Donkey Skin Pack 1.1.0:
the full F11 1778/0/0 (19:26); `release.sh` built and scanned (26 of 26) but its zip step found `dist/` committed
mid-run (19:34), so the zips came from `make-release-zip.py --only` per item. The first rehearsal found the options button
keeping the last language's font and width until hovered: fixed, the full F11 1779/0/0 (22:10), the API rebuilt with
`build-dist.sh --rebuild GK2DonkeyAPI` (new for this: committed in `dist/`, never published), 26 of 26 scans, the Saddle
Up zip written again (`--overwrite`, the user's yes). A on fresh cfgs from the three zips (22:40): API 0.43.0, Saddle Up
0.15.0, Donkey Skins 1.1.0 (3 skins) and Dragon 1.1.0 loaded, the cargo layout embedded, no `Dev tools` line, no
`[Debug]` in the fresh API cfg; 5 of 5 kept mounts and carts back; the cart driven, two wood loaded, H left it standing
with both, G brought the same cart back ("2 of 2 item(s) put back"); the Mount Journal with three mounts; the Settings
window's options button in ten languages, every language's four files read from the zips' own `Languages\` folders;
no warning, error or exception in 551 lines; the saves identical after. The fixture `tests/fixtures/released/0.15.0/`
made from A's cfgs. B (an upgrade over the previous release's cfgs) not run: the full F11's upgrade self-tests read every
released fixture, and no cfg key moved in this release.
Run 2026-11-05 for 0.16.0 / API 0.44.0 (five option tabs, the mounts left in the world, the looks' named parts) with
the Dragons Mount Pack 1.2.0 and the Donkey Skin Pack 1.2.0, Critters held.
- **Before the run:** the full F11 1978/0/0 (19:19) and the user's hand tests; Saddle Up's minimum raised to 0.44.0 and its
  three out-of-line calls for an older API gone (section 1); `release.sh` at 19:34-19:42: every scan green, the three
  zips new, the released ones byte-identical after (their timestamps touched only).
- **A on fresh cfgs (20:08):** 0.44.0 / 0.16.0 and both packs loaded, the cargo layout embedded, no `Dev tools` line, no
  `[Debug]` in the API cfg, no warning or error in 531 lines; H, G, H left the cart, G hitched the same one (twice; the
  cart empty); the journal with three mounts; the options window with five sections.
  - A loose dev folder, `plugins\gk2mounts\` (the Jester's work in progress), was in the game: its skin loaded, and its
    56 rows got into A's cfg. They were stripped from the fixture (every other entry unchanged), and `rehearsal.sh` puts
    that folder aside since.
- **The fixture** `tests/fixtures/released/0.16.0/`: 274 Saddle Up and 487 API values flipped, plus `defaults.cfg`.
  `tools/page-carryover.py` now knows ToneRows' Dark, Eye and Outline rows (a superset), and all six fixtures pass: 0
  lost.
- **B over the 0.15.0 fixture's Saddle Up cfg** (`fixture-live.py`, Hellfire worn) with A's API cfg:
  - the log: the six moved keys and the three renumbered sections "carried over", 15 old lines left out, no warning or
    error in 475 lines;
  - key by key, 189 of 189 values kept, 0 changed, 0 missing, the six moved ones in Mount with their old values; the
    options' Mount tab showed them;
  - the cart left with 4 items and came back with "4 of 4 item(s) put back".
  - Found: with the fixture's made-up dragon skin (`default-x`), the journal drew the dragon as the plain donkey. That's
    a bug for after the release (docs/open-items.md), the user's call.
- **Restore:** everything back, the saves identical; the dev builds rebuilt (`--no-incremental`) and deployed at 20:26.

Run 2026-11-18 for 0.17.2 / API 0.45.2 (the game's 1.012.9 update of that day, Steam 26734308, disables every earlier
build: `SaveSystem.Save` changed; `docs/game-update-26734308.md`), the three packs kept as committed.
- **What ships** (the user: the head as 0.17.2): everything since 0.17.1. For players: the build for 1.012.9 and the
  Mount Journal's picture keeping the cart and the lantern. Inside: the window code built from the GK2DreasUI library
  (the same windows), the self-tests run by GK2 Mod Test Bench. Saddle Up's own code is 0.17.1's; the public API
  surface is unchanged (`tests/ApiSurface`).
- **Before the release build:** rebuilt against 1.012.9 and deployed (12:47); the first run in the game (13:14): every
  mod's own check passed, 15 of 15 donkeys and carts back, the API's 187 scenarios 2141 passed, 0 failed, 0 warnings
  (two scenarios with another number of checks than before the update, by their own rules: night, the world's views).
- **The release build (13:33 to 13:44):** `release-versions.py set saddleup 0.17.2 --api 0.45.2`, the pins moved to
  26734308 / 1.012.9 (`release-versions.py`, the READMEs, this checklist, the probe's two MVIDs, the store texts), the
  editorial pieces written, `release.sh` whole: 32 of 32, `GK2-Saddle-Up-0.17.2.zip` 1,266,137 bytes, its DLLs
  `dist/`'s, the API's manifest 924 entries identical against the installed 1.012.9; the Workshop folder staged (its
  description 7,976 of 8,000 bytes).
- **The fixture:** none added. The player files are 0.17.1's: the API's cfg has the same 489 keys as the 0.17.1
  fixture (the live cfg compared key by key, `[Debug]` left out), Saddle Up's code and `defaults.cfg` are unchanged,
  `page-carryover.py`: 0 lost. The 0.17.1 fixture stands for it (docs/compatibility.md section 4).
- **Rehearsal A staged 13:45** (`tools/rehearsal.sh stage-a`; the game's two DLLs are `dist/`'s byte for byte; the
  Dragons 1.3.0 and Donkey Skin Pack 1.3.2 zips extracted, Critters never released). The script's list of dev plugins
  gained GK2ModTestBench and GK2QOLMods.Tests (new since the last rehearsal; a player has neither).
- **Rehearsal A, the fresh install (the user, 13:58 to 14:09):** `GK2 Donkey API 0.45.2 loaded`, `GK2 Saddle Up 0.17.2
  loaded (GK2 Donkey API 0.45.2): ride H, cart G`, Donkey Skins 1.3.2 (4 skins and the effect) and Dragon 1.3.0 (2
  skins) registered, the cargo layout from embedded, every mod's own check passed, no `Dev tools unlocked`; **no
  warning, error or exception in 550 lines**. The save's 15 donkeys and carts back; the cart driven and loaded to 6 of
  6 (the seventh log dropped in front of the keeper), set down behind the cart piece by piece, two logs on again; H
  left the cart standing with its 2 items and G hitched the same cart with them, twice (carts #86 and #87, one in the
  world each time); the Mount Journal opened for the donkey, Larry and the dragon, the colours window for the
  donkey. The options window left no line (not opened, or it writes none): asked again in B. The fresh cfgs:
  the API's without `[Debug]`, and both with exactly the 0.17.1 fixture's keys (489 and 359), so that fixture stands
  for this release by the files themselves.
- **Rehearsal B, the upgrade (the user, to 14:13):** the same release DLLs over the user's own Saddle Up cfg of before
  the rehearsal (keys L, H, G; the API's cfg A wrote; `capture-a`, `stage-b`). **No warning, error or exception in 592
  lines.** The file's values held: with "Leave your mounts in the world" on, as their file has it, the dragon was the
  keeper's mount again and the donkey stayed where it was left (in A, on defaults, the left mounts went home); the
  cart left and hitched again with its item, the dragon ridden, the Mount Journal opened. Afterwards the cfg has its
  582 value lines, 580 as before and two changed in the journal during the run (the mount chosen, the donkey's
  skin); it has fewer comment lines (the rows of the Critters pack, not installed in the rehearsal, keep their values
  without their descriptions).
- **Not seen in either rehearsal: the options window** (no "the options of GK2 Saddle Up opened" line in A or B). It
  is the same code as the dev build's, whose options scenarios passed that day (33 and 13 checks); the release build
  differs from it by `ForDist` alone.
- **`restore` (14:1x):** everything back, the saves identical; the dev builds rebuilt at 0.45.2 / 0.17.2 with
  `--no-incremental` and deployed, the tools with `-p:Deploy=true`. The zip, `workshop/GK2SaddleUp` and `dist/` hold
  the same two DLLs byte for byte; `check-dist` and `release-versions.py check` green.
- **Released (the user, about 14:25):** committed as `43ec3df` with `dist/` and the zip, tagged `saddleup-0.17.2`,
  uploaded to Nexus (mods/391) and to the Workshop item 3830136851 from the game's creator. The packs' pages and the
  QOL mods needed nothing. The Workshop page was not read back (Steam answered the one read with 429); the look as a
  subscriber (the Mods window's line for the item) is still open.

Run 2026-11-13 for 0.17.1 / API 0.45.1 with the Donkey Skin Pack 1.3.2 (0.17.0 and 1.3.1, built and committed with
their zips on 2026-11-12, were never uploaded: the game's 1.012 update of 2026-11-13 came first and disables every build
made before it; `docs/game-update-26624074.md`), Dragons 1.3.0 kept as committed, Critters held.
- **The update, before any fix (the user: "launch the game with the broken mod first"):** the deployed 1.011.1 build
  logged the gate's line (8 of 922 members changed, four of them core: `DropItem`, `GetPlayerDropPosition`,
  `UpdateInput`, `Save`; "Mod is DISABLED; the game runs unmodified"), no patch in, no exception; Saddle Up and the
  packs registered their content and the options window still opened (by design); Owned Count ran with one warning,
  the other three QOL mods identical.
- **Rebuilt against 1.012.7 and deployed (13:35), F11 full:** 2125/2/0; the two: the zombie-head scenario's exact name
  compare (the game's drop pictures are pooled now and come as `<name>(Clone)`; the cart drew the right head both
  ways). Measured and fixed the same afternoon (`Cargo.cs`: the stand-in names from the pool, a new cargo view
  stripped of copied pictures, the pictures given back on `Detach`; the scenario "cargo: the pictures from the game's
  shared pool"). F11 full on that build: 2137/2/0, the two my scenario's own expectations (the log's picture is
  `i_wood`; the mechanism box has its own picture in 1.012), corrected; the cargo group alone at 17:4x: 7 scenarios,
  45/0/0.
- **The release build (17:14):** `release.sh --rebuild` refused (a zip committed with its DLL counts as published), so
  the versions were raised (the user: a new version, nothing overwritten): `release-versions.py set saddleup 0.17.1
  --api 0.45.1` and `set GK2SaddleUpDonkeySkinPack 1.3.2`, the editorial pieces written, `release.sh` whole: 29 of 29,
  `GK2-Saddle-Up-0.17.1.zip` 1,258,395 bytes and `GK2-Saddle-Up-Donkey-Skin-Pack-1.3.2.zip` 134,932 bytes, their DLLs
  byte-identical to `dist/`, the API's manifest identical against the installed 1.012.7, the Jester's walk frames in
  the pack DLL. The pins moved to 26624074 / 1.012.7 (`release-versions.py`, the READMEs, this checklist, the probe,
  the notes and store texts).
- **The fixture** `tests/fixtures/released/0.17.1/` is 0.17.0's renamed (the same code; its header says so), as
  0.16.0's rebuilt zip kept its fixture; `page-carryover.py`: 0 lost.
- **Rehearsal A/B:** not run again for 0.17.1 (the user's call on the day: the code and the player files are those
  rehearsed for 0.17.0 on 2026-11-12, the only change the game build and the cargo pictures).

Run 2026-11-12 for 0.17.0 / API 0.45.0 (the colours window, riding from the saddle, the windows' sounds and modal
behaviour, skins on the pixel grid) with the Donkey Skin Pack 1.3.0 (the Jester) and the Dragons Mount Pack 1.3.0
(Mecha), Critters held.
- **Before the run:** the full F11 2108/0/0 (2026-11-11) and the user's hand tests; `release.sh` of 2026-11-11 23:3x
  stopped at its zips ("nothing to release": `dist/` committed in `4da84e2` first), the zips made by hand with `--only`,
  then the script fixed (the *pending* state, `tools/same-build.py`) and run whole again (29 of 29, the zips "written
  already").
- **A, first (2026-11-12 00:3x):** loaded clean, no probe file written (the game folder listed before and after), but
  G while riding just outside a door brought the cart and left it unhitched (the seat checked only after the move):
  fixed for this release ("only refuse", the user), self-test `CartSeatTests.SeatBlocked`. Restored, saves identical.
- **F11 after the fix:** 2114/2/1, then 2111/1/0; the three made to measure: the zoom (Grave Zoom at 400%) put a test's
  pen off screen, so every run is at the game's own zoom since (`Dev/TestZoom.cs`); Levels and views 104/0/0 with it.
  `release.sh --rebuild GK2DonkeyAPI --overwrite` at 02:5x: only the Saddle Up zip new (1,255,570 bytes), 29 of 29.
- **A on fresh cfgs (10:58):** 0.45.0 / 0.17.0, Donkey Skins 1.3.0 (4 skins) and Dragon 1.3.0 (2 skins) loaded, the
  cargo layout embedded, no `Dev tools` line, no warning, error or exception in 518 lines; no probe file written; five
  rounds of H leaving the cart and G hitching the same one with its load (1, then 3 of 3 put back); G indoors refused.
  The blocked-seat case didn't come up by hand (covered by its self-test).
- **The fixture** `tests/fixtures/released/0.17.0/`: 359 Saddle Up and 489 API values flipped, plus `defaults.cfg`;
  `tools/page-carryover.py`: all seven fixtures, 0 lost.
- **B over the 0.16.0 fixture's Saddle Up cfg** (`fixture-live.py`, Royal Parade worn) with A's API cfg: no warning or
  error in 592 lines; Royal Parade in the fixture's colours (every part Red, its lightness 40 kept), ridden at the
  fixture's speed (x2.25); no key moved in this release, so no carry-over lines.
- **Restore:** everything back, the saves identical; `rehearsal.sh` takes any number of rehearsals a day since
  (`BepInEx\rehearsal-staged`).

Run 2026-11-06 for 0.16.0 rebuilt with the missing-skin fix (the first zip, never uploaded, deleted by the user's
commit `e16dd41`; docs/missing-skin.md section 8):
- **Before the run:** the whole F11 2000/0/0 (2026-11-05 23:20) and the user's hand test; `build-dist.sh --rebuild
  GK2DonkeyAPI` at 00:59 (only the API new, 3,245,056 bytes; Saddle Up and the packs their committed bytes); 27 of 27
  release scans green; `make-release-zip.py --only saddleup` at 01:09 (1,191,828 bytes, its DLLs those of `dist/`);
  the skin pack's Workshop folder restaged (its description with the Armored pictures).
- **A on fresh cfgs (01:29):** 0.44.0 / 0.16.0 and both packs 1.2.0 loaded, the cargo layout embedded, no `Dev tools`
  line, no `[Debug]` in the API cfg, no warning or error in 510 lines; the dragon ridden and flown, the cart left and
  hitched again with 2 of 2 items through two skin changes, G bringing a cart left standing, Armored, Hellfire and
  Royal Parade worn, the journal with three mounts, the options with five sections. Its cfgs have the 0.16.0
  fixture's keys exactly (487 and 274), so the fixture stands (its header says so).
- **B over the 0.15.0 fixture's Saddle Up cfg** (`fixture-live.py`, Hellfire worn) with A's API cfg (01:41): the six
  moved keys and the three renumbered sections carried over, 15 old lines left out, no warning or error in 434 lines;
  the dragon picked with its saved skin `default-x` wore its own look and was ridden as the dragon (the ride went on),
  Larry the same; key by key 188 of 189 values kept, 0 missing, the one change the tester's own pick (Mount: Larry).
- **Restore:** everything back, the saves identical; the five dev builds rebuilt (`--no-incremental`) and deployed at
  01:44.

**Run 2026-12-19 (0.18.0 / API 0.46.0, game 1.014.3, 27480838).** A, fresh install (release DLLs, no cfgs, the two
public packs): API 0.46.0 and Saddle Up 0.18.0 loaded, no "Dev tools unlocked", no warning or error from our mods, no
`[Debug]` in the API cfg; ride, cart, park with H and the same cart back with G, the journal; the cfgs written have the
same keys as the 0.17.1 fixture (it stands). B, over the tester's own Saddle Up cfg (L/H/G): loaded clean, the cart
re-summoned with its cargo each time, no warning. Restore: "saves identical", RESTORED; the dev builds rebuilt
(`--no-incremental`) and deployed. Doors to another scene in this round are covered by the self-tests (SceneDoorTests).

## 6. Versions, changelog and hand-off

Released versions are never reused (0.9.0 went public 2026-10-16): a release with any change gets new numbers.

- **The numbers**: major.minor.patch. Fixes only: the patch (0.9.0 -> 0.9.1); new features or settings: the minor
  (0.9.x -> 0.10.0). The API's own number moves the same way (`Plugin.Version`, and `<Version>` in its csproj); a
  change to its public surface (`tests/ApiSurface`) is at least a minor. Saddle Up's `Version` in `Plugin.cs` and its
  csproj, kept equal. Then the version lines: `README.md` (the table, the log line), `src/GK2DonkeyAPI/README.md`,
  `src/SaddleUp/README.md`, `docs/api.md` (the version line, the `BepInDependency` example, a history entry),
  `docs/reference.md` (the log line), `dist/README.md`. `git grep` the old numbers: history entries stay.
  Since 2026-10-30 `python tools/release-versions.py set saddleup <v> --api <v>` (and `set <Pack> <v>`) moves the
  mechanical lines and `python tools/release-versions.py check` (run by `make-release-zip.py` before anything else)
  fails on any line left behind, the missing CHANGELOG heading, docs/api.md history entry or Nexus note included.
- **The changelog** (`CHANGELOG.md`): every change goes under **Unreleased** when it is made, not at release. At
  release that heading becomes `<Saddle Up version> (GK2 Donkey API <version>), <date>` and a new empty Unreleased
  goes on top. Its "For players" part is the Nexus changelog text for that version.
- **Hand-off**: the user commits, tags (`saddleup-<version>`; 0.9.0 is commit `6be69a2`) and uploads
  `release/GK2-Saddle-Up-<version>.zip` with the changelog entry; the release notes name the game build (`27480838`,
  1.014.3 as of 2026-12-19) and what `docs/open-items.md` still lists as unseen in game. On the Steam Workshop (once
  the items exist): Shift+F11, the item's Upload button with `workshop/<Item>/` as its linked folder; the change
  note comes from `_changenote.txt`; a pack's Required item (GK2 Saddle Up) is set once on its Steam page.
