using System;
using System.Collections;
using System.Collections.Generic;
using GK2DonkeyAPI.Api;
using HarmonyLib;
using LazyBearTechnology;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // The game's Zombie list (game 1.014) and a zombie on a cart (ZombieListCart.cs; docs/game-update-27480838.md change
    // 2). A test zombie on a test cart: its row in the list (the cart's area, the mount's name on the workstation line,
    // no return button), and the delivery's drop of the waiting zombies run with only it waiting (the game's waiting
    // list set aside and put back): it stays on the cart, no ground drop of it, and it left the waiting list.
    //
    // The list's Follow arrow over the cart (ZombieListCart, the user's choice 2026-12-19): the test zombie followed the
    // list's way (ZombieRoster.ToggleTrack, what its Follow button calls), the arrow read from the bubble the game shows
    // under the cart view's id (UIObjectBubbleManager.TryGetDisplayedBubble, its widget data list); the cart moved, the
    // zombie set down (the arrow on its drop, as the game draws it) and put back on the way the restore does (no game
    // pickup, which would end the Follow), the Follow ended; the game's followed list put back exactly.
    internal static class ZombieListTests
    {
        // The widget data a bubble was built from (UIWidgetContainer's own list; the game sets it on every build).
        private static readonly AccessTools.FieldRef<UIWidgetContainer, List<LazyWidgetDataBase>> BubbleData =
            AccessTools.FieldRefAccess<UIWidgetContainer, List<LazyWidgetDataBase>>("dataList");

        // The bubble the game shows under this id holds the Follow arrow.
        internal static bool ArrowOn(SGuid id, out UIObjectBubble bubble)
        {
            bubble = null;
            UIObjectBubbleManager m = UIObjectBubbleManager.Instance;
            if (m == null || SGuid.IsNullOrEmpty(id) || !m.TryGetDisplayedBubble(id, out bubble) || bubble == null) return false;
            List<LazyWidgetDataBase> l = BubbleData(bubble);
            if (l == null) return false;
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i] is UIZombieTrackArrowWidgetData) return true;
            }
            return false;
        }

        internal static bool ArrowOn(SGuid id) => ArrowOn(id, out _);

        // A test zombie made and put on this cart's inventory as the scenarios here do (its ground drop taken away first,
        // the add relinked): null with the reason when none could be made or it didn't go on.
        internal static ZombieWgoData ZombieOnCart(Inventory inv, out string how)
        {
            PlayerData pd = MainGame.PlayerData;
            ZombieSystemData zs = MainGame.ZombieSystemData;
            Item body = CarryProbe.NewZombieBody(out how);
            if (body == null) return null;
            ZombieWgoData z = zs.CreateZombieDrop("zombie", pd.position.Value, pd.currentGameSceneId, body);
            DropData lying = FindDrop(z.ZombieItem.UniqueId);
            if (lying != null) MainGame.Instance.dropSystem.RemoveDrop(lying, lying.WorldId);
            if (!inv.AddItemToInventory(z.ZombieItem))
            {
                how += "; the cart refused it";
                zs.RemoveZombie(z.UniqueId);
                return null;
            }
            HeadReroute.RelinkZombie(inv, z.ZombieItem, "a self-test");
            return z;
        }

        // The test zombie's item off the cart (before the cart goes: removed with it, the item would go), off the ground,
        // and the zombie out of the game's store.
        internal static void RemoveTestZombie(ZombieWgoData z, Inventory inv)
        {
            if (z == null) return;
            if (inv != null && inv.Data != null)
            {
                foreach (Item it in new List<Item>(inv.Data.Inventory))
                {
                    if (it != null && !it.IsEmpty && it.UniqueId != null && it.UniqueId.Guid == z.UniqueId.Guid) inv.RemoveItemFromInventoryByUID(it);
                }
            }
            DropData d = FindDrop(z.UniqueId);
            for (int n = 0; d != null && n < 4; n++)
            {
                MainGame.Instance.dropSystem.RemoveDrop(d, d.WorldId);
                d = FindDrop(z.UniqueId);
            }
            MainGame.ZombieSystemData.RemoveZombie(z.UniqueId);
        }

        // The game's followed zombies as they were: the list exactly, and every zombie whose follow changed redrawn the
        // game's way (RefreshVisual), so no arrow stays.
        internal static void PutTrackedBack(List<SGuid> kept)
        {
            ZombieSystemData zs = MainGame.ZombieSystemData;
            if (zs?.trackedZombies == null || kept == null) return;
            var changed = new List<SGuid>();
            foreach (SGuid g in zs.trackedZombies) if (!kept.Contains(g)) changed.Add(g);
            foreach (SGuid g in kept) if (!zs.trackedZombies.Contains(g)) changed.Add(g);
            bool same = changed.Count == 0 && zs.trackedZombies.Count == kept.Count;
            for (int i = 0; same && i < kept.Count; i++) same = zs.trackedZombies[i] == kept[i];
            if (same) return;
            zs.trackedZombies.Clear();
            zs.trackedZombies.AddRange(kept);
            foreach (SGuid g in changed)
            {
                ZombieWgoData z = zs.GetZombie(g);
                if (z != null) ZombieRoster.RefreshVisual(z);
            }
        }
        // A drop of this item anywhere, as the game's own save fixer looks (every scene's dropped and queued drops).
        internal static DropData FindDrop(SGuid id)
        {
            List<GameSceneData> scenes = MainGame.WorldData?.gameSceneDataList;
            if (scenes == null) return null;
            for (int i = 0; i < scenes.Count; i++)
            {
                DropData d = scenes[i]?.FindDrop(id);
                if (d != null) return d;
            }
            return null;
        }

        internal static IEnumerator CartZombieInTheList()
        {
            PlayerData pd = MainGame.PlayerData;
            ZombieSystemData zs = MainGame.ZombieSystemData;
            if (pd == null || zs == null)
            {
                SelfTest.Skip("no game loaded");
                yield break;
            }
            if (zs.zombiesWaitingReturn == null)
            {
                SelfTest.Skip("the game has no waiting list (before 1.014)");
                yield break;
            }
            MountHandle h = null;
            ZombieWgoData z = null;
            Inventory inv = null;
            List<SGuid> keptWaiting = null;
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
                Item body = CarryProbe.NewZombieBody(out string how);
                if (body == null)
                {
                    SelfTest.Skip("no body definition to make a zombie from");
                    yield break;
                }
                z = zs.CreateZombieDrop("zombie", pd.position.Value, pd.currentGameSceneId, body);
                // the game's drop of the new zombie taken off the ground before it goes on the cart, as a pickup would
                DropData lying = FindDrop(z.ZombieItem.UniqueId);
                if (lying != null) MainGame.Instance.dropSystem.RemoveDrop(lying, lying.WorldId);
                bool added = inv.AddItemToInventory(z.ZombieItem);
                if (added) HeadReroute.RelinkZombie(inv, z.ZombieItem, "a self-test");
                SelfTest.Check(added && ZombieListCart.CartOf(z.UniqueId) == h.I, $"a test zombie on the test cart (made from {how}), found there by the list's guard");
                if (!added) yield break;

                // the row
                ZombieRoster.Entry row = null;
                foreach (ZombieRoster.Group g in ZombieRoster.Build())
                {
                    foreach (ZombieRoster.Entry e in g.Entries)
                    {
                        if (e.Zombie != null && e.Zombie.UniqueId.Guid == z.UniqueId.Guid) row = e;
                    }
                }
                SelfTest.Check(row != null && row.AtWorkbench && !string.IsNullOrEmpty(row.WorkbenchName) && row.WorkbenchIcon == null
                        && row.ReturnState == ZombieRoster.ReturnButtonState.Inactive,
                    row == null ? "the cart zombie is in the Zombie list (it is not)"
                        : $"the cart zombie's row: workstation line '{row.WorkbenchName}' (shown {row.AtWorkbench}), no icon ({row.WorkbenchIcon == null}), no return button ({row.ReturnState}), area {(row.Zone != null ? row.Zone.id : "none, the world group")}");

                // the guard: only the test zombie waiting, the delivery's drop run at the keeper
                keptWaiting = new List<SGuid>(zs.zombiesWaitingReturn);
                zs.zombiesWaitingReturn.Clear();
                zs.zombiesWaitingReturn.Add(z.UniqueId);
                ZombieRoster.DropWaitingAt(pd.currentGameSceneId, pd.position.Value);
                yield return SelfTest.Frames(2);
                bool stillWaiting = zs.zombiesWaitingReturn.Contains(z.UniqueId);
                DropData dropped = FindDrop(z.ZombieItem.UniqueId);
                SelfTest.Check(!stillWaiting && dropped == null && ZombieListCart.CartOf(z.UniqueId) == h.I,
                    $"the delivery's drop with the cart zombie waiting: off the waiting list ({!stillWaiting}), no drop of it on the ground ({dropped == null}), still on the cart ({ZombieListCart.CartOf(z.UniqueId) == h.I})");
                if (dropped != null) MainGame.Instance.dropSystem.RemoveDrop(dropped, dropped.WorldId); // the second copy, had the guard failed
            }
            finally
            {
                if (keptWaiting != null)
                {
                    zs.zombiesWaitingReturn.Clear();
                    zs.zombiesWaitingReturn.AddRange(keptWaiting); // the player's own waiting zombies, as they were
                }
                // the zombie off the cart and gone before the donkey (removed with its cart, the item would go and leave
                // the zombie without it)
                try
                {
                    if (z != null)
                    {
                        if (inv != null)
                        {
                            foreach (Item it in new List<Item>(inv.Data.Inventory))
                            {
                                if (it != null && !it.IsEmpty && it.UniqueId.Guid == z.UniqueId.Guid) inv.RemoveItemFromInventoryByUID(it);
                            }
                        }
                        zs.RemoveZombie(z.UniqueId);
                    }
                }
                catch (Exception e)
                {
                    SelfTest.Warn("removing the test zombie failed: " + e.Message);
                }
                h?.Remove();
            }
        }

        // Where the bubble stands, for the INFO lines: its world point against the cart's body and the donkey's hint point.
        private static string Where(Mount.Instance i, Wgo view)
        {
            Vector3 b = view.BubbleDrawablePosition, c = i.CartPoint(), r = i.Position;
            return $"the bubble at {b:F2}: {SelfTest.Flat(b, c):F2} across the ground from the cart's body {c:F2} (height {b.y - c.y:F2} above it), {SelfTest.Flat(b, r):F2} from the donkey's root {r:F2}; {(i.HasDonkey ? "a donkey with a cart" : "a cart alone")}";
        }

        internal static IEnumerator FollowArrowOverTheCart()
        {
            PlayerData pd = MainGame.PlayerData;
            ZombieSystemData zs = MainGame.ZombieSystemData;
            if (pd == null || zs == null || UIObjectBubbleManager.Instance == null)
            {
                SelfTest.Skip("no game loaded");
                yield break;
            }
            if (zs.trackedZombies == null)
            {
                SelfTest.Skip("the game has no followed zombies (before 1.014)");
                yield break;
            }
            var keptTracked = new List<SGuid>(zs.trackedZombies);
            if (keptTracked.Count > 0) SelfTest.Info($"the player follows {keptTracked.Count} zombie(s) of their own; the list is put back as it is");
            MountHandle h = null;
            ZombieWgoData z = null;
            Inventory inv = null;
            SGuid cartId = null;
            try
            {
                h = SelfTest.Spawn(SelfTest.Spot(SelfTest.home, 4f) ?? SelfTest.home, true, withCart: true);
                if (h == null)
                {
                    SelfTest.Fail("could not spawn a donkey with a cart");
                    yield break;
                }
                yield return SelfTest.Until(() => h.IsReady && h.I.CargoRig.Inv != null && h.I.Donkey != null, 6f);
                inv = h.I.CargoRig.Inv;
                Wgo view = h.I.Donkey;
                if (inv == null || view == null || view.Data == null)
                {
                    SelfTest.Fail("the test cart has no view or no inventory");
                    yield break;
                }
                cartId = view.Data.UniqueId;
                z = ZombieOnCart(inv, out string how);
                if (z == null)
                {
                    SelfTest.Skip("no test zombie could be put on the cart: " + how);
                    yield break;
                }
                yield return SelfTest.Frames(3);
                bool before = ArrowOn(cartId) || ZombieRoster.ShouldDrawTrackArrowOn(view.Data);
                SelfTest.Check(!before && !ZombieRoster.IsTracked(z.UniqueId), $"a test zombie (made from {how}) on the cart, not followed: no arrow over the cart ({(before ? "ONE SHOWS" : "none")})");

                // followed, as the list's Follow does
                ZombieRoster.ToggleTrack(z);
                yield return SelfTest.Until(() => ArrowOn(cartId), 3f);
                bool shown = ArrowOn(cartId, out UIObjectBubble bubble);
                bool asks = ZombieRoster.ShouldDrawTrackArrowOn(view.Data);
                SelfTest.Check(ZombieRoster.IsTracked(z.UniqueId) && asks && shown && bubble != null && ReferenceEquals(bubble.Target, view),
                    $"followed (ZombieRoster.ToggleTrack): the game asks for the arrow on the cart's view ({asks}), the bubble under the cart's id shows it ({shown}), drawn for the cart's view ({bubble != null && ReferenceEquals(bubble.Target, view)})");
                if (!shown) yield break;
                SelfTest.Info("over the standing cart: " + Where(h.I, view));

                // the cart moved: the bubble goes with it
                Vector3 from = h.I.Position, bubbleFrom = view.BubbleDrawablePosition;
                Vector3? to = SelfTest.Spot(from, 3f);
                if (to == null)
                {
                    SelfTest.Info("no free spot 3 from the cart: the move check is left out");
                }
                else
                {
                    h.MoveTo(to.Value);
                    yield return SelfTest.Until(() => view && SelfTest.Flat(view.transform.position, h.I.Position) < 0.05f && SelfTest.Flat(h.I.Position, from) > 1f, 3f);
                    yield return SelfTest.Frames(3);
                    Vector3 moved = h.I.Position - from, bubbleMoved = view.BubbleDrawablePosition - bubbleFrom;
                    bool still = ArrowOn(cartId, out bubble);
                    float off = bubble != null ? Vector2.Distance(bubble.transform.position, CameraSystem.WorldToScreenPoint(view.BubbleDrawablePosition)) : -1f;
                    SelfTest.Check(still && SelfTest.Flat(moved, bubbleMoved) < 0.3f && off >= 0f && off < 3f,
                        $"the cart moved {SelfTest.Flat(moved, Vector3.zero):F2}: the arrow still over it ({still}), its point moved {SelfTest.Flat(bubbleMoved, Vector3.zero):F2} ({SelfTest.Flat(moved, bubbleMoved):F2} from the cart's move), drawn {off:F1} px from that point on screen");
                }

                // set down: the arrow on the drop, as the game draws a followed zombie lying on the ground
                int down = h.SetDownCargo();
                DropData drop = FindDrop(z.UniqueId);
                yield return SelfTest.Until(() => ArrowOn(z.UniqueId) && !ArrowOn(cartId), 5f);
                bool onDrop = ArrowOn(z.UniqueId), onCart = ArrowOn(cartId);
                SelfTest.Check(down == 1 && drop != null && onDrop && !onCart && ZombieRoster.IsTracked(z.UniqueId),
                    $"set down at the cart ({down} item(s), a drop of it {(drop != null ? "at " + drop.Position.ToString("F1") : "NONE")}): the arrow on the drop ({onDrop}), none over the cart ({!onCart}), still followed ({ZombieRoster.IsTracked(z.UniqueId)})");
                if (drop == null) yield break;

                // back on the cart the way the restore takes it (no game pickup, which ends a Follow): the arrow back over the cart
                MainGame.Instance.dropSystem.RemoveDrop(drop, drop.WorldId);
                bool back = inv.AddItemToInventory(z.ZombieItem);
                if (back) HeadReroute.RelinkZombie(inv, z.ZombieItem, "a self-test");
                yield return SelfTest.Until(() => ArrowOn(cartId) && !ArrowOn(z.UniqueId), 3f);
                onCart = ArrowOn(cartId);
                onDrop = ArrowOn(z.UniqueId);
                SelfTest.Check(back && onCart && !onDrop && ZombieListCart.CartOf(z.UniqueId) == h.I,
                    $"taken off the ground onto the cart again: on the cart ({back && ZombieListCart.CartOf(z.UniqueId) == h.I}), the arrow over the cart ({onCart}), none left on the ground ({!onDrop})");

                // the Follow ended: no arrow anywhere
                ZombieRoster.ToggleTrack(z);
                yield return SelfTest.Until(() => !ArrowOn(cartId), 3f);
                onCart = ArrowOn(cartId);
                asks = ZombieRoster.ShouldDrawTrackArrowOn(view.Data);
                SelfTest.Check(!ZombieRoster.IsTracked(z.UniqueId) && !onCart && !asks,
                    $"the Follow ended: not followed ({!ZombieRoster.IsTracked(z.UniqueId)}), no arrow over the cart ({!onCart}), the game no longer asks for one ({!asks})");

                // followed again, then the cart removed with the zombie aboard (it is set down where the cart stood): no
                // bubble left under the gone view's id
                ZombieRoster.ToggleTrack(z);
                yield return SelfTest.Until(() => ArrowOn(cartId), 3f);
                bool again = ArrowOn(cartId);
                h.Remove();
                h = null;
                inv = null;
                yield return SelfTest.Frames(3);
                UIObjectBubbleManager m = UIObjectBubbleManager.Instance;
                bool left = m != null && m.TryGetDisplayedBubble(cartId, out _);
                DropData setDown = FindDrop(z.UniqueId);
                SelfTest.Check(again && !left && setDown != null,
                    $"followed again with the arrow over the cart ({again}), the cart removed: no bubble left under its view's id ({!left}), the zombie set down where it stood ({setDown != null})");
            }
            finally
            {
                // the Follow off the game's way first (its redraw), then the zombie and the cart, then the list exactly
                try
                {
                    if (z != null && ZombieRoster.IsTracked(z.UniqueId)) ZombieRoster.ClearTrack(z.UniqueId);
                    RemoveTestZombie(z, inv);
                }
                catch (Exception e)
                {
                    SelfTest.Warn("removing the test zombie failed: " + e.Message);
                }
                h?.Remove();
                PutTrackedBack(keptTracked);
                bool same = zs.trackedZombies.Count == keptTracked.Count;
                for (int i = 0; same && i < keptTracked.Count; i++) same = zs.trackedZombies[i] == keptTracked[i];
                SelfTest.Check(same, $"the game's followed zombies as they were ({zs.trackedZombies.Count} followed, {keptTracked.Count} before)");
            }
        }
    }
}
