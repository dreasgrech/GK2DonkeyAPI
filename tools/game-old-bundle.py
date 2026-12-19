"""Find the bundle that held an asset in an earlier game version, and write its bytes to a file.

Usage: python -P tools/game-old-bundle.py <asset path> <out file> [revision] [game folder]
  asset path   as in the bundles' containers, e.g. Assets/AddressableAssets/Configurations/WgoPartBakedDataCollection.asset
  out file     where the old bundle's bytes go (never inside the game folder)
  revision     of the game folder's git repository (default HEAD~1: the version before the last update)
  game folder  default: <GameDir> in Directory.Build.props

A bundle's name is a hash of its contents, so a changed bundle comes back under a new name and git often cannot pair
the two (game 1.014: 967 deleted / 1,117 added left unpaired). Searched here: the bundles of that revision that are no
longer in the game folder, by the asset paths their AssetBundle object lists. Read-only in the game folder: the old
bundles are read from git's bytes. Written 2026-12-18 to read 1.013.5's baked dock points (docs/game-update-27480838.md).
Needs UnityPy (pip install UnityPy)."""
import os, re, subprocess, sys, warnings

try:
    import UnityPy
except ImportError:
    sys.exit("needs UnityPy: pip install UnityPy")

BUNDLES = "GraveyardKeeper2_Data/StreamingAssets/aa/StandaloneWindows64"


def game_dir():
    props = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Directory.Build.props")
    m = re.search(r"<GameDir[^>]*>([^<]+)</GameDir>", open(props, encoding="utf-8").read())
    if not m:
        sys.exit("no <GameDir> in Directory.Build.props; give the game folder")
    return m.group(1).strip()


def git(game, *args):
    return subprocess.run(["git", "-C", game, *args], check=True, capture_output=True).stdout


def holds(raw, asset):
    try:
        for o in UnityPy.load(raw).objects:
            if o.type.name == "AssetBundle":
                return any(k == asset for k, _ in o.read_typetree().get("m_Container", []))
    except Exception:
        pass
    return False


def main():
    a = sys.argv[1:]
    if len(a) < 2:
        sys.exit(__doc__)
    asset, out = a[0], a[1]
    rev = a[2] if len(a) > 2 else "HEAD~1"
    game = a[3] if len(a) > 3 else game_dir()
    if os.path.abspath(out).lower().startswith(os.path.abspath(game).lower()):
        sys.exit("the out file may not be inside the game folder")
    data = os.path.join(game, "GraveyardKeeper2_Data")
    version = re.search(rb"\d{4}\.\d+\.\d+f\d+", open(os.path.join(data, "globalgamemanagers"), "rb").read(4096))
    if version:
        UnityPy.config.FALLBACK_UNITY_VERSION = version.group().decode()
    warnings.filterwarnings("ignore")
    old = git(game, "ls-tree", "--name-only", rev, BUNDLES + "/").decode().splitlines()
    now = set(git(game, "ls-tree", "--name-only", "HEAD", BUNDLES + "/").decode().splitlines())
    candidates = [p for p in old if p.endswith(".bundle") and p not in now]
    print(f"{len(candidates)} bundles of {rev} are gone from HEAD; searching them for {asset}")
    for i, path in enumerate(candidates):
        raw = git(game, "show", f"{rev}:{path}")
        if holds(raw, asset):
            with open(out, "wb") as f:
                f.write(raw)
            print(f"found in {os.path.basename(path)} ({len(raw)} bytes, {i + 1} searched): written to {out}")
            return
    sys.exit("not found among them (the asset may sit in a bundle whose name did not change: then it is in HEAD)")


if __name__ == "__main__":
    main()
