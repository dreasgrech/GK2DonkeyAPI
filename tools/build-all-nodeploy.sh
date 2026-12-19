#!/bin/bash
# A game update's compile check: every project of ours built against the installed game, nothing deployed
# (-p:Deploy=false), one block per project with its errors and the warning/error counts. The repositories are expected
# side by side with this one (GK2DonkeyAPI, GK2QOLMods, GK2ModTestBench; the library builds inside its consumers).
# Usage: bash tools/build-all-nodeploy.sh [output file]   (default: print)
# Written for docs/game-update-27480838.md (2026-12-18); the run of 1.013 used a copy that lived outside the repos.
set -u
here="$(cd "$(dirname "$0")/.." && pwd)"
root="$(dirname "$here")"
for r in GK2DonkeyAPI GK2QOLMods GK2ModTestBench; do
  [ -d "$root/$r" ] || { echo "missing $root/$r: the repositories go side by side" >&2; exit 1; }
done
one() {
  echo "== $1"
  dotnet build "$root/$1" -c Release -p:Deploy=false -nologo -v q 2>&1 \
    | grep -E 'error|warning|Warning\(s\)|Error\(s\)|Build succeeded|FAILED' | sort -u | cut -c1-300 | head -25
}
run() {
  one GK2ModTestBench/src/GK2ModTestBench
  for p in src/GK2DonkeyAPI src/SaddleUp packs/GK2SaddleUpDonkeySkinPack packs/GK2SaddleUpDragonsMountPack \
           packs/GK2SaddleUpCrittersMountPack tools/GK2DonkeyAPI.IntegrationTests tools/GK2PerfRunner \
           tools/GK2ShowcaseDirector tools/GK2AssetProbe tools/GK2DonkeyAPIProbe tools/GK2DonkeyProbe; do
    one "GK2DonkeyAPI/$p"
  done
  for p in "$root"/GK2QOLMods/src/*/*.csproj; do one "GK2QOLMods/${p#"$root"/GK2QOLMods/}"; done
  one GK2QOLMods/tools/GK2QOLMods.Tests
}
if [ $# -ge 1 ]; then
  case "$1" in *"/release/"*|*"/dist/"*) echo "refusing to write into release/ or dist/" >&2; exit 1;; esac
  run > "$1"
  echo "$(grep -c 'Build succeeded' "$1") succeeded, $(grep -c 'Build FAILED' "$1") failed: $1"
else
  run
fi
