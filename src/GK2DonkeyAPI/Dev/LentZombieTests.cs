using System;
using System.Collections;
using System.Collections.Generic;
using GK2DonkeyAPI.Api;
using HarmonyLib;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // A zombie on a cart across a save written before game 1.014 and loaded in 1.014 (docs/zombies-on-cart.md §1,
    // docs/game-update-27480838.md "RestoreLostZombieBodies"). The save holds no cart: the zombie rode in the cart's
    // inventory, which no save contains, and was lent to the save as a ground drop at the cart (Mount.LendCargoToSave).
    // At the load the game's one-time save fixer (SaveCodeFixes_Helper.RestoreLostZombieBodies) runs before any cart
    // exists, then the restore takes the item back by the GUID the side file names (Persistence.TakeDropBack).
    //
    // What can't run here: a real save and load. What runs: the fixer itself, over a list of the game's stored zombies
    // swapped for one holding only the test zombie (the player's own are never in its reach; the swap, the fixer, the
    // take-back and the swap back in one frame), never SaveCodeFixes.Apply, never the save's version. Its log lines are
    // read as the game writes them ([SaveFixer]).
    //   B1, a contrast: the zombie on the cart and not lent. The fixer finds it nowhere it looks and drops its item again
    //       (a second copy: why the lend exists); that drop is taken away at once.
    //   B2: the zombie lent as the save has it (a drop at the cart, off the cart's inventory), the spot its zombie last
    //       stood (the fixer's anchor) set: far from the drop (the fixer leaves it), near it and near the cart (moved
    //       onto the anchor, within the old 3 of the cart), near it and farther than 3 from the cart (moved where the old
    //       rule left it on the ground). Each time the restore's take-back with the restore's own arguments, the item
    //       put on the cart as its next view does: back on the cart, exactly one copy anywhere.
    internal static class LentZombieTests
    {
        private static readonly Func<string, string, Vector3, Item> TakeDropBack =
            AccessTools.MethodDelegate<Func<string, string, Vector3, Item>>(AccessTools.Method(typeof(Mount), "TakeDropBack", new[] { typeof(string), typeof(string), typeof(Vector3) }));

        // The fixer over the test zombie alone, its [SaveFixer] log lines (a warning or error with its kind in front).
        private static List<string> RunFixer(ZombieWgoData z)
        {
            var lines = new List<string>();
            Application.LogCallback hear = (msg, stack, type) =>
            {
                if (msg != null && msg.StartsWith("[SaveFixer]", StringComparison.Ordinal)) lines.Add(type == LogType.Log ? msg : type + ": " + msg);
            };
            ZombieSystemData zs = MainGame.ZombieSystemData;
            List<ZombieWgoData> real = zs.zombieDrops;
            Application.logMessageReceived += hear;
            try
            {
                zs.zombieDrops = new List<ZombieWgoData> { z };
                var ctx = new SaveFixContext(MainGame.Instance.GameSave, null);
                SaveCodeFixes_Helper.RestoreLostZombieBodies(ctx);
            }
            finally
            {
                zs.zombieDrops = real;
                Application.logMessageReceived -= hear;
            }
            return lines;
        }

        private static bool HasLine(List<string> lines, string start)
        {
            foreach (string l in lines) if (l.StartsWith(start, StringComparison.Ordinal)) return true;
            return false;
        }

        // The game's own duplicate warnings from building the fixer's index (SaveFixContext.RebuildWgoIndex): the save's,
        // not the test's; said once.
        private static bool duplicatesSaid;

        private static void SayOthers(List<string> lines, string label)
        {
            int dup = 0;
            string first = null;
            foreach (string l in lines)
            {
                if (l.IndexOf("Duplicate uniqueId", StringComparison.Ordinal) < 0) continue;
                dup++;
                if (first == null) first = l;
            }
            if (dup > 0 && !duplicatesSaid)
            {
                duplicatesSaid = true;
                SelfTest.Info($"{label}: the fixer's index of this save's world objects warned {dup} time(s) of an id used twice (the save's own objects, not the test's; the game logs it at a real load of an older save too), first: {first}");
            }
        }

        // Every copy of this zombie anywhere: drops (all scenes, both lists), cart entries, the hands, the bag, the scene list.
        private static string Copies(ZombieWgoData z, Inventory inv, out int drops, out int onCart, out bool sameItem)
        {
            drops = 0;
            List<GameSceneData> scenes = MainGame.WorldData.gameSceneDataList;
            foreach (GameSceneData sd in scenes)
            {
                if (sd == null) continue;
                foreach (DropData d in sd.droppedItems) if (d != null && !d.IsRemoving && d.Item?.UniqueId != null && d.Item.UniqueId.Guid == z.UniqueId.Guid) drops++;
                foreach (DropData d in sd.queuedDrops) if (d != null && !d.IsRemoving && d.Item?.UniqueId != null && d.Item.UniqueId.Guid == z.UniqueId.Guid) drops++;
            }
            onCart = 0;
            sameItem = false;
            foreach (Item it in inv.Data.Inventory)
            {
                if (it == null || it.IsEmpty || it.UniqueId == null || it.UniqueId.Guid != z.UniqueId.Guid) continue;
                onCart++;
                sameItem = ReferenceEquals(it, z.ZombieItem);
            }
            PlayerData pd = MainGame.PlayerData;
            ZombieSystemData zs = MainGame.ZombieSystemData;
            int held = 0, bag = 0, stored = 0, rows = 0;
            foreach (Item it in pd.OverheadItems) if (it != null && it.UniqueId != null && it.UniqueId.Guid == z.UniqueId.Guid) held++;
            foreach (Item it in pd.inventory.Data.Inventory) if (it != null && it.UniqueId != null && it.UniqueId.Guid == z.UniqueId.Guid) bag++;
            foreach (ZombieWgoData s in zs.zombieDrops) if (ReferenceEquals(s, z)) stored++;
            bool onScene = zs.zombieOnSceneWgoIds.Contains(z.UniqueId);
            bool cache = ReferenceEquals(zs.GetZombie(z.UniqueId), z);
            foreach (ZombieRoster.Group g in ZombieRoster.Build())
            {
                foreach (ZombieRoster.Entry e in g.Entries) if (e.Zombie != null && e.Zombie.UniqueId.Guid == z.UniqueId.Guid) rows++;
            }
            bool one = drops == 0 && onCart == 1 && sameItem && held == 0 && bag == 0 && stored == 1 && !onScene && cache && rows == 1;
            return (one ? "one copy: " : "NOT one copy: ") + $"on the cart {onCart} (the zombie's own item {sameItem}), drops {drops}, in the hands {held}, in the bag {bag}, in the game's store {stored}, on a scene {onScene}, its record found by its id {cache}, rows in the Zombie list {rows}";
        }

        private static bool OneCopy(ZombieWgoData z, Inventory inv, out string facts)
        {
            facts = Copies(z, inv, out _, out _, out _);
            return facts.StartsWith("one copy", StringComparison.Ordinal);
        }

        internal static IEnumerator FixerAndTakeBack()
        {
            PlayerData pd = MainGame.PlayerData;
            ZombieSystemData zs = MainGame.ZombieSystemData;
            if (pd == null || zs == null || !Mount.Instance.IsInGame(out _, out GameScene scene))
            {
                SelfTest.Skip("no game loaded");
                yield break;
            }
            if (zs.zombiesWaitingReturn == null)
            {
                SelfTest.Skip("the game has no save fixer for zombie bodies (before 1.014)");
                yield break;
            }
            duplicatesSaid = false;
            MountHandle h = null;
            ZombieWgoData z = null;
            Inventory inv = null;
            string sceneId = scene.Id;
            try
            {
                h = SelfTest.Spawn(SelfTest.Spot(SelfTest.home, 4f) ?? SelfTest.home, true, withCart: true);
                if (h == null)
                {
                    SelfTest.Fail("could not spawn a donkey with a cart");
                    yield break;
                }
                yield return SelfTest.Until(() => h.IsReady && h.I.CargoRig.Inv != null, 6f);
                inv = h.I.CargoRig.Inv;
                if (inv == null)
                {
                    SelfTest.Fail("the test cart has no inventory");
                    yield break;
                }
                z = ZombieListTests.ZombieOnCart(inv, out string how);
                if (z == null)
                {
                    SelfTest.Skip("no test zombie could be put on the cart: " + how);
                    yield break;
                }
                yield return SelfTest.Frames(2);
                string id = z.UniqueId.ToString();

                // B1, the contrast: on the cart, not lent
                List<string> lines = RunFixer(z);
                int recreated = 0;
                DropData again = ZombieListTests.FindDrop(z.UniqueId);
                for (int n = 0; again != null && n < 4; n++)
                {
                    recreated++;
                    MainGame.Instance.dropSystem.RemoveDrop(again, again.WorldId); // the second copy, before any frame passes
                    again = ZombieListTests.FindDrop(z.UniqueId);
                }
                SayOthers(lines, "B1");
                bool b1 = HasLine(lines, $"[SaveFixer] Zombie [{id}] had no body anywhere, dropped [{z.ZombieItem.id}] again at [{z.WorldId}]")
                    && HasLine(lines, "[SaveFixer] RestoreLostZombieBodies: returned 0 body(ies), recreated 1") && recreated == 1;
                SelfTest.Check(b1, $"contrast B1 (the game's fixer, a zombie on a cart that was NOT lent to the save): it finds the zombie nowhere and drops its item again, a second copy ({recreated} drop(s) made, taken away at once); the fixer said: {(lines.Count == 0 ? "nothing" : string.Join(" | ", lines))}");
                yield return SelfTest.Frames(2);
                SelfTest.Check(OneCopy(z, inv, out string facts1), "after B1 the test zombie is on the cart once: " + facts1);

                foreach (string c in new[] { "far", "near-in", "near-out" })
                {
                    yield return LendCase(c, h, z, inv, sceneId);
                    if (SelfTest.abort) yield break;
                }
            }
            finally
            {
                try
                {
                    ZombieListTests.RemoveTestZombie(z, inv);
                }
                catch (Exception e)
                {
                    SelfTest.Warn("removing the test zombie failed: " + e.Message);
                }
                h?.Remove();
            }
        }

        // One B2 case: lent, the anchor set, the fixer, the take-back, all in one frame; the checks after.
        private static IEnumerator LendCase(string label, MountHandle h, ZombieWgoData z, Inventory inv, string sceneId)
        {
            if (!OneCopy(z, inv, out string start))
            {
                SelfTest.Fail($"B2 {label}: the test zombie is not on the cart once before the case ({start}); the case is left out");
                yield break;
            }
            Mount.Instance i = h.I;
            Vector3 root = i.Position, cart = i.CartPoint();
            Item item = z.ZombieItem;

            // the lend, as Mount.LendCargoToSave writes it into the save: a drop at the cart, the same Item
            if (!MainGame.Instance.dropSystem.DropItem(item, i.SceneId, cart))
            {
                SelfTest.Fail($"B2 {label}: the game refused the drop at the cart");
                yield break;
            }
            GameSceneData sd = MainGame.WorldData.GetGameSceneDataById(i.SceneId);
            DropData lent = sd.droppedItems.Find(x => ReferenceEquals(x.Item, item)) ?? sd.queuedDrops.Find(x => ReferenceEquals(x.Item, item));
            if (lent == null)
            {
                SelfTest.Fail($"B2 {label}: the lent drop holds a copy, not the zombie's own item");
                yield break;
            }
            Vector3 dp = lent.Position;

            // the spot its zombie last stood (the fixer's anchor), measured against the drop and the cart's root
            Func<Vector3, bool> fits;
            float[] rings;
            if (label == "far")
            {
                fits = p => SelfTest.Flat(p, dp) > 4.6f;
                rings = new[] { 6f, 8f, 10f };
            }
            else if (label == "near-in")
            {
                fits = p => SelfTest.Flat(p, dp) <= 3.4f && SelfTest.Flat(p, dp) >= 0.6f && SelfTest.Flat(p, root) <= 2.4f;
                rings = new[] { 1f, 1.6f, 2.2f };
            }
            else
            {
                fits = p => SelfTest.Flat(p, dp) <= 3.4f && SelfTest.Flat(p, root) >= 3.6f;
                rings = new[] { 2.6f, 3f, 3.3f };
            }
            Vector3? anchor = null;
            foreach (float r in rings)
            {
                anchor = SelfTest.Spot(label == "near-in" ? root : dp, r, fits);
                if (anchor != null) break;
            }
            if (anchor == null)
            {
                MainGame.Instance.dropSystem.RemoveDrop(lent, i.SceneId); // back on the cart as it was (it never left the inventory yet)
                SelfTest.Skip($"B2 {label}: no free spot with ground where this case needs the zombie's last spot (drop at {dp:F1}, the cart's root at {root:F1})");
                yield break;
            }
            string anchorWorld = z.WorldId;
            Vector3 anchorWas = z.Position;
            float toDrop = SelfTest.Flat(anchor.Value, dp), toRoot = SelfTest.Flat(anchor.Value, root);

            // the load: no cart holds it (off the inventory), the fixer, then the restore's take-back with its own
            // arguments (the cart's scene, the GUID as the side file writes it, the cart's root), all in this frame
            string guid = lent.Item.UniqueId.Id;
            if (!inv.RemoveItemFromInventoryByUID(item))
            {
                MainGame.Instance.dropSystem.RemoveDrop(lent, i.SceneId);
                SelfTest.Fail($"B2 {label}: the zombie wouldn't come off the cart's inventory for the load's state");
                yield break;
            }
            z.WorldId = i.SceneId;
            z.Position = anchor.Value;
            List<string> lines = RunFixer(z);
            DropData found = ZombieListTests.FindDrop(z.UniqueId);
            bool queued = found != null && MainGame.WorldData.GetGameSceneDataById(found.WorldId).queuedDrops.Contains(found);
            string state = found == null ? "no drop of it" : $"its drop {(queued ? "queued" : "on the ground")} in {found.WorldId} at {found.Position:F2}, {SelfTest.Flat(found.Position, root):F2} from the cart's root";
            Item back = TakeDropBack(i.SceneId, guid, root);
            if (back != null && inv.AddItemToInventory(back)) HeadReroute.RelinkZombie(inv, back, "a self-test"); // as the cart's next view takes it (Cargo.Rig.Attach)
            z.WorldId = anchorWorld;
            z.Position = anchorWas;

            SayOthers(lines, "B2 " + label);
            string said = lines.Count == 0 ? "nothing" : string.Join(" | ", lines);
            string bodyLine = $"[SaveFixer] Body of zombie [{z.UniqueId}] lies next to the spot its zombie was left: [{i.SceneId}]";
            bool fixerAsExpected = label == "far"
                ? !HasLine(lines, "[SaveFixer] Body of zombie") && !HasLine(lines, "[SaveFixer] Zombie [") && !HasLine(lines, "[SaveFixer] RestoreLostZombieBodies")
                    && found != null && ReferenceEquals(found, lent) && SelfTest.Flat(found.Position, dp) < 0.01f
                : HasLine(lines, bodyLine) && HasLine(lines, "[SaveFixer] RestoreLostZombieBodies: returned 1 body(ies), recreated 0")
                    && found != null && queued && SelfTest.Flat(found.Position, anchor.Value) < 0.01f;
            SelfTest.Info($"B2 {label}: the lent drop at {dp:F2} ({SelfTest.Flat(dp, root):F2} from the cart's root {root:F2}, the cart's body {cart:F2}); the zombie's last spot {anchor.Value:F2}, {toDrop:F2} from the drop and {toRoot:F2} from the root; after the fixer {state}");
            SelfTest.Check(fixerAsExpected, label == "far"
                ? $"B2 far: the fixer leaves a lent zombie lying more than 4 from its zombie's last spot ({toDrop:F2}) where it is, and says nothing of it; it said: {said}"
                : $"B2 {label}: the fixer moves the lent zombie lying {toDrop:F2} from its zombie's last spot onto that spot, queued ({toRoot:F2} from the cart's root{(label == "near-out" ? ", past the old 3" : ", within the old 3")}); it said: {said}");
            yield return SelfTest.Frames(3);
            bool ok = OneCopy(z, inv, out string facts);
            SelfTest.Check(back != null && ReferenceEquals(back, item) && ok,
                $"B2 {label}: the restore's take-back (Persistence.TakeDropBack by the side file's GUID) took {(back == null ? "NOTHING (it stays on the ground)" : ReferenceEquals(back, item) ? "the zombie's own item" : "ANOTHER item")} back onto the cart: {facts}");
            if (back == null)
            {
                // the old rule's outcome: the zombie on the ground; back on the cart for the next case
                DropData d = ZombieListTests.FindDrop(z.UniqueId);
                if (d != null) MainGame.Instance.dropSystem.RemoveDrop(d, d.WorldId);
                if (inv.AddItemToInventory(item)) HeadReroute.RelinkZombie(inv, item, "a self-test");
                yield return SelfTest.Frames(2);
            }
        }
    }
}
