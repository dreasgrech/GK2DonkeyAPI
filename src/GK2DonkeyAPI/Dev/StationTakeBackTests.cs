using System;
using System.Collections;
using System.Collections.Generic;
using GK2DonkeyAPI.Api;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // Taking a worker back from its station while riding (HeadReroute.cs, ZombieStations_TakeBack_Patch; the take moved
    // onto the power source's Action key in game 1.014, docs/game-update-27480838.md change 1). Each station kind is made
    // here: one of the game's own definitions of that kind (GameBalance's wgoDefs by interaction type, no id written in),
    // put down beside the keeper, a test zombie seated on it the game's way (the keeper holds it on foot and presses the
    // station's interaction, as a player does). Then, riding the test cart: with "Zombies ride on the cart" off the take
    // is refused (the worker stays, nothing on the keeper's head or the ground), with it on the worker goes onto the cart.
    // Everything made is taken away again and the setting put back.
    internal static class StationTakeBackTests
    {
        internal static IEnumerator PowerSource() => TakeBack(WGODef.InteractionType.PowerSource, "power source", actionKey: true);

        internal static IEnumerator FishingStation() => TakeBack(WGODef.InteractionType.FishingStation, "fishing station", actionKey: false);

        // One of the game's definitions of that interaction kind that a zombie can work: its model has a dock point for a
        // zombie, a plain one first (not broken, not a quest's). Several power sources share the kind with no zombie dock
        // in their model at all (the zombie_source models, in 1.013.5 and 1.014 alike: their put can never seat anyone);
        // the one zombies work is the carousel. Read from the game's baked dock points, no id written in
        // (docs/game-update-27480838.md, "The power source test").
        private static WGODef DefOf(WGODef.InteractionType kind)
        {
            WGODef found = null;
            foreach (WGODef d in GameBalance.Me.wgoDefs)
            {
                if (d == null || d.interactionType != kind || !d.canInsertZombie || !HasZombieDock(d)) continue;
                bool plain = d.id.IndexOf("broken", StringComparison.Ordinal) < 0 && !d.id.EndsWith("_quest", StringComparison.Ordinal);
                if (plain) return d;
                if (found == null) found = d;
            }
            return found;
        }

        private static bool HasZombieDock(WGODef d)
        {
            try
            {
                var part = new WgoPartData(d.ResolveAssetId(d.id));
                part.PrepareForGame();
                return part.GetDockPoints(DockPointData.Availability.All, DockPointData.Filter.OnlyZombie).Count > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // A point inside an active zone of the scene, where the game files what is put there (GameSceneData
        // .HandleWgoDataAddWorldZone, WorldZoneData.TryAddWgoData). The power source's put and take call
        // WorldZoneData.NotifyWgoDataChanged without a null check, so outside every zone they would throw.
        private static bool InZone(string sceneId, Vector3 p)
        {
            GameSceneData sd = MainGame.WorldData.GetGameSceneDataById(sceneId);
            if (sd == null) return false;
            var at = new Vector2(p.x, p.z);
            foreach (WorldZoneData zone in sd.worldZones)
            {
                if (zone != null && zone.IsContainer && zone.IsActive && zone.wholeZoneRect.Contains(at)) return true;
            }
            return false;
        }

        private static IEnumerator TakeBack(WGODef.InteractionType kind, string what, bool actionKey)
        {
            PlayerData pd = MainGame.PlayerData;
            ZombieSystemData zs = MainGame.ZombieSystemData;
            if (pd == null || zs == null || !Mount.Instance.IsInGame(out _, out GameScene scene))
            {
                SelfTest.Skip("no game loaded");
                yield break;
            }
            WGODef def = DefOf(kind);
            if (def == null)
            {
                SelfTest.Skip($"the game has no {what} a zombie can work (no definition of that kind with a zombie dock in its model)");
                yield break;
            }
            bool hadOverride = Plugin.CargoZombies.HasOverride;
            string overrideOwner = Plugin.CargoZombies.OverrideOwner;
            bool overrideWas = Plugin.CargoZombies.GlobalValue;
            WgoData station = null;
            ZombieWgoData z = null;
            MountHandle h = null;
            Inventory cartInv = null;
            try
            {
                // the station, beside the keeper (a power source inside a zone, see InZone)
                bool needsZone = kind == WGODef.InteractionType.PowerSource;
                string sceneId = scene.Id;
                Vector3? at = null;
                foreach (float r in new[] { 5f, 8f, 12f })
                {
                    at = SelfTest.Spot(SelfTest.Keeper(), r, needsZone ? (Func<Vector3, bool>)(p => InZone(sceneId, p)) : null);
                    if (at != null) break;
                }
                if (at == null)
                {
                    SelfTest.Skip(needsZone ? "no free spot inside a zone near the keeper for a power source (its put needs one)" : "no free spot beside the keeper for a station");
                    yield break;
                }
                // The game's own factory, as for anything put down by id: a conveyor part (the carousel) comes as its
                // ConveyorWgoData. Not joined to the conveyor network (only the build tool's AddConveyorObject does that).
                if (!MainGame.WorldData.AddWgoData(def.id, at.Value, sceneId, "", out station) || station == null)
                {
                    SelfTest.Fail($"the {what} '{def.id}' could not be put down at {at.Value}");
                    yield break;
                }
                Wgo view = null;
                yield return SelfTest.Until(() => (view = GameScene.GetWgoViewGlobal(station.UniqueId)) != null && view.InteractionHandler != null, 6f);
                IWGOInteractionHandler hnd = view != null ? view.InteractionHandler : null;
                if (hnd == null)
                {
                    SelfTest.Fail($"the {what} '{def.id}' got no view or interaction handler");
                    yield break;
                }

                // the keeper at the station, as the game tells a handler when the player walks up to it (its put asks the
                // one it was told, not the caller)
                hnd.OnInteractionTargetEnter(SelfTest.PC);

                // a test zombie seated on it, the game's way: held by the keeper on foot, the station's interaction pressed
                Item body = CarryProbe.NewZombieBody(out string how);
                if (body == null)
                {
                    SelfTest.Skip("no body definition to make a zombie from");
                    yield break;
                }
                z = zs.CreateZombieDrop("zombie", pd.position.Value, pd.currentGameSceneId, body);
                DropData lying = FindDrop(z.ZombieItem.UniqueId);
                if (lying != null) MainGame.Instance.dropSystem.RemoveDrop(lying, lying.WorldId);
                pd.AddOverheadItem(z.ZombieItem);
                hnd.Interact(SelfTest.PC);
                yield return SelfTest.Frames(2);
                bool seated = Works(station, kind, z);
                SelfTest.Check(seated && !Holding(pd, z), $"a test zombie (made from {how}) seated on the game's {what} '{def.id}' the game's way ({(seated ? "seated" : "not seated")}{(seated ? "" : "; " + WhyNotSeated(view, pd, z))})");
                if (!seated) yield break;

                // riding the test cart
                h = SelfTest.Spawn(SelfTest.Spot(SelfTest.Keeper(), 3f) ?? SelfTest.Keeper(), true, withCart: true);
                if (h == null)
                {
                    SelfTest.Fail("could not spawn a donkey with a cart");
                    yield break;
                }
                yield return SelfTest.Until(() => h.IsReady, 6f);
                h.ComeToKeeper(true, showMessage: false);
                yield return SelfTest.Until(() => h.IsReady, 4f);
                MountResult ride = h.Ride(showMessage: false);
                yield return SelfTest.Until(() => h.IsReady && h.I.CargoRig.Inv != null, 4f);
                cartInv = h.I.CargoRig.Inv;
                if (!ride.Ok || cartInv == null)
                {
                    SelfTest.Fail($"riding the test cart{(ride.Ok ? " (no cart inventory)" : " (" + ride.Reason + ")")}");
                    yield break;
                }

                // zombies may not ride: the take is refused, the worker stays
                if (!SetCargoZombies(false)) yield break;
                bool offered = actionKey ? hnd.HasInteraction2() : hnd.HasInteraction(SelfTest.PC);
                if (actionKey) hnd.Interact2(SelfTest.PC); else hnd.Interact(SelfTest.PC);
                yield return SelfTest.Frames(2);
                bool stays = Works(station, kind, z);
                SelfTest.Check(!offered && stays && !Holding(pd, z) && !OnCart(cartInv, z) && FindDrop(z.UniqueId) == null,
                    $"riding, \"Zombies ride on the cart\" off: the {what}'s take ({(actionKey ? "Action key" : "interaction key")}) is {(offered ? "OFFERED" : "not offered")}, the worker {(stays ? "stays" : "LEFT")}, on the head {Holding(pd, z)}, on the cart {OnCart(cartInv, z)}, on the ground {FindDrop(z.UniqueId) != null}");

                // zombies may ride: the worker goes onto the cart
                if (!SetCargoZombies(true)) yield break;
                bool offered2 = actionKey ? hnd.HasInteraction2() : hnd.HasInteraction(SelfTest.PC);
                if (actionKey) hnd.Interact2(SelfTest.PC); else hnd.Interact(SelfTest.PC);
                yield return SelfTest.Frames(2);
                SelfTest.Check(offered2 && !Works(station, kind, z) && OnCart(cartInv, z) && !Holding(pd, z),
                    $"riding, \"Zombies ride on the cart\" on: the take offered ({offered2}), the worker off the station ({!Works(station, kind, z)}) and on the cart ({OnCart(cartInv, z)}), not on the head ({!Holding(pd, z)})");
            }
            finally
            {
                if (hadOverride) Plugin.CargoZombies.SetOverride(overrideWas, overrideOwner); else Plugin.CargoZombies.ClearOverride();
                ((station != null ? GameScene.GetWgoViewGlobal(station.UniqueId)?.InteractionHandler : null) as WGOInteractionHandlerBase)?.OnInteractionTargetExit();
                try
                {
                    if (z != null)
                    {
                        if (cartInv != null)
                        {
                            foreach (Item it in new List<Item>(cartInv.Data.Inventory))
                            {
                                if (it != null && !it.IsEmpty && it.UniqueId.Guid == z.UniqueId.Guid) cartInv.RemoveItemFromInventoryByUID(it);
                            }
                        }
                        if (Holding(pd, z)) pd.RemoveOverheadItem(z.ZombieItem);
                        DropData d = FindDrop(z.UniqueId);
                        if (d != null) MainGame.Instance.dropSystem.RemoveDrop(d, d.WorldId);
                        zs.RemoveZombie(z.UniqueId); // also its world object, when it stands on the station
                    }
                    if (station != null && MainGame.WorldData.GetWgoData(station.UniqueId) != null)
                    {
                        MainGame.WorldData.RemoveWgoDataFromGameScene(station.UniqueId);
                    }
                }
                catch (Exception e)
                {
                    SelfTest.Warn($"taking the test {what} and its zombie away failed: " + e.Message);
                }
                h?.Remove();
            }
        }

        // "Zombies ride on the cart" as the gate reads it (Tuned.Value): a self-test override, which wins over the cfg
        // entry (a mod may hold its own override of it); false, with a failure, when the ridden mount's own override
        // still answers otherwise.
        private static bool SetCargoZombies(bool on)
        {
            Plugin.CargoZombies.SetOverride(on, "self-test");
            if (Plugin.CargoZombies.Value == on) return true;
            SelfTest.Fail($"\"Zombies ride on the cart\" could not be set to {on}: the ridden mount's own override answers {Plugin.CargoZombies.Value}");
            return false;
        }

        // Whether the zombie works the station, as each kind records it: a power source marks its zombie dock point as
        // taken (OccupyDockPoint, PowerSourceInteractionHandler.Interact) and leaves the station's Worker empty; the
        // fishing station sets its Worker (AttachToFishingStationWgoData).
        private static bool Works(WgoData station, WGODef.InteractionType kind, ZombieWgoData z)
        {
            if (kind == WGODef.InteractionType.PowerSource)
            {
                List<DockPointData> taken = station.MainWgoPartData?.GetDockPoints(DockPointData.Availability.OnlyOccupied, DockPointData.Filter.OnlyZombie);
                if (taken == null) return false;
                for (int i = 0; i < taken.Count; i++)
                {
                    if (taken[i].OccupiedBy.Guid == z.UniqueId.Guid) return true;
                }
                return false;
            }
            return station.Worker is ZombieWgoData w && w.UniqueId.Guid == z.UniqueId.Guid;
        }

        // The game's conditions for seating a held zombie (WGOInteractionHandlerBase.TryGetInsertableZombieOverhead and
        // the station's own), as measured, for a failure's message.
        private static string WhyNotSeated(Wgo view, PlayerData pd, ZombieWgoData z)
        {
            WgoData d = view.Data;
            int docks = view.DockPoints != null ? view.DockPoints.Count : -1;
            int free = d.MainWgoPartData != null ? d.MainWgoPartData.GetDockPoints(DockPointData.Availability.OnlyNotOccupied, DockPointData.Filter.OnlyZombie).Count : -1;
            int zombiesHeld = 0;
            IReadOnlyList<Item> head = pd.OverheadItems;
            for (int i = 0; i < head.Count; i++)
            {
                if (head[i] != null && !head[i].IsEmpty && head[i].Definition != null && head[i].Definition.itemGroupIds.Contains("zombie")) zombiesHeld++;
            }
            string occupants = "";
            List<DockPointData> taken = d.MainWgoPartData != null ? d.MainWgoPartData.GetDockPoints(DockPointData.Availability.OnlyOccupied, DockPointData.Filter.All) : null;
            if (taken != null)
            {
                for (int i = 0; i < taken.Count; i++) occupants += (occupants.Length > 0 ? ", " : "") + (taken[i].OccupiedBy.Guid == z.UniqueId.Guid ? "the test zombie" : taken[i].OccupiedBy.ToString());
            }
            return $"canInsertZombie {d.Definition?.canInsertZombie}, worker {(d.Worker == null ? "none" : "already")}, dock points {docks}, free zombie docks {free}, workbench extensions {d.AttachedWorkbenchExtensions.Count}, part state '{d.MainWgoPartData?.variationId}' rotation {d.MainWgoPartData?.rotationIndex}, docks taken by [{occupants}], the test zombie on the head {Holding(pd, z)}, zombies on the head {zombiesHeld}";
        }

        private static bool Holding(PlayerData pd, ZombieWgoData z)
        {
            IReadOnlyList<Item> head = pd.OverheadItems;
            for (int i = 0; i < head.Count; i++)
            {
                if (head[i] != null && head[i].UniqueId != null && head[i].UniqueId.Guid == z.UniqueId.Guid) return true;
            }
            return false;
        }

        private static bool OnCart(Inventory inv, ZombieWgoData z)
        {
            foreach (Item it in inv.Data.Inventory)
            {
                if (it != null && !it.IsEmpty && it.UniqueId != null && it.UniqueId.Guid == z.UniqueId.Guid) return true;
            }
            return false;
        }

        private static DropData FindDrop(SGuid id)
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
    }
}
