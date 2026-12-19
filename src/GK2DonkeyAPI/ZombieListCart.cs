using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // The game's Zombie list (game 1.014, ZombieRoster) and zombies on our carts (docs/game-update-27480838.md, change 2;
    // the user, 2026-12-18: "at the cart's place").
    //
    // The list finds a zombie on a scene, in the keeper's hands or bag, in a world object's inventory, or on the ground.
    // A zombie on a cart is none of these (its item is in the cart's own inventory, its record in the game's store), so
    // the list called it "nowhere" and offered "bring back with the next delivery", and the delivery would then drop the
    // zombie's item while the cart still held it: one zombie in two places.
    //
    // Two parts. The guard: before the delivery drops the waiting zombies (ZombieRoster.DropWaitingAt, run by the
    // delivery donkey's script), every one that is on a cart leaves the waiting list; whatever way it got there (the
    // game's own pickups cancel a return, a few of ours don't), it is never dropped a second time. The row: a zombie
    // on a cart is listed in the area where the cart stands, with the mount's name on its workstation line (the name the
    // owner gave it, else the mount's own name; a cart standing alone "Cargo cart"), no icon, and no return button.
    // Nothing of the game's own lookups by object id (a text key and an icon from the donkey's id would show a raw id
    // and log an error for a pack's mount).
    //
    // The list's Follow (ZombieRoster.ToggleTrack, the game's trackedZombies) draws an arrow over the followed zombie:
    // its drop's bubble (DropView.GetWidgetData) or its world object's (Wgo.GetWidgetData asks ShouldDrawTrackArrowOn).
    // A zombie on a cart is neither, so the user chose (2026-12-19) "arrow over the cart": the cart's view is the game's
    // Wgo of a temporary WgoData whose inventory holds the cargo (Cargo.Rig.Attach), so ShouldDrawTrackArrowOn answers
    // true for it while a followed zombie is in that inventory, and the cart's bubble is asked again whenever that can
    // change: the follow switched (RefreshVisual, which the game calls for it), the cargo changed or the cart got a new
    // view (Cargo.Rig: Redraw), and the view gone (Cargo.Rig.Detach: Hide, or the bubble would stay where it was).
    internal static class ZombieListCart
    {
        // The game's own area finder for a place (private; one method of that name).
        private static readonly Func<string, Vector3, WorldZoneData> FindZone =
            AccessTools.MethodDelegate<Func<string, Vector3, WorldZoneData>>(AccessTools.Method(typeof(ZombieRoster), "FindZone"));

        // The cart holding this zombie's item, or null. A handful of carts with a few items each: a plain walk.
        internal static Mount.Instance CartOf(SGuid zombieId)
        {
            if (SGuid.IsNullOrEmpty(zombieId)) return null;
            List<Mount.Instance> all = Mount.All;
            for (int i = 0; i < all.Count; i++)
            {
                Inventory inv = all[i]?.CargoRig?.Inv;
                List<Item> items = inv?.Data?.Inventory;
                if (items == null) continue;
                for (int j = 0; j < items.Count; j++)
                {
                    Item it = items[j];
                    if (it != null && !it.IsEmpty && it.UniqueId != null && it.UniqueId.Guid == zombieId.Guid) return all[i];
                }
            }
            return null;
        }

        // A followed zombie is in this cart view's inventory (data: the Wgo data ShouldDrawTrackArrowOn is asked for). Only
        // our carts' views: the cargo inventory of a cart with a view is its Wgo's data's (Cargo.Rig.DonkeyData).
        internal static bool FollowedOnCart(WgoData data)
        {
            List<SGuid> tracked = MainGame.ZombieSystemData?.trackedZombies;
            if (data == null || tracked == null || tracked.Count == 0) return false;
            List<Mount.Instance> all = Mount.All;
            for (int i = 0; i < all.Count; i++)
            {
                Cargo.Rig rig = all[i]?.CargoRig;
                if (rig == null || !ReferenceEquals(rig.DonkeyData, data)) continue;
                List<Item> items = rig.Inv?.Data?.Inventory;
                if (items == null) return false;
                for (int j = 0; j < items.Count; j++)
                {
                    Item it = items[j];
                    if (it != null && !it.IsEmpty && it.UniqueId != null && ZombieRoster.IsTracked(it.UniqueId)) return true;
                }
                return false;
            }
            return false;
        }

        // The cart view's bubble asked again (the game builds it at its next LateUpdate from Wgo.GetWidgetData): while
        // any zombie is followed, or while the view shows a bubble (the follow just ended, the zombie just left). Wgo
        // .DrawWidgets does nothing for a view the game counts as not visible; it draws the bubble itself when the view
        // becomes visible (Wgo.RefreshVisualsNow).
        internal static void Redraw(Wgo view)
        {
            try
            {
                if (view == null || !view || view.Data == null) return;
                List<SGuid> tracked = MainGame.ZombieSystemData?.trackedZombies;
                UIObjectBubbleManager m = UIObjectBubbleManager.Instance;
                bool any = tracked != null && tracked.Count > 0;
                if (!any && (m == null || !m.TryGetDisplayedBubble(view.Data.UniqueId, out _))) return;
                view.DrawWidgets();
            }
            catch (Exception e)
            {
                if (!warnedRedraw)
                {
                    warnedRedraw = true;
                    Plugin.Log.LogWarning($"Zombie list: the Follow arrow over a cart could not be drawn again; it may show late or stay after the zombie left. {e.GetType().Name}: {e.Message}");
                }
            }
        }

        private static bool warnedRedraw, warnedArrow;

        // The cart's view goes (released, destroyed, a new view for the same cart): its bubble with it. The game's own
        // despawn hides a view's bubble (Wgo.DespawnAfterDataWasRemoved); our views are destroyed directly. The manager's
        // Hide also drops a request still waiting for its LateUpdate, which would otherwise make a bubble for the view in
        // the frame it is destroyed (Destroy waits for the frame's end).
        internal static void Hide(Wgo view)
        {
            try
            {
                if (view == null || !view || view.Data == null) return;
                UIObjectBubbleManager m = UIObjectBubbleManager.Instance;
                if (m != null) m.Hide(view);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Zombie list: the bubble over a cart that went could not be taken away; an arrow may stay where the cart was until the next scene. {e.GetType().Name}: {e.Message}");
            }
        }

        // The workstation line of a cart zombie's row.
        private static string CartLine(Mount.Instance cart)
        {
            if (!string.IsNullOrEmpty(cart.DisplayName)) return cart.DisplayName;
            if (!cart.HasDonkey) return UiWords.CargoCart.Text;
            return Catalog.NameTerm(cart.LooksRig?.MountNow).Text;
        }

        [HarmonyPatch(typeof(ZombieRoster), nameof(ZombieRoster.DropWaitingAt))]
        internal static class ZombieRoster_DropWaitingAt_Patch
        {
            private static void Prefix()
            {
                try
                {
                    List<SGuid> waiting = MainGame.ZombieSystemData?.zombiesWaitingReturn;
                    if (waiting == null) return;
                    for (int i = waiting.Count - 1; i >= 0; i--)
                    {
                        Mount.Instance cart = CartOf(waiting[i]);
                        if (cart == null) continue;
                        Plugin.Log.LogInfo($"Zombie list: zombie {waiting[i]} is on {cart.Describe()}; it stays there and is not brought back with the delivery (it would have been dropped a second time).");
                        waiting.RemoveAt(i);
                    }
                }
                catch (Exception e)
                {
                    // the game's own drop runs; the cart's zombie could then be dropped too: said plainly
                    Plugin.Log.LogWarning($"Zombie list: checking the waiting zombies for ones on a cart failed; a zombie on a cart may be dropped by the delivery as well. {e.GetType().Name}: {e.Message}");
                }
            }
        }

        // ZombieRoster.Describe(zombie, snapshot): one row of the list. Private, one method of that name.
        [HarmonyPatch(typeof(ZombieRoster), "Describe")]
        internal static class ZombieRoster_Describe_Patch
        {
            private static void Postfix(ZombieWgoData zombie, ZombieRoster.Entry __result)
            {
                if (zombie == null || __result == null) return;
                try
                {
                    Mount.Instance cart = CartOf(zombie.UniqueId);
                    if (cart == null) return;
                    __result.Zone = FindZone(cart.SceneId, cart.Position);
                    __result.AtWorkbench = true;
                    __result.WorkbenchName = CartLine(cart);
                    __result.WorkbenchIcon = null;
                    __result.ReturnState = ZombieRoster.ReturnButtonState.Inactive;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Zombie list: the row of zombie {zombie.UniqueId} on a cart could not be filled in; the list shows it as the game sees it (the delivery won't drop it). {e.GetType().Name}: {e.Message}");
                }
            }
        }

        // ZombieRoster.ShouldDrawTrackArrowOn(wgo): asked by every world object's widget build (Wgo.GetWidgetData). The
        // game's answer stands when it is yes; ours only for a temporary object (the game's own are not), so the rest pay
        // one field read.
        [HarmonyPatch(typeof(ZombieRoster), nameof(ZombieRoster.ShouldDrawTrackArrowOn))]
        internal static class ZombieRoster_ShouldDrawTrackArrowOn_Patch
        {
            private static void Postfix(WgoData wgo, ref bool __result)
            {
                if (__result || wgo == null || !wgo.isTempObject) return;
                try
                {
                    __result = FollowedOnCart(wgo);
                }
                catch (Exception e)
                {
                    if (!warnedArrow)
                    {
                        warnedArrow = true;
                        Plugin.Log.LogWarning($"Zombie list: whether a followed zombie is on a cart could not be read; no arrow over the cart. {e.GetType().Name}: {e.Message}");
                    }
                }
            }
        }

        // ZombieRoster.RefreshVisual(zombie): the game redraws the followed zombie's own bubbles after the follow changed
        // (ToggleTrack, and RemoveTrack with a zombie that may be gone: null). A zombie on a cart: the cart's.
        [HarmonyPatch(typeof(ZombieRoster), nameof(ZombieRoster.RefreshVisual))]
        internal static class ZombieRoster_RefreshVisual_Patch
        {
            private static void Postfix(ZombieWgoData zombie)
            {
                if (zombie == null) return;
                try
                {
                    Mount.Instance cart = CartOf(zombie.UniqueId);
                    if (cart != null) Redraw(cart.Donkey);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Zombie list: the cart of zombie {zombie.UniqueId} could not be drawn again after its Follow changed; its arrow may show late. {e.GetType().Name}: {e.Message}");
                }
            }
        }
    }
}
