# Release DLLs

Release builds (`-p:ForDist=true`: no debug directory, the embedded defaults and cargo layout only, no "Make these
the mod defaults" button), checked with `python tools/check-dist.py`. The steps are in
[`docs/release-checklist.md`](../docs/release-checklist.md).

| File | Version | Game build |
|---|---|---|
| `GK2DonkeyAPI.dll` | 0.46.0 (with Saddle Up 0.18.0; public 2026-12-19: Nexus mods/391 and the Workshop, item 3830136851 updated 12:10 UTC, 4,111,625 bytes as staged, checked through Steam's API; before it 0.45.4 / 0.17.4, public 2026-12-03 on Nexus and the Workshop, built for 27081932 (1.013.4)) | 27480838 (1.014.3), built 2026-12-19 11:54 (`release.sh`; the game's 1.014 update disables every earlier build: the manifest for it, the Zombie list and zombies on the cart, the power source's take-back, doors to another scene; `docs/game-update-27480838.md`, `docs/scene-doors.md`) |
| `GK2SaddleUp.dll` | 0.18.0 (needs GK2 Donkey API 0.46.0 or newer; public 2026-12-19 on Nexus and the Workshop; before it 0.17.4, public 2026-12-03, mods/391 and the Workshop) | 27480838 (1.014.3), built 2026-12-19 11:54 (`release.sh`; the version raised with the API's, its code 0.17.4's) |
| `GK2SaddleUpDragonsMountPack.dll` | 1.3.0 (needs GK2 Donkey API 0.40.0; its parts named, needing 0.44.0 for the names; this release; before it 1.2.0, public 2026-11-06, mods/420 and the Workshop) | the external pack: the dragon and its Mecha skin embedded, built 2026-11-11 evening (the committed build) |
| `GK2SaddleUpCrittersMountPack.dll` | 1.0.0 (needs GK2 Donkey API 0.40.0; never released, as of 2026-11-06) | the external pack: the rat (cargo 2), snail (6) and worm (4) embedded, built 2026-10-29 14:37 |
| `GK2SaddleUpDonkeySkinPack.dll` | 1.3.2 (needs GK2 Donkey API 0.40.0; each skin's parts their own colours, needing 0.44.0 for the rows; this release; before it 1.2.0, public 2026-11-06, mods/419 and the Workshop; 1.1.0 built 2026-11-01 and 1.3.0 built 2026-11-11 but never uploaded) | the external pack: the donkey's skins Hellfire, Royal Parade, Armored and Jester and Hellfire's effect embedded, built 2026-11-13 17:15 (the Jester's caparison swinging as it walks: its 8 walk frames; 1.3.1 built 2026-11-12 13:1x with Hellfire's rump fill fixed, committed with its zip, never uploaded) |

The API DLL carries the list of every game member it uses (1027 entries against this build); at start it compares
them with the installed game and decides per feature what a changed one means (`docs/dependency-check.md`).

Players install both, each in its own folder: `BepInEx\plugins\GK2DonkeyAPI\` and `BepInEx\plugins\GK2SaddleUp\` (the
release zip, `tools/make-release-zip.py`, holds that layout; the Workshop folder adds a `modinfo.json`). The zip extracts
into the game folder; the same files are the Steam Workshop items' content, which the game installs and lists in its
Mods window (`docs/mods-window-and-workshop.md`). Mod authors reference `GK2DonkeyAPI.dll` and ship only their own DLL.

The three pack DLLs ship as zips of their own (`make-release-zip.py`, the DLL alone in its folder, as Saddle Up's
zip; until 2026-10-29 the pack's README.md and CHANGELOG.md rode beside it): `GK2-Saddle-Up-Dragons-Mount-Pack-1.0.0.zip` (`BepInEx\plugins\GK2SaddleUpDragonsMountPack\`),
`GK2-Saddle-Up-Critters-Mount-Pack-1.0.0.zip` (`BepInEx\plugins\GK2SaddleUpCrittersMountPack\`) and
`GK2-Saddle-Up-Donkey-Skin-Pack-1.0.0.zip` (`BepInEx\plugins\GK2SaddleUpDonkeySkinPack\`). There is no combined zip: each
pack ships on its own (the user, 2026-10-27).

Players download GK2 Saddle Up (the donkey and Larry) and, if they want more, the packs: GK2 Saddle Up: Dragon (the
dragon), GK2 Saddle Up: Critters (the rat, snail and worm), GK2 Saddle Up: Donkey Skins (the donkey's Hellfire and
Royal Parade).

What is new since 0.10.0 is CHANGELOG.md's Unreleased section (as of 2026-10-27). The mounts and skins are on for
players since this version (0.10.0 shipped them off); which mounts a player has is which packs they installed.

Sizes 2026-12-19 12:03 (the game's 1.014 update, Steam 27480838 / 1.014.3: GK2 Saddle Up 0.18.0 with GK2 Donkey API
0.46.0 raised, the three packs their committed bytes; `bash tools/release.sh`, 32 of 32 release scans green, the API's
manifest 1027 entries identical against the installed 1.014.3): `GK2-Saddle-Up-0.18.0.zip` 1,337,704 bytes
(`GK2DonkeyAPI.dll` 3,659,264 bytes, `GK2SaddleUp.dll` 36,864, each with its `Languages\` of 11 files; its DLLs
`dist/`'s byte for byte), staged with its `modinfo.json` in `workshop\GK2SaddleUp\` (4,111,625 bytes without the
uploader's three files; its description 7,958 of 8,000 bytes). Every earlier zip in `release/` unchanged (sha256
compared before and after). Uploaded: (the user's, to note here).

Sizes 2026-11-18 22:14 (GK2 Saddle Up 0.17.3 with GK2 Donkey API 0.45.3 raised: the windows' title and bold fonts,
every text at the font's size, the Settings window's rows; the three packs their committed bytes; `bash
tools/release.sh`, 32 of 32 release scans green): `GK2-Saddle-Up-0.17.3.zip` 1,281,806 bytes (`GK2DonkeyAPI.dll`
3,482,624 bytes, `GK2SaddleUp.dll` 36,864, each with its `Languages\` of 11 files), staged with its `modinfo.json`
in `workshop\GK2SaddleUp\`. Uploaded 2026-11-18 about 22:35 (the user: Saddle Up 0.17.3 on Nexus mods/391 with its
page text, and the Workshop item 3830136851 from the game's creator; Steam's own file details at 22:36: updated
22:33:43, 3,934,985 bytes, which is the staged folder's two DLLs, 22 language files and `modinfo.json` to the byte, and
its description the staged one, the new picture in it; the Nexus page refuses automated readers, so it stands on the
user's word); committed as `01ab041`, tagged `saddleup-0.17.3`.

Sizes 2026-11-18 13:44 (the game's 1.012.9 update of that day: GK2 Saddle Up 0.17.2 with GK2 Donkey API 0.45.2
raised, the three packs their committed bytes; `bash tools/release.sh`, 32 of 32 release scans green):
`GK2-Saddle-Up-0.17.2.zip` 1,266,137 bytes (`GK2DonkeyAPI.dll` 3,438,592 bytes, `GK2SaddleUp.dll` 36,864, each with
its `Languages\` of 11 files), staged with its `modinfo.json` in `workshop\GK2SaddleUp\`. Uploaded 2026-11-18 about 14:25 (the user: Saddle Up
0.17.2 on Nexus mods/391, and the Workshop item 3830136851 from the game's creator); committed as `43ec3df`, tagged
`saddleup-0.17.2`. The Workshop page was not read back (Steam answered the one read with 429).

Sizes 2026-11-13 17:15 (the game's 1.012 update of that day: GK2 Saddle Up 0.17.1 with GK2 Donkey API 0.45.1 and the
Donkey Skin Pack 1.3.2 raised, the never-uploaded 0.17.0 and 1.3.1 zips left committed, Dragons 1.3.0 and Critters
1.0.0 their committed bytes; `bash tools/release.sh`, 29 of 29 release scans green): `GK2-Saddle-Up-0.17.1.zip`
1,258,395 bytes (`GK2DonkeyAPI.dll` 3,422,208 bytes, `GK2SaddleUp.dll` 36,864, each with its `Languages\` of 11
files), `GK2-Saddle-Up-Donkey-Skin-Pack-1.3.2.zip` 134,932 bytes (the DLL 223,744, with its `Languages\`); each
staged with its `modinfo.json` in `workshop\<Item>\`. Uploaded 2026-11-13: the Workshop 18:09-18:10 (the game's creator:
"Upload complete" for items 3830136851 Saddle Up, 3830144338 Dragons, 3830154040 Donkey Skins; the item pages show the
update and 3.875 MB, 992.300 KB and 274.009 KB, the folders minus the uploader-only files); Nexus the same evening (the
user: Saddle Up 0.17.1 on 391, the Donkey Skin Pack 1.3.2 on 419, the Dragons Mount Pack 1.3.0 on 420; the pages refuse
automated reads).

Sizes 2026-11-12 13:19, superseded (the Donkey Skin Pack 1.3.1: Hellfire's rump fill fixed, the line across its hind legs in walk 04
and the strip along its belly in the standing pose's 33 frames; `bash tools/release.sh`, only the pack raised, the API,
Saddle Up and Dragons their committed bytes; 29 of 29 release scans green): `GK2-Saddle-Up-Donkey-Skin-Pack-1.3.1.zip`
134,853 bytes, its DLL embedding the fixed frames. 1.3.0's zip of 2026-11-11 23:34 was never uploaded (kept, as 1.1.0's).

Sizes 2026-11-12 02:58 (0.17.0 / API 0.45.0 with the Donkey Skin Pack 1.3.0 and the Dragons Mount Pack 1.3.0, Critters
held; `bash tools/release.sh --rebuild GK2DonkeyAPI --overwrite` after the cart key's fix: `dist/` was committed before
the zips, so the four DLLs were pending, the API rebuilt and Saddle Up and the packs their committed bytes, the sources
building to the same code; 29 of 29 release scans green): `GK2-Saddle-Up-0.17.0.zip` 1,255,570 bytes (`GK2DonkeyAPI.dll`
3,408,384 bytes, `GK2SaddleUp.dll` 36,864, each with its `Languages\` of 11 files), `GK2-Saddle-Up-Donkey-Skin-Pack-1.3.0.zip`
135,078 bytes (the DLL 224,256), `GK2-Saddle-Up-Dragons-Mount-Pack-1.3.0.zip` 666,685 bytes (the DLL 966,144; the two
pack zips of 2026-11-11 23:34, left as they were). The Workshop folders: 4,197,558, 513,565 and 1,331,834 bytes (the
zip's files, `modinfo.json`, the thumbnail, change note and description). Rehearsals A and B passed (docs/release-checklist.md
section 5). Uploaded: (the user's, to note here).

Sizes 2026-11-06 01:09 (0.16.0 / API 0.44.0 rebuilt with the missing-skin fix: `bash tools/build-dist.sh --rebuild
GK2DonkeyAPI` at 00:59, only the API new, Saddle Up and the packs their committed bytes; 27 of 27 release scans green;
`make-release-zip.py --only saddleup`): `GK2-Saddle-Up-0.16.0.zip` 1,191,828 bytes (`GK2DonkeyAPI.dll` 3,245,056 bytes,
`GK2SaddleUp.dll` 36,864, each with its `Languages\` of 11 files); the pack zips of 2026-11-05 19:42 unchanged
(`GK2-Saddle-Up-Dragons-Mount-Pack-1.2.0.zip` 457,611 bytes, `GK2-Saddle-Up-Donkey-Skin-Pack-1.2.0.zip` 77,264). Rehearsal
A and B passed again (docs/release-checklist.md section 5). Uploaded: Nexus 2026-11-06 (the user: Saddle Up 0.16.0 on 391, the Donkey Skin
Pack 1.2.0 on 419, the Dragons Mount Pack 1.2.0 on 420); the Workshop 2026-11-06 02:19-02:20, checked against Steam's
GetPublishedFileDetails: each item's size its folder's exactly (3,657,054, 630,766 and 172,481 bytes: the zip's files and
`modinfo.json`), its description the staged one.

Sizes 2026-11-05 19:42, superseded (that Saddle Up zip, never uploaded, held the API from before the missing-skin
fix; the user's commit e16dd41 deleted it) (`bash tools/release.sh` for 0.16.0 / API 0.44.0 with the Dragons Mount Pack 1.2.0 and the
Donkey Skin Pack 1.2.0; the full F11 on the dev build of the same code 1978 passed, 0 failed, 0 warnings at 19:19, the
user's hand tests after it; `tools/release-versions.py check` and every release scan green): `GK2-Saddle-Up-0.16.0.zip`
1,190,221 bytes (`GK2DonkeyAPI.dll` 3,239,936 bytes, `GK2SaddleUp.dll` 36,864, each with its `Languages\` of 11
files), `GK2-Saddle-Up-Dragons-Mount-Pack-1.2.0.zip` 457,611 bytes (the DLL 616,960),
`GK2-Saddle-Up-Donkey-Skin-Pack-1.2.0.zip` 77,264 bytes (the DLL 137,728); each staged with its `modinfo.json` in
`workshop\<Item>\`. The Critters Mount Pack is kept, its 1.0.0 build (not released). Rehearsal A and B passed
(docs/release-checklist.md section 5).

Sizes 2026-11-01 19:36 (`bash tools/release.sh` for 0.15.0 / API 0.43.0 with the Dragons Mount Pack 1.1.0 and the
Donkey Skin Pack 1.1.0; the full F11 on the dev build of the same sources: 1778 passed, 0 failed, 0 warnings at 19:26;
`tools/release-versions.py check` and 26 of 26 release scans green; the zips written with `make-release-zip.py --only`
for each item, the run's own zip step having found `dist/` already committed at 19:34). Then the rehearsal found the
options button keeping the last language's font and width until hovered: fixed, the full F11 1779 passed, 0 failed, 0
warnings at 22:10, the API rebuilt at 22:19 with `build-dist.sh --rebuild GK2DonkeyAPI` (committed in `dist/`, never
published), 26 of 26 scans green, the Saddle Up zip written again at 22:28 (`--only saddleup --overwrite`, the user's
yes): `GK2-Saddle-Up-0.15.0.zip` 1,101,577 bytes (`GK2DonkeyAPI.dll` 2,999,296 bytes, `GK2SaddleUp.dll` 34,816, each
with its `Languages\` of 11 files),
`GK2-Saddle-Up-Dragons-Mount-Pack-1.1.0.zip` 455,294 bytes (the DLL 616,448), `GK2-Saddle-Up-Donkey-Skin-Pack-1.1.0.zip`
57,148 bytes (the DLL 113,664); each staged with its `modinfo.json` in `workshop\<Item>\`. The Critters Mount Pack is
kept, its 1.0.0 build (not released).

Sizes 2026-10-30 23:50 (`bash tools/release.sh` for 0.14.0 / API 0.42.0; F11 on the dev build: the full set 1414 passed
at 22:16 (its two failures the clash rule, fixed), Skins and effects 634 passed, 0 failed, 0 warnings at 23:44 on the final
build; a start without GK2 Mod Framework clean; `tools/release-versions.py check` and 24 of 24 release scans green):
`GK2-Saddle-Up-0.14.0.zip` 904,272 bytes (`GK2DonkeyAPI.dll` 2,743,296 bytes, `GK2SaddleUp.dll` 34,816); the same DLLs
plus `modinfo.json` staged in `workshop\GK2SaddleUp\`. The three pack DLLs are kept, their released builds (Dragons
Mount Pack 1.0.1, Critters and Donkey Skin Pack 1.0.0).

Sizes 2026-10-30 afternoon (`bash tools/build-dist.sh` for 0.13.2 / API 0.41.2 and the Dragons Mount Pack 1.0.1; F11 on
the dev build 1361 passed, 0 failed, 0 warnings; `tools/release-versions.py check` and 24 of 24 release scans green):
`GK2-Saddle-Up-0.13.2.zip` 888,603 bytes (`GK2DonkeyAPI.dll` 2,697,216 bytes, `GK2SaddleUp.dll` 34,816),
`GK2-Saddle-Up-Dragons-Mount-Pack-1.0.1.zip` 449,290 bytes (the DLL 616,448); no `modinfo.json` in either (rebuilt
before the upload); the same DLLs plus `modinfo.json` staged in `workshop\GK2SaddleUp\` and
`workshop\GK2SaddleUpDragonsMountPack\` for the Workshop items. The Critters and
Donkey Skin Pack DLLs here stay the 1.0.0 builds (restored from git after the build). `GK2-Saddle-Up-Donkey-Skin-Pack-1.0.0.zip`
(33,791 bytes) in `release/` is made from that committed 1.0.0 DLL with today's tool (the DLL alone), the public file's
own copy having been lost on 2026-10-30; the zip on Nexus (2026-10-28) also carried the pack's README.md and CHANGELOG.md.

Sizes 2026-10-30 13:01 (`bash tools/build-dist.sh` for 0.13.1 / API 0.41.1, the 1.011 re-audit, no code change; 24 of 24
release scans green): `GK2-Saddle-Up-0.13.1.zip` 886,911 bytes: `GK2DonkeyAPI.dll` 2,691,072 bytes, `GK2SaddleUp.dll` 34,816.
That zip is the public one (uploaded 2026-10-30 morning). The afternoon's tool run overwrote the file in `release/` in
place with a rebuild carrying `modinfo.json` (887,094 bytes; nobody had said it was uploaded), which was then deleted;
the file now in `release/` is regenerated with the tool as it was at the upload and is byte-identical to the Nexus
download (sha256 compared 2026-10-30; 886,911 bytes). Since then `make-release-zip.py` refuses to overwrite an existing zip.
The next release's zip is the first with `modinfo.json`.
(At 0.13.1 the three pack DLLs here were the 2026-10-28 release builds, 1.0.0.) The Donkey Skin Pack's source holds
the unreleased Armored skin, so its dist DLL is restored from git after every build-dist until 1.1.0 ships.

Sizes 2026-10-29 14:37 (`bash tools/build-dist.sh` for 0.13.0 / API 0.41.0 after the journal picture's framing and
lantern fixes of that afternoon, 23 of 23 release scans green, the zips of 14:38; the three pack DLLs unchanged in
content, rebuilt with the rest):
- `GK2-Saddle-Up-0.13.0.zip` 866 KB: `GK2DonkeyAPI.dll` 2,691,072 bytes, `GK2SaddleUp.dll` 34,816 (Gerry's pack only).
- `GK2-Saddle-Up-Dragons-Mount-Pack-1.0.0.zip` 440 KB, `GK2-Saddle-Up-Critters-Mount-Pack-1.0.0.zip` 199 KB,
  `GK2-Saddle-Up-Donkey-Skin-Pack-1.0.0.zip` 34 KB: the packs of 2026-10-28, not re-released with 0.13.0.

Release scans 22 of 22 green on this build; check-dist checks the four DLLs and both packs' folders. Self-tests on the dev build
(2026-10-27, after Freeplay and the speed words): the full run 1324 passed and 2 failed (one older test still gave its
mount a SpeedMultiplier, now refused; the test was fixed), then the 43 scenarios of that group 557 passed, 0 failed,
0 warnings. The runs with each pack left out are from 14:04 (before Freeplay). The zip rehearsal of 15:50 (A, the
first start; B, over the 0.10.0 player files) passed (release-checklist.md section 5); before an upload: the
CHANGELOG heading (section 6); `docs/open-items.md` has what is still unseen
in game.
