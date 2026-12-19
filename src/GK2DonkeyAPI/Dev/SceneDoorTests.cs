using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using GK2DonkeyAPI.Api;
using LazyBearTechnology;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // The chest on the cart through a real door into ANOTHER scene and back (docs/portable-chest.md §4b; the set-down is a step of
    // SceneDoor.cs PlayerController_Teleport_Patch). The game's own PlayerController.Teleport crosses with a door of the test's own
    // (SelfTestSceneDoor: a scene, a point, a light preset, an id no quest listens to), both ways. Where to: from the
    // game's own door table (WGODef.teleportDestinationWgoIds, as TeleportPointGraph reads it), a door of this scene
    // leading to another scene the player has visited, whose landing (the destination's teleport point, as the game's
    // WgoTeleportData lands) lies in visited zones no quest waits to be walked into; its light from the door's own
    // TeleportTo expression, else from the scene's indoor areas. No id written in; the first such door in a fixed order.
    //
    // The ride: the cart with a test chest and two nails aboard, "stay mounted through doors" and both indoor switches
    // held off. Checked in the frame of the teleport call (the prefix runs inside it): the chest set down at the cart in
    // this scene, shown and zoned once, one copy of it in the world, its contents the same object, the cart's slots back,
    // the keeper told. Over there: the keeper with his control, the chest unmoved; the ride, the test mount's scene and
    // place, and every mount that changed scene are said (INFO; the ride itself is checked by the scenarios below). Back:
    // the keeper where he left, the light he had, the chest unchanged and drawn, riding again and lifting it works.
    // Put back whatever happened, also after a stop of the run: the keeper brought back over (twice at most), the ride
    // ended, the chest removed, the test mounts removed, the switches and the light as they were.
    //
    // Then the ride through such crossings, checked (docs/scene-doors.md §5): RideThroughSceneDoor (both indoor switches on,
    // stay-mounted off then on), DefaultsThroughSceneDoor (the API's defaults), CartLeftAtSceneDoor (the cart not allowed
    // indoors), MapTravel (the map's own teleport), OtherToOther (a door, then the map to a third scene), RefusedTeleport
    // and NoSceneDecision (the registry's frames without a scene).
    internal static class SceneDoorTests
    {
        internal const string Group = "Through a door to another scene";
        internal const string DoorId = "gk2donkeyapi-selftest-scene-door";

        // A door of the test's own to another scene (the game's cross-scene path: PlayerController.Teleport, line 693:
        // the destination's scene differs from the keeper's).
        internal sealed class SelfTestSceneDoor : TeleportDataBase
        {
            private readonly GameSceneData scene;
            private readonly Vector3 to;

            internal SelfTestSceneDoor(GameSceneData scene, Vector3 to, string preset) : base(preset)
            {
                this.scene = scene;
                this.to = to;
            }

            public override string GetDestinationId() => DoorId;

            public override GameSceneData GetDestinationSceneData() => scene;

            public override Vector3 GetPosition() => to;
        }

        // ------------------------------------------------------------------ the door table

        private sealed class Door
        {
            internal string SourceDef, Target, Scene, Preset, PresetFrom;
            internal Vector3 Landing;
        }

        private static WgoData Resolve(string key) => MainGame.WorldData.GetWgoData(key) ?? MainGame.WorldData.GetWgoDataByCustomTag(key);

        private static string Unquote(string s)
        {
            s = s.Trim();
            if (s.Length >= 2 && (s[0] == '"' || s[0] == '\'') && s[s.Length - 1] == s[0]) s = s.Substring(1, s.Length - 2);
            return s;
        }

        // The light the door's own interaction gives (its TeleportTo(target, preset) expression), or null when it has none.
        private static string DoorPreset(WGODef def, string target)
        {
            foreach (CustomInteraction ci in new[] { def.customInteraction, def.customInteraction2 })
            {
                if (ci?.execution == null) continue;
                foreach (LazyExpression e in ci.execution)
                {
                    string raw = e?.GetRawExpressionString();
                    if (string.IsNullOrEmpty(raw)) continue;
                    int at = raw.IndexOf("TeleportTo(", StringComparison.Ordinal);
                    while (at >= 0)
                    {
                        int close = raw.IndexOf(')', at);
                        if (close < 0) break;
                        string[] args = raw.Substring(at + 11, close - at - 11).Split(',');
                        if (string.Equals(Unquote(args[0]), target, StringComparison.Ordinal))
                        {
                            string p = args.Length > 1 ? Unquote(args[1]) : "";
                            return p.Length == 0 ? TeleportDataBase.DEFAULT_ENVIRONMENT_PRESET : p; // the game's own default (Teleport, line 689)
                        }
                        at = raw.IndexOf("TeleportTo(", close, StringComparison.Ordinal);
                    }
                }
            }
            return null;
        }

        private static GameSceneConfig Config(string sceneId)
        {
            List<GameSceneConfig> all = MainGame.Instance.gameSceneConfigs;
            if (all == null) return null;
            foreach (GameSceneConfig c in all) if (c != null && c.name == sceneId) return c;
            return null;
        }

        // Why landing at p in that scene would tell the game something (null: nothing), from the scene's data (it isn't
        // loaded: SelfTest.ZoneNotQuiet's physics can't see it): every shown zone holding p visited (the keeper's zone
        // check adds the zone's id to the visited list, PlayerPhysicalBody.EnterWorldZone, and skips hidden ones), no
        // quest waiting for it to be walked into (WalkIntoWorldZone, keyed by the zone's id); and p in a zone at all.
        private static string LandingNotQuiet(GameSceneData sd, Vector3 p)
        {
            List<string> visited = MainGame.Instance?.GameSave?.knowledgeSystem?.visitedWorldZones;
            if (visited == null) return "the visited zones can't be read";
            GlobalEventsSystem.Me.GetEvents(GlobalEventsSystem.Event.Type.WalkIntoWorldZone, out Dictionary<string, GlobalEventsSystem.Event> walkInto);
            var xz = new Vector2(p.x, p.z);
            int shown = 0;
            foreach (WorldZoneData z in sd.worldZones)
            {
                if (z == null || z.wholeZoneRect.width <= 0f || !z.wholeZoneRect.Contains(xz)) continue;
                if (z.Definition != null && z.Definition.displayType == WorldZoneDef.DisplayType.Hidden) continue;
                shown++;
                if (walkInto != null && walkInto.ContainsKey(z.id)) return $"a quest waits for the keeper to walk into {z.id}";
                if (!visited.Contains(z.id)) return $"{z.id} is not visited yet";
            }
            return shown == 0 ? "the landing lies in no shown zone of the scene (whether it is visited can't be told)" : null;
        }

        // The doors of this scene to another, the first quiet one in a fixed order (scene, door, target). why: the
        // reasons the others were passed over (null when none was looked at).
        private static Door PickDoor(string here, out string why)
        {
            var doors = new List<Door>();
            foreach (WGODef def in GameBalance.Me.GetDataCollection<WGODef>())
            {
                if (def == null || string.IsNullOrEmpty(def.id) || def.teleportDestinationWgoIds == null || def.teleportDestinationWgoIds.Count == 0) continue;
                WgoData src = Resolve(def.id);
                if (src == null || src.WorldId != here) continue;
                foreach (string t in def.teleportDestinationWgoIds)
                {
                    if (string.IsNullOrEmpty(t) || t == def.id) continue;
                    WgoData dst = Resolve(t);
                    if (dst == null || string.IsNullOrEmpty(dst.WorldId) || dst.WorldId == here) continue;
                    string preset = DoorPreset(def, t);
                    var d = new Door { SourceDef = def.id, Target = t, Scene = dst.WorldId, Landing = dst.GetTeleportPointPosition(), Preset = preset, PresetFrom = preset != null ? "the door's TeleportTo" : null };
                    doors.Add(d);
                }
            }
            doors.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(a.Scene, b.Scene);
                if (c == 0) c = string.CompareOrdinal(a.SourceDef, b.SourceDef);
                return c != 0 ? c : string.CompareOrdinal(a.Target, b.Target);
            });
            var passed = new List<string>();
            foreach (Door d in doors)
            {
                GameSceneData sd = MainGame.WorldData.GetGameSceneDataById(d.Scene);
                string loud = sd == null ? "its scene has no data" : LandingNotQuiet(sd, d.Landing);
                if (loud != null)
                {
                    passed.Add($"{d.SourceDef} -> {d.Target} in {d.Scene}: {loud}");
                    continue;
                }
                if (d.Preset == null)
                {
                    GameSceneConfig cfg = Config(d.Scene);
                    bool inside = false;
                    if (cfg != null) foreach (IndoorAreaData a in cfg.IndoorAreas) if (a != null && a.ContainsXZ(d.Landing)) inside = true;
                    d.Preset = inside ? SelfTest.IndoorPreset : TeleportDataBase.DEFAULT_ENVIRONMENT_PRESET;
                    d.PresetFrom = cfg == null ? "no scene config: outdoor" : inside ? "the landing in one of the scene's indoor areas" : "the landing in none of the scene's indoor areas";
                }
                why = passed.Count == 0 ? null : string.Join("; ", passed);
                return d;
            }
            why = doors.Count == 0 ? "the game's door table has no door from this scene to another" : string.Join("; ", passed);
            return null;
        }

        // ------------------------------------------------------------------ crossing

        internal static bool crossOk;
        internal static string crossWhy;
        internal static float crossSeconds;

        private static bool Arrived(string sceneId, Vector3 to)
        {
            try
            {
                return SelfTest.PC.IsControlEnabledByType(TakenControlType.ByTeleport) && MainGame.PlayerData.currentGameSceneId == sceneId && SelfTest.Flat(SelfTest.Keeper(), to) < 1.5f;
            }
            catch
            {
                return false;
            }
        }

        // Through the test's door with the game's teleport, waiting up to 90 s for the load (not cut short by a stop of the
        // run: a second teleport while one runs would leave the keeper between the two), then 5 frames. rightAfter: checks
        // in the frame of the call (the mod's prefix on Teleport runs inside it). crossOk: the keeper in that scene within
        // 1.5 of the point with the door's control back. riddenFoals: the babies of the mount ridden through come along
        // (the player's own stay put either way), as SelfTest.ThroughDoor does. eachFrame: a watch called every frame of
        // the wait (a throw stops it, said once).
        internal static IEnumerator CrossTo(GameSceneData dest, Vector3 to, string preset, Action rightAfter, bool riddenFoals = false, Action eachFrame = null)
            => CrossWith(new SelfTestSceneDoor(dest, to, preset), dest.id, to, rightAfter, riddenFoals, eachFrame);

        // The same with any teleport of the game's (the map's GDPointTeleportData: MapTravel).
        internal static IEnumerator CrossWith(TeleportDataBase td, string destId, Vector3 to, Action rightAfter, bool riddenFoals = false, Action eachFrame = null)
        {
            crossOk = false;
            crossWhy = null;
            crossSeconds = -1f;
            Mount.TestDoorQuiet = true; // the player's own foals stay put, the morgue's door note isn't taken
            Mount.TestDoorRiddenFoalsOnly = riddenFoals;
            try
            {
                float t0 = Time.unscaledTime;
                bool called = false;
                try
                {
                    called = PlayerController.Teleport(td);
                }
                catch (Exception e)
                {
                    crossWhy = "the game's teleport threw: " + e.Message;
                }
                if (!called)
                {
                    if (crossWhy == null) crossWhy = "the game refused the teleport";
                    yield break;
                }
                try
                {
                    rightAfter?.Invoke();
                }
                catch (Exception e)
                {
                    SelfTest.Fail("the checks in the frame of the door threw: " + e);
                }
                float end = Time.unscaledTime + 90f;
                while (Time.unscaledTime < end && !Arrived(destId, to))
                {
                    try
                    {
                        eachFrame?.Invoke();
                    }
                    catch (Exception e)
                    {
                        SelfTest.Info("the crossing's per-frame watch threw (stopped): " + e.Message);
                        eachFrame = null;
                    }
                    yield return null;
                }
                crossSeconds = Time.unscaledTime - t0;
                yield return SelfTest.Frames(5);
            }
            finally
            {
                Mount.TestDoorQuiet = false;
                Mount.TestDoorRiddenFoalsOnly = false;
            }
            crossOk = Arrived(destId, to);
            if (!crossOk) crossWhy = $"after {crossSeconds:F0} s the keeper is in {MainGame.PlayerData.currentGameSceneId} at {SelfTest.Keeper():F1} (wanted {destId} at {to:F1}), the door's control {(SelfTest.PC.IsControlEnabledByType(TakenControlType.ByTeleport) ? "back" : "STILL TAKEN")}";
        }

        // ------------------------------------------------------------------ the scenario

        private sealed class State
        {
            internal string StartScene, StartPreset, StayOwner, X;
            internal object StayWas;
            internal bool StayHeld, Crossed;
            internal Vector3 StartSpot;
            internal SelfTest.IndoorSwitches Switches;
            internal readonly List<string> Dismounts = new List<string>(); // every end of a ride heard (Mounts.Dismounted), with where the keeper was
            internal readonly List<string> Reasons = new List<string>();   // round two: the reasons alone, in the same order
            internal readonly List<bool> NoSceneAtEnd = new List<bool>();  // round two: the game had no current scene then
            internal readonly List<int> EndFrames = new List<int>();       // round two: the frame of each end
            internal readonly List<KeyValuePair<MountHandle, MountHandle>> Unhitches = new List<KeyValuePair<MountHandle, MountHandle>>(); // Mounts.Unhitched heard
            internal Action<string> OnDismount;
            internal Action<MountHandle, MountHandle> OnUnhitched;
            internal readonly List<MountStyle> MountedStyles = new List<MountStyle>(); // Mounts.Mounted heard (Hook)
            internal Action<MountStyle> OnMounted;
            internal Action OnTeleported; // round two: PlayerController.OnPlayerTeleported, for the crossing watched now
            internal Crossing Now;
            internal MountHandle H; // the test mount the ends of rides are told about (Hook)
        }

        internal static IEnumerator ChestThroughSceneDoor() => Stepped(Body);

        // The body stepped here, so the way back over runs after it whatever it did (threw, was stopped): C# has no yield
        // in a finally. Everything that needs no frames goes back in the finally, which also runs when the runner drops
        // the scenario (Dispose). The body's own waits are the helpers' (they don't throw).
        private static IEnumerator Stepped(Func<State, IEnumerator> make)
        {
            var st = new State();
            try
            {
                IEnumerator body = make(st);
                while (true)
                {
                    bool more;
                    try
                    {
                        more = body.MoveNext();
                    }
                    catch (Exception e)
                    {
                        SelfTest.Fail("the scenario threw: " + e);
                        more = false;
                    }
                    if (!more) break;
                    yield return body.Current;
                }
                yield return BackOver(st);
            }
            finally
            {
                PutBack(st);
            }
        }

        private static string MountsBy(Dictionary<string, string> scenes)
        {
            var moved = new List<string>();
            foreach (Mount.Instance i in Mount.All)
            {
                if (i == null) continue;
                if (scenes.TryGetValue(i.FullId, out string was) && was != i.SceneId) moved.Add($"{i.Describe()} {was} -> {i.SceneId}{(i.MountName == "foal" ? " (a baby)" : "")}");
            }
            return moved.Count == 0 ? "none" : string.Join("; ", moved);
        }

        private static Dictionary<string, string> SceneOfEach()
        {
            var d = new Dictionary<string, string>();
            foreach (Mount.Instance i in Mount.All) if (i != null) d[i.FullId] = i.SceneId;
            return d;
        }

        private static int Copies(WgoData w)
        {
            int n = 0;
            foreach (GameSceneData sd in MainGame.WorldData.gameSceneDataList)
            {
                if (sd?.wgoDataList == null) continue;
                foreach (WgoData x in sd.wgoDataList) if (x != null && x.UniqueId != null && x.UniqueId.Guid == w.UniqueId.Guid) n++;
            }
            return n;
        }

        // Where the run starts (the scene, its light; quiet to come back to); false: skipped (said why).
        private static bool SetupStart(State st, out GameScene scene)
        {
            scene = null;
            string notHere = SelfTest.WhyNotFromHere();
            if (notHere != null)
            {
                SelfTest.Skip(notHere);
                return false;
            }
            if (!Mount.Instance.IsInGame(out _, out scene))
            {
                SelfTest.Skip("no game loaded");
                return false;
            }
            string startLoud = SelfTest.ZoneNotQuiet(SelfTest.Keeper());
            if (startLoud != null)
            {
                SelfTest.Skip("coming back here would tell the game something: " + startLoud);
                return false;
            }
            st.StartScene = scene.Id;
            st.StartPreset = SelfTest.startPreset;
            return true;
        }

        // Where the run starts and the door, for both rounds; null: skipped (said why).
        private static Door Setup(State st, out GameScene scene, out GameSceneData xData, out GameSceneData startData)
        {
            xData = startData = null;
            if (!SetupStart(st, out scene)) return null;
            Door door = PickDoor(st.StartScene, out string passedOver);
            if (passedOver != null) SelfTest.Info("doors passed over: " + passedOver);
            if (door == null)
            {
                SelfTest.Skip("no door of this scene leads quietly to another scene the player has been to: " + (passedOver ?? "none"));
                return null;
            }
            xData = MainGame.WorldData.GetGameSceneDataById(door.Scene);
            startData = MainGame.WorldData.GetGameSceneDataById(st.StartScene);
            st.X = door.Scene;
            GameSceneConfig hereCfg = Config(st.StartScene), xCfg = Config(door.Scene);
            SelfTest.Info($"the door: {door.SourceDef} -> {door.Target} in {door.Scene}, landing at {door.Landing:F1}, light '{door.Preset}' ({door.PresetFrom}); {st.StartScene} {(hereCfg != null && hereCfg.disableUnloadOnTeleport ? "stays loaded" : "unloads")} when left, {door.Scene} {(xCfg != null && xCfg.disableUnloadOnTeleport ? "stays loaded" : "unloads")}");
            return door;
        }

        // "Stay mounted through doors" taken over (its owner and value kept for PutBack the first time) and set.
        private static void HoldStay(State st, bool on)
        {
            if (!st.StayHeld)
            {
                st.StayOwner = Mounts.Behaviour.OverriddenBy("StayMountedThroughDoors");
                st.StayWas = st.StayOwner == null ? null : Mounts.Behaviour.Get<object>("StayMountedThroughDoors");
                st.StayHeld = true;
            }
            Mounts.Behaviour.ClearAny("StayMountedThroughDoors");
            Mounts.Behaviour.Set(SelfTest.Owner, "StayMountedThroughDoors", on);
        }

        private static IEnumerator Body(State st)
        {
            Door door = Setup(st, out GameScene scene, out GameSceneData xData, out GameSceneData startData);
            if (door == null) yield break;

            // the settings held: no staying mounted through doors, no riding or carts indoors
            HoldStay(st, false);
            st.Switches = new SelfTest.IndoorSwitches();
            st.Switches.Set(false, false);

            // the cart with the chest aboard, ridden
            MountHandle h = SelfTest.Spawn(SelfTest.Spot(SelfTest.home, 4f) ?? SelfTest.home, true, withCart: true);
            if (h == null)
            {
                SelfTest.Fail("could not spawn a donkey with a cart");
                yield break;
            }
            yield return SelfTest.Until(() => h.IsReady, 6f);
            // a baby of the ridden mount: said after the door; the player's own stay put
            MountHandle baby = Mounts.SpawnFoal(SelfTest.Owner, h, 0.6f, persist: false);
            yield return SelfTest.Until(() => baby == null || baby.IsReady, 6f);
            if (baby == null || !baby.IsReady) SelfTest.Info("no baby for the ridden mount could be made: said without one");
            yield return SelfTest.MakeChest();
            WgoData chest = SelfTest.chest;
            if (chest == null) yield break;
            chest.Inventory.AddItemToInventory(new Item(SelfTest.TestItemId));
            chest.Inventory.AddItemToInventory(new Item(SelfTest.TestItemId));
            Inventory inv0 = chest.Inventory;
            int count0 = inv0.Data.Inventory.Count, total0 = 0;
            foreach (Item it in inv0.Data.Inventory) total0 += it.Count;
            h.ComeToKeeper(true, showMessage: false);
            yield return SelfTest.Until(() => h.IsReady, 4f);
            MountResult ride = h.Ride(showMessage: false);
            yield return SelfTest.Until(() => h.IsReady && h.I.CargoRig.Inv != null, 4f);
            if (!ride.Ok || h.I.CargoRig.Inv == null)
            {
                SelfTest.Fail($"riding the test cart{(ride.Ok ? " (no cart inventory)" : " (" + ride.Reason + ")")}");
                yield break;
            }
            Mount.Instance r = h.I;
            CartChest.Rig rig = r.ChestRig;
            int slots0 = r.CargoRig.Inv.Data.InventorySize;
            Vector3 cartPoint = r.CartPoint();
            if (SelfTest.ZoneAt(cartPoint, scene) == null)
            {
                SelfTest.Skip($"the cart's point {cartPoint:F1} is in no zone here: the chest set down there would be in none");
                yield break;
            }
            if (!rig.PickUp(chest, SelfTest.PC, out string why))
            {
                if (why == UiWords.SayChestsDontRide.English) SelfTest.Skip("chests don't ride on the cart in this setup (General.CargoChest off): " + why);
                else SelfTest.Fail("the chest could not be lifted onto the cart: " + why);
                yield break;
            }
            SelfTest.Check(rig.Aboard && chest.IsHidden && r.CargoRig.Inv.Data.InventorySize == 0, $"the chest (two nails in it) rides on the cart, hidden, the cart at 0 slots (it had {slots0})");
            yield return SelfTest.Frames(3);
            cartPoint = r.CartPoint();
            st.StartSpot = SelfTest.Keeper();
            int unloaded = 0;
            Action<ChestInfo> onUnloaded = c => unloaded++;
            int said0 = Mount.Instance.TestSaidCount;
            List<string> visited = MainGame.Instance.GameSave.knowledgeSystem.visitedWorldZones;
            int visited0 = visited.Count, gd0 = MainGame.WorldData.gdPointsData.Points.Count;
            var saves = new DaySkipTests.SaveWatch();
            Dictionary<string, string> scenes0 = SceneOfEach();
            st.OnDismount = reason => st.Dismounts.Add($"'{reason}' (the keeper in {MainGame.PlayerData.currentGameSceneId}, indoors {Mount.Instance.IsIndoors()})");
            Mounts.Dismounted += st.OnDismount;

            // the crossing, the chest checked in the frame of the call
            Mounts.ChestUnloaded += onUnloaded;
            try
            {
                st.Crossed = true;
                yield return CrossTo(xData, door.Landing, door.Preset, riddenFoals: true, rightAfter: () =>
                {
                    bool same = ReferenceEquals(chest.Inventory, inv0) && SelfTest.Same(inv0, count0, total0);
                    Inventory cartInv = r.CargoRig.Inv;
                    SelfTest.Check(!rig.Aboard && unloaded == 1 && !chest.IsHidden && chest.WorldId == st.StartScene && ChestProbe.ZoneEntries(chest) == 1
                            && SelfTest.Flat(chest.Position, cartPoint) < 1.5f && Copies(chest) == 1 && same,
                        $"in the frame of the door: the chest off the cart ({!rig.Aboard}, ChestUnloaded {unloaded} time(s)), shown ({!chest.IsHidden}), in {chest.WorldId} (this scene: {chest.WorldId == st.StartScene}) in {ChestProbe.ZoneEntries(chest)} zone(s), {SelfTest.Flat(chest.Position, cartPoint):F2} from the cart's point, {Copies(chest)} copy in the world, its contents the same object ({same})");
                    SelfTest.Check(cartInv != null && cartInv.Data.InventorySize == slots0 && Mount.Instance.TestSaidCount == said0 + 1,
                        $"in the frame of the door: the cart's slots back ({(cartInv != null ? cartInv.Data.InventorySize : -1)} of {slots0}), the keeper told once ({Mount.Instance.TestSaidCount - said0} bubble(s), the last: \"{Mount.Instance.TestLastShown}\")");
                });
            }
            finally
            {
                Mounts.ChestUnloaded -= onUnloaded;
            }
            if (!crossOk)
            {
                SelfTest.Fail($"through the door to {door.Scene}: {crossWhy}");
                yield break;
            }

            // over there: measured, little done
            string inX = null;
            try
            {
                Mount.Instance ridden = Mount.Ridden;
                SelfTest.Check(MainGame.PlayerData.currentGameSceneId == door.Scene && SelfTest.PC.IsControlsEnabled,
                    $"in {door.Scene} after {crossSeconds:F1} s: the keeper at {SelfTest.Keeper():F1} ({SelfTest.Flat(SelfTest.Keeper(), door.Landing):F2} from the landing), his controls {(SelfTest.PC.IsControlsEnabled ? "free" : "TAKEN")}, the light '{EnvironmentEngine.Instance?.TimesOfDay?.name}'");
                SelfTest.Check(chest.WorldId == st.StartScene && !chest.IsHidden && SelfTest.Flat(chest.Position, cartPoint) < 1.5f && Copies(chest) == 1,
                    $"in {door.Scene}: the chest stays in {chest.WorldId} at {chest.Position:F1} by the cart, shown, one copy");
                SelfTest.Info($"the ride through the door (stay-mounted off): mounted {Mounts.IsMounted}, indoors {Mount.Instance.IsIndoors()}, ends of rides heard: {(st.Dismounts.Count == 0 ? "none" : string.Join("; ", st.Dismounts))}{(ridden != null ? $", riding {ridden.Describe()} in {ridden.SceneId} at {ridden.Position:F1} (the keeper in {MainGame.PlayerData.currentGameSceneId} at {SelfTest.Keeper():F1})" : "")}");
                SelfTest.Info($"the test cart: {(h.Exists ? $"{r.Describe()} in {r.SceneId} at {r.Position:F1}, ridden {r.IsRidden}, cart {r.HasCart}, view {(r.Donkey != null && r.Donkey ? "there" : "none")}" : "GONE")}; the keeper's scene {MainGame.PlayerData.currentGameSceneId}");
                SelfTest.Info($"mounts that changed scene in the crossing, babies included: {MountsBy(scenes0)}; instances now in {door.Scene}: {CountIn(door.Scene)}; the ridden mount's baby: {BabyFacts(baby)}");
                inX = SelfTest.ZoneNotQuiet(SelfTest.Keeper());
                SelfTest.Info($"in {door.Scene}: the keeper's zone check there would say: {inX ?? "nothing new"}; visited zones {visited0} -> {visited.Count}, the save's GD points {gd0} -> {MainGame.WorldData.gdPointsData.Points.Count}");
            }
            catch (Exception e)
            {
                SelfTest.Fail("measuring in the other scene threw: " + e.Message);
            }
            yield return SelfTest.Frames(10);

            // back
            yield return CrossTo(startData, st.StartSpot, st.StartPreset, null);
            if (!crossOk)
            {
                SelfTest.Fail($"back through the door to {st.StartScene}: {crossWhy}");
                yield break;
            }
            st.Crossed = MainGame.PlayerData.currentGameSceneId != st.StartScene;
            yield return SelfTest.Until(() => SelfTest.Drawn(GameScene.GetWgoViewGlobal(chest.UniqueId)), 6f);
            string presetNow = EnvironmentEngine.Instance?.TimesOfDay?.name;
            SelfTest.Check(SelfTest.Flat(SelfTest.Keeper(), st.StartSpot) < 0.5f && presetNow == st.StartPreset,
                $"back in {st.StartScene} after {crossSeconds:F1} s: the keeper {SelfTest.Flat(SelfTest.Keeper(), st.StartSpot):F2} from where he left, the light '{presetNow}' (was '{st.StartPreset}')");
            bool drawn = SelfTest.Drawn(GameScene.GetWgoViewGlobal(chest.UniqueId));
            bool same2 = ReferenceEquals(chest.Inventory, inv0) && SelfTest.Same(inv0, count0, total0);
            SelfTest.Check(chest.WorldId == st.StartScene && !chest.IsHidden && ChestProbe.ZoneEntries(chest) == 1 && Copies(chest) == 1 && same2 && drawn,
                $"back: the chest where it was set down ({SelfTest.Flat(chest.Position, cartPoint):F2} from the cart's point), in {ChestProbe.ZoneEntries(chest)} zone(s), {Copies(chest)} copy, its contents the same ({same2}), drawn ({drawn})");
            SelfTest.Info($"after coming back: mounted {Mounts.IsMounted} (ends of rides heard: {(st.Dismounts.Count == 0 ? "none" : string.Join("; ", st.Dismounts))}), the test cart {(h.Exists ? $"in {r.SceneId} at {r.Position:F1}, {SelfTest.Flat(r.Position, st.StartSpot):F1} from the keeper, ridden {r.IsRidden}" : "GONE")}; mounts in another scene than before the door: {MountsBy(scenes0)}; the baby: {BabyFacts(baby)}");

            // riding again, the chest lifted again
            if (!h.Exists)
            {
                SelfTest.Fail("the test cart is gone after the door");
                yield break;
            }
            if (!Mounts.IsMounted || Mount.Ridden != r)
            {
                if (Mounts.IsMounted) Mounts.Dismount("self-test");
                yield return SelfTest.Frames(2);
                h.ComeToKeeper(true, showMessage: false);
                yield return SelfTest.Until(() => h.IsReady, 6f);
                MountResult again = h.Ride(showMessage: false);
                yield return SelfTest.Until(() => h.IsReady && h.I.CargoRig.Inv != null, 4f);
                SelfTest.Check(again.Ok && Mount.Ridden == r, $"riding the test cart again{(again.Ok ? "" : " (" + again.Reason + ")")}");
                if (!again.Ok) yield break;
            }
            string whyNot = rig.WhyNotPickUp(chest, SelfTest.PC);
            bool lifted = rig.PickUp(chest, SelfTest.PC, out string liftWhy);
            SelfTest.Check(whyNot == null && lifted && rig.Aboard && chest.IsHidden, $"the chest lifted onto the cart again (refusal asked first: {whyNot ?? "none"}{(lifted ? "" : "; the lift: " + liftWhy)})");

            // nothing saved
            saves.Check("over the two crossings");
            int gd1 = MainGame.WorldData.gdPointsData.Points.Count;
            if (visited.Count != visited0 || gd1 != gd0) SelfTest.Warn($"the crossing changed the game's data in memory (not saved): visited zones {visited0} -> {visited.Count}, GD points {gd0} -> {gd1} (a scene's first visit registers its points; the door was picked as visited and quiet)");
        }

        private static string BabyFacts(MountHandle baby)
        {
            if (baby == null) return "none made";
            if (!baby.Exists) return "GONE";
            Mount.Instance b = baby.I;
            return $"in {b.SceneId} at {b.Position:F1}, {SelfTest.Flat(b.Position, SelfTest.Keeper()):F1} from the keeper (in {MainGame.PlayerData.currentGameSceneId}), view {(b.Donkey != null && b.Donkey ? "there" : "none")}, level {b.tier}";
        }

        private static int CountIn(string sceneId)
        {
            int n = 0;
            foreach (Mount.Instance i in Mount.All) if (i != null && i.SceneId == sceneId) n++;
            return n;
        }

        // ------------------------------------------------------------------ round two: riding through (docs/scene-doors.md §5)

        // The same door ridden through with riding and the cart allowed indoors (both switches on), so that only
        // stay-mounted decides at the door: a test donkey with its cart (two items aboard) and a baby of it. The faults
        // measured here on 2026-12-19 (B1 the ride carried on in another scene with the old scene's name, B2 a door read as
        // leaving the game, B3 the door noted from the destination) are checked fixed (docs/scene-doors.md §3). Two legs,
        // there and back each:
        //   1. stay-mounted off: over, the ride ends at the arrival ("scene changed"), the mount parked at the door in this
        //      scene where it stood, its baby by it; on foot over there, the mount called over and ridden back: it ends
        //      again, parked at that door over there (its scene unloads: no view);
        //   2. stay-mounted on: over still riding, the mount (view, data) over there by the keeper, the baby with it; got off
        //      there (its scene and place as the side file would write them), ridden again; back still riding (mounted on
        //      every frame of the crossing), the cargo unchanged.
        // Every crossing: never "left the game"; the door the babies read is the scene left, where he stood; the frames the
        // keeper's scene id is the destination's before he is moved leave the mount's place alone; every test instance's
        // scene names its place. The game's own frame counts (frames without a scene, the early id) are INFO. Then a ride
        // and a dismount here (the keeper's pose and speed as at the start), and everything back as in round one.
        internal static IEnumerator RideThroughSceneDoor() => Stepped(RideBody);

        // One crossing watched: each frame of the wait (CrossTo's eachFrame) and the door's event, read in a handler of
        // PlayerController.OnPlayerTeleported added after the mod's own (Plugin's start), so the door the mod noted
        // (FoalsIndoors.OnKeeperTeleported) is read back in the same call.
        private sealed class Crossing
        {
            internal readonly string From, To;
            internal readonly Vector3 FromSpot, Landing;
            internal readonly MountHandle Test, Baby;
            internal int Frames, NoSceneFrames, EarlyIdFrames, Events, NotMountedFrames, EventFrame = -1;
            internal float EarlyIdOff = -1f;
            internal bool Noted, TestRidden, EarlySet, EarlyMoved;
            internal Vector3 EarlyPos, DoorFrom;
            internal string AtEvent, DoorFromScene, Error;
            internal SceneDoor.Record Record; // the door's record as the event found it

            internal Crossing(string from, string to, Vector3 fromSpot, Vector3 landing, MountHandle test, MountHandle baby)
            {
                From = from;
                To = to;
                FromSpot = fromSpot;
                Landing = landing;
                Test = test;
                Baby = baby;
            }

            // A frame of the wait: the game without a current scene (the registry's hold), the ride, and the keeper's scene
            // id already the destination while he still stands away from the landing, before the event (the test mount's
            // place in those frames).
            internal void Frame()
            {
                Frames++;
                if (!SelfTest.PC.TryGetCurrentGameScene(out _)) NoSceneFrames++;
                if (Mount.Ridden == null) NotMountedFrames++;
                if (Events == 0 && MainGame.PlayerData.currentGameSceneId == To)
                {
                    float off = SelfTest.Flat(SelfTest.Keeper(), Landing);
                    if (off > 1.5f)
                    {
                        EarlyIdFrames++;
                        if (EarlyIdOff < 0f) EarlyIdOff = off;
                        if (Test != null && Test.Exists)
                        {
                            Vector3 p = Test.I.Position;
                            if (!EarlySet)
                            {
                                EarlyPos = p;
                                EarlySet = true;
                            }
                            else if ((p - EarlyPos).sqrMagnitude > 0.0001f)
                            {
                                EarlyMoved = true;
                            }
                        }
                    }
                }
            }

            // The door's event (the first heard): the door as the mod noted it this very frame.
            internal void Teleported()
            {
                Events++;
                if (Events > 1) return;
                EventFrame = Time.frameCount;
                Noted = Mount.CameThroughDoorJustNow(0, out DoorFrom, out DoorFromScene);
                Record = SceneDoor.Current;
                Mount.Instance ridden = Mount.Ridden;
                TestRidden = ridden != null && Test != null && Test.Exists && ridden == Test.I;
                Vector3 k = SelfTest.Keeper();
                AtEvent = $"frame {Time.frameCount}: the keeper's scene id {MainGame.PlayerData.currentGameSceneId}, he at {k:F1} ({SelfTest.Flat(k, Landing):F1} from the landing), riding {(ridden == null ? "nothing" : TestRidden ? "the test cart" : ridden.Describe())}";
            }

            internal string Facts()
            {
                string window = EarlyIdFrames == 0 ? $"no frame had the keeper's scene id {To} before he was moved"
                    : $"{EarlyIdFrames} frame(s) had the keeper's scene id {To} already while he stood {EarlyIdOff:F1} from the landing, before the event";
                string ev = Events == 0 ? "the door's event NOT heard"
                    : $"the event at {AtEvent}; the door noted in that frame {Noted}: doorFrom {DoorFrom:F1}, doorFromScene {DoorFromScene ?? "none"} (he left {From} at {FromSpot:F1})";
                return $"{Frames} frame(s) waited, {NoSceneFrames} of them with no current scene for the game, {NotMountedFrames} not mounted; {window}; {ev}{(Error != null ? "; the event's watch threw: " + Error : "")}";
            }

            // B3: the door the babies read is the scene left, where he stood (FoalsIndoors.ThroughDoor's test reads these).
            internal void CheckDoorNoted(string label)
            {
                SelfTest.Check(Events > 0 && Noted && DoorFromScene == From && SelfTest.Flat(DoorFrom, FromSpot) < 0.5f,
                    $"{label}: the door noted at its event from {DoorFromScene ?? "no scene"} at {DoorFrom:F1}, {SelfTest.Flat(DoorFrom, FromSpot):F2} from where he left {From} (event heard {Events > 0}, noted {Noted})");
            }

            // The frames with the destination's scene id before he is moved leave the test mount's place alone.
            internal void CheckEarlyFrames(string label)
            {
                SelfTest.Check(!EarlyMoved, $"{label}: the test mount's place unchanged over the {EarlyIdFrames} frame(s) the keeper's scene id was {To} before he was moved{(EarlyMoved ? $" (it MOVED from {EarlyPos:F2})" : "")}");
            }
        }

        // The test mount's view: the Unity scene it is in, its parent there, the scene its data names.
        private static string ViewFacts(Mount.Instance i)
        {
            Wgo v = i.Donkey;
            if (v == null || !v) return "no view";
            Transform p = v.transform.parent;
            return $"its view in the Unity scene '{v.gameObject.scene.name}' under '{(p != null ? p.name : "nothing")}', its data's WorldId {v.Data?.WorldId ?? "?"}";
        }

        // Its view, if it has one, belongs to its scene (the data the view stands for names it).
        private static bool ViewIn(Mount.Instance i, string sceneId)
        {
            Wgo v = i.Donkey;
            return v == null || !v || v.Data?.WorldId == sceneId;
        }

        // The keeper's body: the shown animation, the state, the speed (a forced end of a ride skips RestorePose).
        private static string KeeperBody()
        {
            try
            {
                PlayerController pc = SelfTest.PC;
                AnimationState? shown = pc.View?.PlayerAnimation?.GetState();
                return $"shown {(shown.HasValue ? shown.Value.ToString() : "?")}, state {pc.PlayerData.charState.Value}, speed x{pc.PhysicalBody.SpeedMultiplier:0.##}";
            }
            catch (Exception e)
            {
                return "can't be read (" + e.Message + ")";
            }
        }

        // An end of a ride as the test mount was then: Mounts.Dismounted is raised by Park with the view kept, by
        // ForceCleanup after the view is destroyed; Ridden is null either way.
        private static string EndFacts(string reason, MountHandle h)
        {
            bool scene = SelfTest.PC.TryGetCurrentGameScene(out GameScene gs);
            string me = h == null || !h.Exists ? "the test cart GONE" : $"the test cart in {h.I.SceneId} at {h.I.Position:F1}, its view {(h.I.HasViewObject ? "kept" : "gone")}";
            return $"'{reason}' at frame {Time.frameCount} (the keeper's scene id {MainGame.PlayerData.currentGameSceneId}, the game's current scene {(scene ? gs.Id : "NONE")}, indoors {Mount.Instance.IsIndoors()}; {me})";
        }

        private static string EndsSince(State st, int from) => st.Dismounts.Count <= from ? "none" : string.Join("; ", st.Dismounts.GetRange(from, st.Dismounts.Count - from));

        // The reasons heard since 'from', and whether one was "left the game".
        private static int CountEnds(State st, int from, string reason, out bool leftGame)
        {
            int n = 0;
            leftGame = false;
            for (int k = from; k < st.Reasons.Count; k++)
            {
                if (st.Reasons[k] == reason) n++;
                if (st.Reasons[k] == "left the game") leftGame = true;
            }
            return n;
        }

        // The rides' ends and the door's event, hooked for a scenario (put back by PutBack); the test cart named by st.H.
        private static void Hook(State st)
        {
            st.OnDismount = reason =>
            {
                // the lists stay index for index
                string facts;
                bool noScene;
                try
                {
                    noScene = !SelfTest.PC.TryGetCurrentGameScene(out _);
                    facts = EndFacts(reason, st.H);
                }
                catch (Exception e)
                {
                    noScene = false;
                    facts = $"'{reason}' (its facts threw: {e.Message})";
                }
                st.Reasons.Add(reason);
                st.NoSceneAtEnd.Add(noScene);
                st.EndFrames.Add(Time.frameCount);
                st.Dismounts.Add(facts);
            };
            Mounts.Dismounted += st.OnDismount;
            st.OnUnhitched = (donkey, cart) => st.Unhitches.Add(new KeyValuePair<MountHandle, MountHandle>(donkey, cart));
            Mounts.Unhitched += st.OnUnhitched;
            st.OnMounted = style => st.MountedStyles.Add(style);
            Mounts.Mounted += st.OnMounted;
            st.OnTeleported = () =>
            {
                Crossing c = st.Now;
                if (c == null) return;
                try
                {
                    c.Teleported();
                }
                catch (Exception e)
                {
                    c.Error = e.Message; // never into the game's teleport
                }
            };
            PlayerController.OnPlayerTeleported += st.OnTeleported;
        }

        // Null: the baby by its parent (the same scene, within 4).
        private static string BabyOff(MountHandle baby, Mount.Instance parent)
        {
            if (baby == null) return "no baby";
            if (!baby.Exists) return "the baby GONE";
            Mount.Instance b = baby.I;
            if (b.SceneId != parent.SceneId) return $"the baby in {b.SceneId}, its parent in {parent.SceneId}";
            float d = SelfTest.Flat(b.Position, parent.Position);
            return d < 4f ? null : $"the baby {d:F1} from its parent";
        }

        private static string KeptLoaded(string sceneId)
        {
            try
            {
                return LazySingleton<GameSceneManager>.Instance.DisabledUnloadOnTeleport(sceneId) ? "kept loaded" : "unloads";
            }
            catch (Exception e)
            {
                return "? (" + e.Message + ")";
            }
        }

        private static int CountOf(GameSceneData d) => d?.wgoDataList?.Count ?? -1;

        // Every test instance's scene names its place (docs/scene-doors.md §3, the data invariant): a view's data names its
        // SceneId, a ridden one is in the keeper's scene, its scene is one the game has.
        private static void Invariant(string label)
        {
            var bad = new List<string>();
            int n = 0;
            string keeperIn = MainGame.PlayerData.currentGameSceneId;
            foreach (Mount.Instance i in Mount.All)
            {
                if (i == null || !SelfTest.IsTestOwner(i.OwnerId)) continue;
                n++;
                if (!ViewIn(i, i.SceneId)) bad.Add($"{i.Describe()} in {i.SceneId}: {ViewFacts(i)}");
                if (i.IsRidden && i.SceneId != keeperIn) bad.Add($"{i.Describe()} ridden in {keeperIn}, its SceneId {i.SceneId}");
                if (MainGame.WorldData.GetGameSceneDataById(i.SceneId) == null) bad.Add($"{i.Describe()}: no scene {i.SceneId}");
            }
            SelfTest.Check(bad.Count == 0, $"{label}: every test instance's scene names its place ({n} instance(s){(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")})");
        }

        // The ride ended at the door (stay-mounted off, or riding indoors off): one end with this reason, heard at or after the
        // arrival, never "left the game"; the mount parked in 'scene' within 1 of where it stood when the door was called
        // (the snapshot), its view (if any) there, not ridden; its baby by it.
        private static IEnumerator CheckEndedAtDoor(string label, State st, int e0, Crossing c, Mount.Instance r, MountHandle baby, SceneDoor.Snapshot snap, string scene, string reason)
        {
            yield return SelfTest.Until(() => BabyOff(baby, r) == null, 3f);
            int ends = CountEnds(st, e0, reason, out bool leftGame);
            int endFrame = st.EndFrames.Count > e0 ? st.EndFrames[e0] : -1;
            int all = st.Reasons.Count - e0;
            SelfTest.Check(ends == 1 && all == 1 && !leftGame && c.EventFrame >= 0 && endFrame >= c.EventFrame,
                $"{label}: the ride ended once, '{reason}', at the arrival or after (ends heard: {EndsSince(st, e0)}; the event at frame {c.EventFrame})");
            float off = snap != null ? SelfTest.Flat(r.Position, snap.Position) : -1f;
            SelfTest.Check(Mount.Ridden != r && r.SceneId == scene && snap != null && snap.SceneId == scene && off >= 0f && off < 1f && ViewIn(r, scene),
                $"{label}: the mount parked in {r.SceneId} (wanted {scene}) at {r.Position:F2}, {off:F2} from where it stood when the door was called ({(snap != null ? snap.SceneId + " " + snap.Position.ToString("F2") : "no snapshot")}); {ViewFacts(r)}; ridden {Mount.Ridden == r}");
            string babyOff = BabyOff(baby, r);
            SelfTest.Check(babyOff == null || babyOff == "no baby", $"{label}: the baby by its parked parent ({babyOff ?? "by it"}: {BabyFacts(baby)})");
        }

        // The ride went on through the door: no end heard; the mount ridden over there, its view and data in that scene,
        // within 1 of the keeper; its baby with it.
        private static IEnumerator CheckRodeThrough(string label, State st, int e0, Mount.Instance r, MountHandle baby, string scene)
        {
            yield return SelfTest.Until(() => Mount.Ridden != r || r.HasView, 3f);
            yield return SelfTest.Frames(2); // a Follow on the prepared view
            yield return SelfTest.Until(() => BabyOff(baby, r) == null, 3f);
            SelfTest.Check(st.Reasons.Count == e0, $"{label}: no end of the ride heard (ends heard: {EndsSince(st, e0)})");
            float d = SelfTest.Flat(r.Position, SelfTest.Keeper());
            Wgo v = r.Donkey;
            bool viewThere = v != null && v && v.Data?.WorldId == scene;
            SelfTest.Check(Mount.Ridden == r && r.SceneId == scene && viewThere && d < 1f,
                $"{label}: still riding the test mount ({Mount.Ridden == r}) in {r.SceneId} (wanted {scene}), {d:F2} from the keeper; {ViewFacts(r)}");
            string babyOff = BabyOff(baby, r);
            SelfTest.Check(babyOff == null || babyOff == "no baby", $"{label}: the baby with its parent ({babyOff ?? "by it"}: {BabyFacts(baby)})");
        }

        // The record made at the call (the Teleport prefix): from the scene left, to another, riding the test mount when it was.
        private static void CheckRecordAtCall(string label, string from, Mount.Instance ridden)
        {
            SceneDoor.Record rec = SceneDoor.Current;
            SelfTest.Check(rec != null && rec.FromScene == from && rec.Cross && !rec.Arrived && (ridden == null ? rec.Ridden == null : rec.Ridden != null && rec.Ridden.Mount == ridden),
                $"{label}: the door's record at the call: {(rec == null ? "NONE" : $"{rec.Describe()}, cross-scene {rec.Cross}, arrived {rec.Arrived}, snapshot of {(rec.Ridden != null ? rec.Ridden.Mount.FullId + " in " + rec.Ridden.SceneId : "none")}")}");
        }

        private static bool onOk;
        private static string onWhy;

        // On the test mount here: called to the keeper (into his scene, its view made there) and ridden; already riding
        // it: nothing. onOk, else onWhy.
        private static IEnumerator GetOn(MountHandle h)
        {
            onOk = false;
            onWhy = null;
            if (!h.Exists)
            {
                onWhy = "the test cart is gone";
                yield break;
            }
            if (Mount.Ridden == h.I)
            {
                onOk = true;
                yield break;
            }
            if (Mounts.IsMounted)
            {
                Mounts.Dismount("self-test");
                yield return SelfTest.Frames(2);
            }
            MountResult come = h.ComeToKeeper(true, showMessage: false);
            if (!come.Ok)
            {
                onWhy = "called to the keeper: " + come.Reason;
                yield break;
            }
            yield return SelfTest.Until(() => h.IsReady, 6f);
            MountResult ride = h.Ride(showMessage: false);
            yield return SelfTest.Until(() => Mount.Ridden == h.I && h.IsReady, 4f);
            onOk = ride.Ok && Mount.Ridden == h.I;
            if (!onOk) onWhy = ride.Ok ? "ridden, but not the ridden one after 4 s" : ride.Reason;
        }

        private static MountHandle pairH, pairBaby;

        // A test donkey with its cart at 'at' (in the keeper's scene) and a baby of it: pairH (null: none), pairBaby.
        private static IEnumerator SpawnPair(Vector3 at, bool withCart = true)
        {
            pairBaby = null;
            pairH = SelfTest.Spawn(at, true, withCart: withCart);
            if (pairH == null) yield break;
            MountHandle h = pairH;
            yield return SelfTest.Until(() => h.IsReady, 6f);
            pairBaby = Mounts.SpawnFoal(SelfTest.Owner, h, 0.6f, persist: false);
            MountHandle baby = pairBaby;
            yield return SelfTest.Until(() => baby == null || baby.IsReady, 6f);
            if (baby == null || !baby.IsReady) SelfTest.Info($"no baby for {h.I.Describe()} could be made: the babies' checks pass without one");
        }

        // A scenario's ride: stay-mounted and the two indoor switches held, a test pair spawned by the run's spot (wood
        // aboard a cart), the hooks on, the test mount ridden. pairH: null when that failed (said).
        private static IEnumerator Ride(State st, bool stay, bool rideIndoors, bool cartIndoors, bool withCart = true)
        {
            HoldStay(st, stay);
            if (stay && !MountRules.Allowed(MountFeature.StayThroughDoors))
            {
                SelfTest.Skip("another mod's feature rule doesn't allow staying mounted through doors");
                pairH = null;
                yield break;
            }
            st.Switches = new SelfTest.IndoorSwitches();
            st.Switches.Set(rideIndoors, cartIndoors);
            yield return SpawnPair(SelfTest.Spot(SelfTest.home, 4f) ?? SelfTest.home, withCart);
            st.H = pairH;
            if (pairH == null)
            {
                SelfTest.Fail("could not spawn a test donkey");
                yield break;
            }
            Hook(st);
            if (withCart)
            {
                foreach (string id in new[] { "wood", "wood" }) pairH.I.CargoRig.Inv?.AddItemToInventory(new Item(id));
            }
            yield return GetOn(pairH);
            if (!onOk)
            {
                SelfTest.Fail($"riding the test mount in {MainGame.PlayerData.currentGameSceneId}: {onWhy}");
                pairH = null;
                yield break;
            }
            st.StartSpot = SelfTest.Keeper(); // where every way back lands (BackOver's too)
            yield return SelfTest.Frames(3);
        }

        private static IEnumerator RideBody(State st)
        {
            Door door = Setup(st, out _, out GameSceneData xData, out GameSceneData startData);
            if (door == null) yield break;
            SelfTest.Info($"{st.StartScene} {KeptLoaded(st.StartScene)} when left, {door.Scene} {KeptLoaded(door.Scene)} (the game's own check, GameSceneManager.DisabledUnloadOnTeleport, read here)");
            string body0 = KeeperBody();
            yield return Ride(st, false, true, true);
            MountHandle h = pairH, baby = pairBaby;
            if (h == null) yield break;
            Mount.Instance r = h.I;
            int cargo0 = r.CargoRig.Count;
            List<string> visited = MainGame.Instance.GameSave.knowledgeSystem.visitedWorldZones;
            int visited0 = visited.Count, gd0 = MainGame.WorldData.gdPointsData.Points.Count, xWgo0 = CountOf(xData);
            var saves = new DaySkipTests.SaveWatch();

            for (int leg = 1; leg <= 2; leg++)
            {
                if (SelfTest.abort) yield break;
                bool stay = leg == 2;
                HoldStay(st, stay);
                string L = $"leg {leg} (stay-mounted {(stay ? "on" : "off")})";
                yield return GetOn(h);
                if (!onOk)
                {
                    SelfTest.Fail($"{L}: riding the test cart in {MainGame.PlayerData.currentGameSceneId}: {onWhy}");
                    yield break;
                }
                bool stayValue;
                using (Mount.Bind(r)) stayValue = Plugin.StayMountedThroughDoors.Value;
                bool stayRule = MountRules.Allowed(MountFeature.StayThroughDoors);
                if (stay && !stayRule)
                {
                    SelfTest.Skip($"{L}: another mod's feature rule doesn't allow staying mounted through doors: the leg can't run");
                    yield break;
                }
                SelfTest.Check(stayValue == stay, $"{L}: stay-mounted as the ride reads it: the setting {stayValue}, the feature rule {stayRule}");
                yield return SelfTest.Frames(3);

                // over, riding
                int e0 = st.Reasons.Count;
                SceneDoor.Snapshot snap = null;
                st.Now = new Crossing(st.StartScene, door.Scene, SelfTest.Keeper(), door.Landing, h, baby);
                yield return CrossTo(xData, door.Landing, door.Preset, () =>
                {
                    CheckRecordAtCall($"{L}, over", st.StartScene, r);
                    snap = SceneDoor.Current?.Ridden;
                }, riddenFoals: true, eachFrame: st.Now.Frame);
                Crossing over = st.Now;
                st.Now = null;
                if (!crossOk)
                {
                    SelfTest.Fail($"{L}: through the door to {door.Scene}: {crossWhy}");
                    yield break;
                }
                SelfTest.Info($"{L}, over in {crossSeconds:F1} s: {over.Facts()}");
                over.CheckDoorNoted($"{L}, over");
                over.CheckEarlyFrames($"{L}, over");
                if (!stay)
                {
                    yield return CheckEndedAtDoor($"{L}, over", st, e0, over, r, baby, snap, st.StartScene, "scene changed");
                }
                else
                {
                    yield return CheckRodeThrough($"{L}, over", st, e0, r, baby, door.Scene);
                }
                SelfTest.Check(r.CargoRig.Count == cargo0, $"{L}, over: the cart's cargo {r.CargoRig.Count} (was {cargo0})");
                Invariant($"{L}, over");

                if (stay)
                {
                    // got off over there: the place the side file would write is the keeper's scene and place
                    if (Mount.Ridden == r)
                    {
                        Mounts.Dismount("self-test");
                        yield return SelfTest.Frames(2);
                        string inX = MainGame.PlayerData.currentGameSceneId;
                        float d = SelfTest.Flat(r.Position, SelfTest.Keeper());
                        string side = Mount.BuildSideText("selftest", "t", 1, new List<Mount.Instance> { r }, withDormant: false, out _);
                        string want = $"scene\t{r.SceneId}\nposition\t{r.Position.x.ToString("R", CultureInfo.InvariantCulture)}\t{r.Position.y.ToString("R", CultureInfo.InvariantCulture)}\t{r.Position.z.ToString("R", CultureInfo.InvariantCulture)}\n";
                        SelfTest.Check(!r.IsRidden && r.SceneId == inX && d < 1.5f && ViewIn(r, inX) && side.Contains(want),
                            $"{L}: got off in {inX}: it stays in {r.SceneId} at {r.Position:F2}, {d:F2} from the keeper; {ViewFacts(r)}; the side file's dry run writes that pair {side.Contains(want)}");
                        yield return SelfTest.Until(() => h.IsReady, 2f);
                        MountResult again = h.Ride(showMessage: false);
                        yield return SelfTest.Until(() => Mount.Ridden == r && h.IsReady, 3f);
                        SelfTest.Check(again.Ok && Mount.Ridden == r, $"{L}: ridden again where it stands over there ({SelfTest.Said(again)})");
                    }
                    SelfTest.Info($"{door.Scene}'s objects in the save's data: {CountOf(xData)} ({xWgo0} before the round)");
                }
                else
                {
                    // on foot over there: the mount called over and ridden
                    yield return GetOn(h);
                    SelfTest.Check(onOk && r.SceneId == door.Scene, $"{L}: the parked mount called over to {door.Scene} and ridden ({(onOk ? "riding" : onWhy)}; its scene {r.SceneId})");
                    if (!onOk) yield break;
                    yield return SelfTest.Until(() => BabyOff(baby, r) == null, 3f);
                }

                // back, riding
                int e2 = st.Reasons.Count;
                SceneDoor.Snapshot snapBack = null;
                st.Now = new Crossing(door.Scene, st.StartScene, SelfTest.Keeper(), st.StartSpot, h, baby);
                yield return CrossTo(startData, st.StartSpot, st.StartPreset, () =>
                {
                    CheckRecordAtCall($"{L}, back", door.Scene, r);
                    snapBack = SceneDoor.Current?.Ridden;
                }, riddenFoals: true, eachFrame: st.Now.Frame);
                Crossing back = st.Now;
                st.Now = null;
                if (!crossOk)
                {
                    SelfTest.Fail($"{L}: back through the door to {st.StartScene}: {crossWhy}");
                    yield break;
                }
                SelfTest.Info($"{L}, back in {crossSeconds:F1} s ({door.Scene} {(Mount.LoadedScene(door.Scene) == null ? "unloaded" : "still loaded")}): {back.Facts()}");
                back.CheckDoorNoted($"{L}, back");
                back.CheckEarlyFrames($"{L}, back");
                if (!stay)
                {
                    yield return CheckEndedAtDoor($"{L}, back", st, e2, back, r, baby, snapBack, door.Scene, "scene changed");
                    bool unloaded = Mount.LoadedScene(door.Scene) == null;
                    SelfTest.Check(!unloaded || !r.HasViewObject, $"{L}, back: parked over there by its door, {(unloaded ? "that scene unloaded: no view" : "that scene still loaded")} ({ViewFacts(r)})");
                }
                else
                {
                    SelfTest.Check(back.NotMountedFrames == 0, $"{L}, back: mounted on every frame of the crossing ({back.NotMountedFrames} of {back.Frames} not)");
                    yield return CheckRodeThrough($"{L}, back", st, e2, r, baby, st.StartScene);
                }
                CountEnds(st, e2, "left the game", out bool leftGame);
                SelfTest.Check(!leftGame, $"{L}, back: never 'left the game' (ends heard: {EndsSince(st, e2)})");
                SelfTest.Check(r.CargoRig.Count == cargo0, $"{L}, back: the cart's cargo {r.CargoRig.Count} (was {cargo0})");
                Invariant($"{L}, back");
            }

            // a ride and a dismount here: the keeper's pose and speed as at the start
            yield return GetOn(h);
            SelfTest.Info($"the test cart called to the keeper and ridden here: {(onOk ? "riding it" : "NOT riding: " + onWhy)}; the baby {BabyFacts(baby)}");
            if (onOk)
            {
                Mounts.Dismount("self-test");
                yield return SelfTest.Frames(3);
            }
            yield return SelfTest.Until(() => KeeperBody() == body0, 1f);
            SelfTest.Check(KeeperBody() == body0, $"the keeper back on foot as at the start after a ride and a dismount here: {KeeperBody()} (at the start: {body0})");

            // nothing saved
            saves.Check("over the four crossings");
            int gd1 = MainGame.WorldData.gdPointsData.Points.Count;
            if (visited.Count != visited0 || gd1 != gd0) SelfTest.Warn($"the crossings changed the game's data in memory (not saved): visited zones {visited0} -> {visited.Count}, GD points {gd0} -> {gd1} (a scene's first visit registers its points; the door was picked as visited and quiet)");
            SelfTest.Info($"{door.Scene}'s objects in the save's data (in memory, not saved): {xWgo0} before the round, {CountOf(xData)} now (a view of ours spawned there and left in its data would show)");
        }

        // ------------------------------------------------------------------ the settings out of the box

        // The door ridden through with the API's own defaults (defaults.cfg): stay-mounted off, riding indoors off, the cart
        // indoors off. The first row decides: the ride ends at the arrival ("scene changed"), the mount and its cart parked
        // at the door in this scene where they stood (no cart left on its own: no Unhitched), the baby by them, never "left
        // the game"; back on foot.
        internal static IEnumerator DefaultsThroughSceneDoor() => Stepped(DefaultsBody);

        private static IEnumerator DefaultsBody(State st)
        {
            Door door = Setup(st, out _, out GameSceneData xData, out GameSceneData startData);
            if (door == null) yield break;
            yield return Ride(st, false, false, false);
            MountHandle h = pairH, baby = pairBaby;
            if (h == null) yield break;
            Mount.Instance r = h.I;
            int cargo0 = r.CargoRig.Count;
            int e0 = st.Reasons.Count;
            SceneDoor.Snapshot snap = null;
            st.Now = new Crossing(st.StartScene, door.Scene, SelfTest.Keeper(), door.Landing, h, baby);
            yield return CrossTo(xData, door.Landing, door.Preset, () =>
            {
                CheckRecordAtCall("over", st.StartScene, r);
                snap = SceneDoor.Current?.Ridden;
            }, eachFrame: st.Now.Frame);
            Crossing over = st.Now;
            st.Now = null;
            if (!crossOk)
            {
                SelfTest.Fail($"through the door to {door.Scene}: {crossWhy}");
                yield break;
            }
            SelfTest.Info($"over in {crossSeconds:F1} s: {over.Facts()}");
            yield return CheckEndedAtDoor("over with the defaults", st, e0, over, r, baby, snap, st.StartScene, "scene changed");
            SelfTest.Check(r.HasCart && st.Unhitches.Count == 0 && r.CargoRig.Count == cargo0, $"over with the defaults: the cart stays with the mount ({r.HasCart}), no Unhitched ({st.Unhitches.Count}), its cargo {r.CargoRig.Count} (was {cargo0})");
            over.CheckEarlyFrames("over with the defaults");
            Invariant("over with the defaults");
            yield return CrossTo(startData, st.StartSpot, st.StartPreset, null);
            if (!crossOk)
            {
                SelfTest.Fail($"back on foot to {st.StartScene}: {crossWhy}");
                yield break;
            }
            SelfTest.Check(r.SceneId == st.StartScene && !r.IsRidden && snap != null && SelfTest.Flat(r.Position, snap.Position) < 1f,
                $"back on foot: the mount where it was parked, in {r.SceneId} at {r.Position:F2}");
            Invariant("back on foot");
        }

        // ------------------------------------------------------------------ riding indoors off, stay-mounted on

        // Stay-mounted on, riding indoors off, through the door into an indoor scene (skipped when it lands outdoors): the
        // ride ends at the arrival with "indoors", the mount and its cart parked at the door in this scene where they
        // stood, the baby by them; back on foot.
        internal static IEnumerator IndoorsThroughSceneDoor() => Stepped(IndoorsBody);

        private static IEnumerator IndoorsBody(State st)
        {
            Door door = Setup(st, out _, out GameSceneData xData, out GameSceneData startData);
            if (door == null) yield break;
            yield return Ride(st, true, false, false);
            MountHandle h = pairH, baby = pairBaby;
            if (h == null) yield break;
            Mount.Instance r = h.I;
            int e0 = st.Reasons.Count;
            SceneDoor.Snapshot snap = null;
            st.Now = new Crossing(st.StartScene, door.Scene, SelfTest.Keeper(), door.Landing, h, baby);
            yield return CrossTo(xData, door.Landing, door.Preset, () =>
            {
                CheckRecordAtCall("over", st.StartScene, r);
                snap = SceneDoor.Current?.Ridden;
            }, eachFrame: st.Now.Frame);
            Crossing over = st.Now;
            st.Now = null;
            if (!crossOk)
            {
                SelfTest.Fail($"through the door to {door.Scene}: {crossWhy}");
                yield break;
            }
            SelfTest.Info($"over in {crossSeconds:F1} s: {over.Facts()}");
            if (!Mount.Instance.IsIndoors())
            {
                SelfTest.Skip($"the door lands outdoors in {door.Scene} (light '{EnvironmentEngine.Instance?.TimesOfDay?.name}'): riding indoors off doesn't apply there");
                yield break;
            }
            yield return CheckEndedAtDoor("over into an indoor scene, riding indoors off", st, e0, over, r, baby, snap, st.StartScene, "indoors");
            SelfTest.Check(r.HasCart && st.Unhitches.Count == 0, $"over: the cart stays with the mount ({r.HasCart}), no Unhitched ({st.Unhitches.Count})");
            Invariant("over, riding indoors off");
            yield return CrossTo(startData, st.StartSpot, st.StartPreset, null);
            if (!crossOk) SelfTest.Fail($"back on foot to {st.StartScene}: {crossWhy}");
        }

        // ------------------------------------------------------------------ the cart left at a scene door

        // Stay-mounted on, riding indoors on, the cart indoors off, through the door into an indoor scene (skipped when the
        // door lands outdoors: the cart is allowed there): the cart stays at the door in this scene where it stood, with its
        // cargo (Unhitched once, no end of the ride), the mount goes on under the keeper over there in the Ride style with
        // its baby; back still riding, the mount comes along, the cart stays.
        internal static IEnumerator CartLeftAtSceneDoor() => Stepped(CartLeftBody);

        private static IEnumerator CartLeftBody(State st)
        {
            Door door = Setup(st, out _, out GameSceneData xData, out GameSceneData startData);
            if (door == null) yield break;
            yield return Ride(st, true, true, false);
            MountHandle h = pairH, baby = pairBaby;
            if (h == null) yield break;
            Mount.Instance r = h.I;
            int cargo0 = r.CargoRig.Count;
            int e0 = st.Reasons.Count;
            int m0 = st.MountedStyles.Count;
            SceneDoor.Snapshot snap = null;
            st.Now = new Crossing(st.StartScene, door.Scene, SelfTest.Keeper(), door.Landing, h, baby);
            yield return CrossTo(xData, door.Landing, door.Preset, () =>
            {
                CheckRecordAtCall("over", st.StartScene, r);
                snap = SceneDoor.Current?.Ridden;
            }, riddenFoals: true, eachFrame: st.Now.Frame);
            Crossing over = st.Now;
            st.Now = null;
            if (!crossOk)
            {
                SelfTest.Fail($"through the door to {door.Scene}: {crossWhy}");
                yield break;
            }
            SelfTest.Info($"over in {crossSeconds:F1} s: {over.Facts()}");
            if (!Mount.Instance.IsIndoors())
            {
                SelfTest.Skip($"the door lands outdoors in {door.Scene} (light '{EnvironmentEngine.Instance?.TimesOfDay?.name}'): the cart is allowed there, nothing is left at the door");
                yield break;
            }
            SelfTest.Check(snap != null && snap.CartCantStay == null, $"the cart's ground at the door judged when it was called: {(snap == null ? "no snapshot" : snap.CartCantStay ?? "it may stay")}");
            yield return CheckRodeThrough("over, the cart not allowed indoors", st, e0, r, baby, door.Scene);
            MountHandle cart = st.Unhitches.Count == 1 && st.Unhitches[0].Key == h ? st.Unhitches[0].Value : null;
            Mount.Instance c = cart != null && cart.Exists ? cart.I : null;
            float off = c != null && snap != null ? SelfTest.Flat(c.Position, snap.CartStand) : -1f;
            SelfTest.Check(!r.HasCart && c != null && !c.HasDonkey && c.HasCart && c.SceneId == st.StartScene && off >= 0f && off < 1f && c.CargoRig.Count == cargo0 && ViewIn(c, st.StartScene),
                $"over: the mount rides on in the Ride style ({!r.HasCart}); Unhitched heard {st.Unhitches.Count} time(s); the cart left {(c == null ? "NONE" : $"in {c.SceneId} at {c.Position:F2}, {off:F2} from where it stood at the door, {c.CargoRig.Count} item(s) (was {cargo0}), {ViewFacts(c)}")}");
            int mounteds = st.MountedStyles.Count - m0;
            SelfTest.Check(mounteds == 1 && st.MountedStyles[m0] == MountStyle.Ride, $"over: Mounted heard once, in the Ride style, as after a same-scene door's unhitch ({mounteds} time(s){(mounteds > 0 ? ", " + st.MountedStyles[m0] : "")})");
            Invariant("over, the cart left at the door");
            int e2 = st.Reasons.Count;
            st.Now = new Crossing(door.Scene, st.StartScene, SelfTest.Keeper(), st.StartSpot, h, baby);
            yield return CrossTo(startData, st.StartSpot, st.StartPreset, null, riddenFoals: true, eachFrame: st.Now.Frame);
            Crossing back = st.Now;
            st.Now = null;
            if (!crossOk)
            {
                SelfTest.Fail($"back through the door to {st.StartScene}: {crossWhy}");
                yield break;
            }
            yield return CheckRodeThrough("back, riding without the cart", st, e2, r, baby, st.StartScene);
            SelfTest.Check(back.NotMountedFrames == 0 && c != null && cart.Exists && c.SceneId == st.StartScene && st.Unhitches.Count == 1,
                $"back: mounted on every frame of the crossing ({back.NotMountedFrames} not); the cart still at the door in {(c != null ? c.SceneId : "NONE")}, Unhitched heard {st.Unhitches.Count} time(s)");
            Invariant("back without the cart");
        }

        // ------------------------------------------------------------------ the map's fast travel

        private const string MapPointId = "milestone_teleport_point"; // the map's own point of a milestone (MapPageWidget.OnPressMapMilestone)

        // A map point (the map's own GD point id) in another scene than these, the player has been to, whose landing tells
        // the game nothing (LandingNotQuiet), the first in a fixed order; its light as PickDoor finds a door's without one.
        private static GDPointData PickMapPoint(string notIn1, string notIn2, out string preset, out string why)
        {
            preset = null;
            var points = new List<GDPointData>();
            foreach (GDPointData p in MainGame.WorldData.gdPointsData.Points)
            {
                if (p == null || p.Id != MapPointId || string.IsNullOrEmpty(p.GameSceneDataId) || p.GameSceneDataId == notIn1 || p.GameSceneDataId == notIn2) continue;
                points.Add(p);
            }
            points.Sort((a, b) =>
            {
                int k = string.CompareOrdinal(a.GameSceneDataId, b.GameSceneDataId);
                if (k == 0) k = a.Position.x.CompareTo(b.Position.x);
                return k != 0 ? k : a.Position.z.CompareTo(b.Position.z);
            });
            var passed = new List<string>();
            foreach (GDPointData p in points)
            {
                GameSceneData sd = MainGame.WorldData.GetGameSceneDataById(p.GameSceneDataId);
                string loud = sd == null ? "its scene has no data" : LandingNotQuiet(sd, p.Position);
                if (loud != null)
                {
                    passed.Add($"{p.GameSceneDataId} at {p.Position:F1}: {loud}");
                    continue;
                }
                GameSceneConfig cfg = Config(p.GameSceneDataId);
                bool inside = false;
                if (cfg != null) foreach (IndoorAreaData a in cfg.IndoorAreas) if (a != null && a.ContainsXZ(p.Position)) inside = true;
                preset = inside ? SelfTest.IndoorPreset : TeleportDataBase.DEFAULT_ENVIRONMENT_PRESET;
                why = passed.Count == 0 ? null : string.Join("; ", passed);
                return p;
            }
            why = points.Count == 0 ? $"no map point ({MapPointId}) in another scene" : string.Join("; ", passed);
            return null;
        }

        // Riding with the map's own teleport (GDPointTeleportData to a milestone's point) to another scene the player has
        // been to, in two legs: stay-mounted off, the mount stays where the map was opened ("scene changed" at the arrival,
        // parked there), back on foot; stay-mounted on, it comes along (ridden over there, its baby with it), back riding.
        internal static IEnumerator MapTravel() => Stepped(MapBody);

        private static IEnumerator MapBody(State st)
        {
            if (!SetupStart(st, out _)) yield break;
            GDPointData point = PickMapPoint(st.StartScene, null, out string preset, out string passedOver);
            if (passedOver != null) SelfTest.Info("map points passed over: " + passedOver);
            if (point == null)
            {
                SelfTest.Skip("no map point in another scene the player has been to lands quietly: " + (passedOver ?? "none"));
                yield break;
            }
            string y = point.GameSceneDataId;
            GameSceneData startData = MainGame.WorldData.GetGameSceneDataById(st.StartScene);
            st.X = y;
            SelfTest.Info($"the map point: in {y} at {point.Position:F1}, light '{preset}'");
            yield return Ride(st, false, true, true);
            MountHandle h = pairH, baby = pairBaby;
            if (h == null) yield break;
            Mount.Instance r = h.I;
            for (int leg = 1; leg <= 2; leg++)
            {
                bool stay = leg == 2;
                string L = $"map travel, stay-mounted {(stay ? "on" : "off")}";
                HoldStay(st, stay);
                if (stay && !MountRules.Allowed(MountFeature.StayThroughDoors))
                {
                    SelfTest.Skip($"{L}: another mod's feature rule doesn't allow staying mounted through doors");
                    yield break;
                }
                yield return GetOn(h);
                if (!onOk)
                {
                    SelfTest.Fail($"{L}: riding the test mount here: {onWhy}");
                    yield break;
                }
                yield return SelfTest.Frames(3);
                int e0 = st.Reasons.Count;
                SceneDoor.Snapshot snap = null;
                st.Now = new Crossing(st.StartScene, y, SelfTest.Keeper(), point.Position, h, baby);
                yield return CrossWith(new GDPointTeleportData(point, preset), y, point.Position, () =>
                {
                    CheckRecordAtCall(L, st.StartScene, r);
                    snap = SceneDoor.Current?.Ridden;
                }, riddenFoals: true, eachFrame: st.Now.Frame);
                Crossing over = st.Now;
                st.Now = null;
                if (!crossOk)
                {
                    SelfTest.Fail($"{L}: to the map point in {y}: {crossWhy}");
                    yield break;
                }
                SelfTest.Info($"{L}, over in {crossSeconds:F1} s: {over.Facts()}");
                if (stay) yield return CheckRodeThrough(L, st, e0, r, baby, y);
                else yield return CheckEndedAtDoor(L, st, e0, over, r, baby, snap, st.StartScene, "scene changed");
                Invariant(L);
                int e2 = st.Reasons.Count;
                st.Now = new Crossing(y, st.StartScene, SelfTest.Keeper(), st.StartSpot, h, baby);
                yield return CrossTo(startData, st.StartSpot, st.StartPreset, null, riddenFoals: true, eachFrame: st.Now.Frame);
                st.Now = null;
                if (!crossOk)
                {
                    SelfTest.Fail($"{L}: back to {st.StartScene}: {crossWhy}");
                    yield break;
                }
                if (stay) yield return CheckRodeThrough($"{L}, back", st, e2, r, baby, st.StartScene);
                CountEnds(st, e0, "left the game", out bool leftGame);
                SelfTest.Check(!leftGame, $"{L}: never 'left the game' (ends heard: {EndsSince(st, e0)})");
                Invariant($"{L}, back");
            }
        }

        // ------------------------------------------------------------------ from one other scene to another

        // Riding with stay-mounted on through the door to its scene, from there with the map's teleport to a third scene the
        // player has been to (skipped when there is none that lands quietly), and back: the mount comes along each time,
        // its scene the keeper's, its baby with it.
        internal static IEnumerator OtherToOther() => Stepped(OtherBody);

        private static IEnumerator OtherBody(State st)
        {
            Door door = Setup(st, out _, out GameSceneData xData, out GameSceneData startData);
            if (door == null) yield break;
            GDPointData point = PickMapPoint(st.StartScene, door.Scene, out string preset, out string passedOver);
            if (point == null)
            {
                SelfTest.Skip($"no third scene the player has been to with a quiet map point (not {st.StartScene}, not {door.Scene}): {passedOver ?? "none"}");
                yield break;
            }
            string y = point.GameSceneDataId;
            SelfTest.Info($"the third scene: {y}, the map point at {point.Position:F1}, light '{preset}'");
            yield return Ride(st, true, true, true);
            MountHandle h = pairH, baby = pairBaby;
            if (h == null) yield break;
            Mount.Instance r = h.I;
            int e0 = st.Reasons.Count;
            yield return CrossTo(xData, door.Landing, door.Preset, () => CheckRecordAtCall("to the second scene", st.StartScene, r), riddenFoals: true);
            if (!crossOk)
            {
                SelfTest.Fail($"through the door to {door.Scene}: {crossWhy}");
                yield break;
            }
            yield return CheckRodeThrough($"in {door.Scene}", st, e0, r, baby, door.Scene);
            Invariant($"in {door.Scene}");
            int e1 = st.Reasons.Count;
            yield return CrossWith(new GDPointTeleportData(point, preset), y, point.Position, () => CheckRecordAtCall("to the third scene", door.Scene, r), riddenFoals: true);
            if (!crossOk)
            {
                SelfTest.Fail($"from {door.Scene} to the map point in {y}: {crossWhy}");
                yield break;
            }
            yield return CheckRodeThrough($"from {door.Scene} into {y}", st, e1, r, baby, y);
            Invariant($"in {y}");
            int e2 = st.Reasons.Count;
            yield return CrossTo(startData, st.StartSpot, st.StartPreset, () => CheckRecordAtCall("back", y, r), riddenFoals: true);
            if (!crossOk)
            {
                SelfTest.Fail($"back to {st.StartScene}: {crossWhy}");
                yield break;
            }
            yield return CheckRodeThrough($"from {y} back", st, e2, r, baby, st.StartScene);
            Invariant("back");
        }

        // ------------------------------------------------------------------ a refused teleport

        // A door the game refuses (its CanTeleport says no: the game logs the error and returns false, nothing fades or moves).
        private sealed class RefusingDoor : TeleportDataBase
        {
            internal const string Error = "a self-test's door that refuses on purpose (expected)";
            private readonly GameSceneData scene;
            private readonly Vector3 to;

            internal RefusingDoor(GameSceneData scene, Vector3 to) : base(DEFAULT_ENVIRONMENT_PRESET)
            {
                this.scene = scene;
                this.to = to;
            }

            public override string GetDestinationId() => DoorId;

            public override GameSceneData GetDestinationSceneData() => scene;

            public override Vector3 GetPosition() => to;

            public override bool CanTeleport(out string error)
            {
                error = Error;
                return false;
            }
        }

        // Riding, a teleport to another scene the game refuses: false back, no record left (the one before it, none, stays),
        // still riding where he was, the door's control his.
        internal static IEnumerator RefusedTeleport()
        {
            var st = new State();
            try
            {
                if (!SetupStart(st, out _)) yield break;
                GameSceneData other = null;
                foreach (GameSceneData sd in MainGame.WorldData.gameSceneDataList) if (sd != null && sd.id != st.StartScene) { other = sd; break; }
                if (other == null)
                {
                    SelfTest.Skip("the game has no other scene");
                    yield break;
                }
                yield return Ride(st, false, true, true, withCart: false);
                MountHandle h = pairH;
                if (h == null) yield break;
                SceneDoor.Record before = SceneDoor.Current;
                Vector3 k0 = SelfTest.Keeper();
                bool started;
                Mount.TestDoorQuiet = true; // the morgue's door note isn't taken
                try
                {
                    started = PlayerController.Teleport(new RefusingDoor(other, k0));
                }
                finally
                {
                    Mount.TestDoorQuiet = false;
                }
                SelfTest.Info($"the game's own error line expected in its log: \"{RefusingDoor.Error}\"");
                SelfTest.Check(!started && ReferenceEquals(SceneDoor.Current, before), $"a refused teleport to {other.id}: the game said {(started ? "STARTED" : "no")}, the door's record {(ReferenceEquals(SceneDoor.Current, before) ? "as before (" + (before == null ? "none" : before.Describe()) + ")" : "CHANGED to " + SceneDoor.Current?.Describe())}");
                yield return SelfTest.Frames(3);
                SelfTest.Check(Mount.Ridden == h.I && SelfTest.Flat(SelfTest.Keeper(), k0) < 0.1f && SelfTest.PC.IsControlEnabledByType(TakenControlType.ByTeleport) && SceneDoor.Current == before,
                    $"after it: still riding the test mount ({Mount.Ridden == h.I}), the keeper {SelfTest.Flat(SelfTest.Keeper(), k0):F2} from where he was, the door's control {(SelfTest.PC.IsControlEnabledByType(TakenControlType.ByTeleport) ? "his" : "TAKEN")}, no record ({SceneDoor.Current == null})");
            }
            finally
            {
                PutBack(st);
            }
        }

        // ------------------------------------------------------------------ the registry's decision without a scene

        // SceneDoor.DecideNoScene, alone, case by case as the design's table writes them (docs/scene-doors.md §3 step 4): the
        // game gone, every instance goes (none: nothing); no ride, nothing; out of the game (the menu, a teleport it
        // cancelled), the ride ends; a teleport under way, the ride waits; otherwise it ends, said as odd.
        private struct NoSceneCase
        {
            internal bool Gone, Any, Riding, InGame, InFlight;
            internal SceneDoor.NoScene Want;
        }

        private static readonly NoSceneCase[] NoSceneCases =
        {
            //         gone          instances    riding         in game        a teleport under way
            new NoSceneCase { Gone = true,  Any = true,  Riding = true,  InGame = true,  InFlight = true,  Want = SceneDoor.NoScene.CleanupAll },
            new NoSceneCase { Gone = true,  Any = true,  Riding = false, InGame = false, InFlight = false, Want = SceneDoor.NoScene.CleanupAll },
            new NoSceneCase { Gone = true,  Any = false, Riding = false, InGame = true,  InFlight = true,  Want = SceneDoor.NoScene.Nothing },
            new NoSceneCase { Gone = false, Any = true,  Riding = false, InGame = true,  InFlight = true,  Want = SceneDoor.NoScene.Nothing },
            new NoSceneCase { Gone = false, Any = true,  Riding = false, InGame = false, InFlight = false, Want = SceneDoor.NoScene.Nothing },
            new NoSceneCase { Gone = false, Any = true,  Riding = true,  InGame = false, InFlight = false, Want = SceneDoor.NoScene.EndRide },
            new NoSceneCase { Gone = false, Any = true,  Riding = true,  InGame = false, InFlight = true,  Want = SceneDoor.NoScene.EndRide },
            new NoSceneCase { Gone = false, Any = true,  Riding = true,  InGame = true,  InFlight = true,  Want = SceneDoor.NoScene.Hold },
            new NoSceneCase { Gone = false, Any = false, Riding = true,  InGame = true,  InFlight = true,  Want = SceneDoor.NoScene.Hold },
            new NoSceneCase { Gone = false, Any = true,  Riding = true,  InGame = true,  InFlight = false, Want = SceneDoor.NoScene.EndRideOdd },
        };

        internal static IEnumerator NoSceneDecision()
        {
            var bad = new List<string>();
            int n = 0;
            foreach (NoSceneCase c in NoSceneCases)
            {
                n++;
                SceneDoor.NoScene got = SceneDoor.DecideNoScene(c.Gone, c.Any, c.Riding, c.InGame, c.InFlight);
                if (got != c.Want) bad.Add($"gone {c.Gone}, instances {c.Any}, riding {c.Riding}, in game {c.InGame}, a teleport under way {c.InFlight}: {got} (wanted {c.Want})");
            }
            SelfTest.Check(bad.Count == 0, $"the registry's decision for a frame without a scene, {n} cases: {(bad.Count == 0 ? "each as designed (gone: clean up; no ride: nothing; out of the game: the ride ends; a teleport under way: it waits; else it ends, warned)" : string.Join("; ", bad))}");
            yield break;
        }

        // The keeper back on the start scene's side, whatever the body did (the run's other scenarios and the bench's own
        // cleanup put him at the run's spot in that scene): over the door again, twice at most.
        private static IEnumerator BackOver(State st)
        {
            if (st.StartScene == null) yield break; // the body left before it held anything
            if (MainGame.PlayerData.currentGameSceneId != st.StartScene)
            {
                GameSceneData startData = MainGame.WorldData.GetGameSceneDataById(st.StartScene);
                // a teleport still running: its end first (not cut short by a stop of the run)
                float end = Time.unscaledTime + 90f;
                while (Time.unscaledTime < end && !SelfTest.PC.IsControlEnabledByType(TakenControlType.ByTeleport)) yield return null;
                for (int attempt = 1; attempt <= 2 && MainGame.PlayerData.currentGameSceneId != st.StartScene; attempt++)
                {
                    yield return CrossTo(startData, st.StartSpot, st.StartPreset, null);
                    if (!crossOk) SelfTest.Info($"bringing the keeper back to {st.StartScene}, attempt {attempt}: {crossWhy}");
                }
                if (MainGame.PlayerData.currentGameSceneId != st.StartScene)
                {
                    SelfTest.Fail($"the keeper could not be brought back to {st.StartScene} (he is in {MainGame.PlayerData.currentGameSceneId}): the run can't go on; load the save");
                }
            }
        }

        // Everything else back, in the finally: no frames needed.
        private static void PutBack(State st)
        {
            if (st.OnDismount != null) Mounts.Dismounted -= st.OnDismount;
            if (st.OnTeleported != null) PlayerController.OnPlayerTeleported -= st.OnTeleported;
            if (st.OnUnhitched != null) Mounts.Unhitched -= st.OnUnhitched;
            if (st.OnMounted != null) Mounts.Mounted -= st.OnMounted;
            st.Now = null;
            Mount.TestDoorQuiet = false;
            Mount.TestDoorRiddenFoalsOnly = false;
            if (st.StartScene == null) return;
            try
            {
                if (Mounts.IsMounted) Mounts.Dismount("self-test");
            }
            catch (Exception e)
            {
                SelfTest.Warn("ending the ride after the door scenario failed: " + e.Message);
            }
            if (MainGame.PlayerData.currentGameSceneId == st.StartScene) SelfTest.RemoveChest();
            foreach (MountHandle h in Mounts.InstancesOf(SelfTest.Owner)) if (h.Exists) h.Remove(); // a cart left at a door too, and one whose scene isn't loaded
            var left = new List<string>();
            foreach (Mount.Instance i in new List<Mount.Instance>(Mount.All)) if (i != null && SelfTest.IsTestOwner(i.OwnerId)) left.Add($"{i.Describe()} in {i.SceneId}");
            if (left.Count > 0) SelfTest.Fail($"{left.Count} test instance(s) still registered after the door scenario's removal: {string.Join("; ", left)}");
            st.Switches?.Restore();
            if (st.StayHeld)
            {
                Mounts.Behaviour.ClearAny("StayMountedThroughDoors");
                if (st.StayOwner != null && st.StayWas != null) Mounts.Behaviour.Set(st.StayOwner, "StayMountedThroughDoors", st.StayWas);
            }
            if (st.StartPreset != null && EnvironmentEngine.Instance?.TimesOfDay?.name != st.StartPreset) EnvironmentEngine.Instance.SetTimeOfDayPreset(st.StartPreset);
        }
    }
}
