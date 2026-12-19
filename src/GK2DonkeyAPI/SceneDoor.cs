using System;
using HarmonyLib;
using LazyBearTechnology;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // Every teleport of the keeper, noted at its one entry point (docs/scene-doors.md §3): a door, the map's fast travel,
    // a script's or a fight's move all go through PlayerController.Teleport, and OnPlayerTeleported (the arrival) has one
    // caller, inside it. The record is made in the Teleport prefix, before anything has faded or moved: where the keeper
    // left from (his scene and place), where to, the light, whether the scene left stays loaded, the save, and when he
    // rides, a snapshot of the ridden mount (its scene, its grounded place, its facing, the cart's point and where a cart
    // left there would stand, whether the cart may stay there, judged now with him on it). A refused teleport leaves no
    // record (the postfix). A second teleport before the arrival keeps the first one's start (scene, place, snapshot).
    //
    // The arrival (Mount.OnKeeperTeleported) only marks the record; the work is done by the ridden mount's next frame
    // (Mount.Instance.HandleSceneDoor), under the black screen: the mount, its cart and its babies end up wholly in the
    // destination or parked at the door in the scene left, never in between. The record ends when the door gives
    // control back, with a new save, when the game leaves to the menu, or after SafetySeconds.
    internal static class SceneDoor
    {
        // The ridden mount as it was when the door was called: the place a ride that ends at the door parks it.
        internal sealed class Snapshot
        {
            internal Mount.Instance Mount;
            internal string SceneId;
            internal Vector3 Position;    // grounded: a ride in the air parks under where it flew
            internal float FacingX;
            internal Vector3 CartPoint;
            internal Vector3 CartStand;   // where the free cart stands when the cart is left here (Unhitch's place)
            internal string CartCantStay; // null: the cart may stay at the door; else why not (judged with the keeper on it)
            internal bool Judged;         // taken at the door (false: taken at the arrival, nothing judged)
        }

        internal sealed class Record
        {
            internal string FromScene, ToScene, Preset, DestinationId;
            internal Vector3 FromPos;
            internal bool Cross, FromKeptLoaded;
            internal object Save;
            internal int Frame, ArrivedFrame = -1;
            internal float At;
            internal bool Arrived, Handled, HoldSaid;
            internal Snapshot Ridden; // null: on foot when the door was called

            internal string Describe() => $"{FromScene} -> {ToScene ?? "the same scene"} ({DestinationId ?? "?"}, light '{Preset}')";
        }

        // The ride a door may still change: the record of the last teleport until its control comes back.
        internal static Record Current { get; private set; }

        // A crossing measured takes 1.3-1.7 s (docs/scene-doors.md §1); a record this old is left behind.
        internal const float SafetySeconds = 120f;

        // The prefix: the record, before anything of the teleport ran. Returns the record it replaces (put back by End when
        // the game refuses the teleport).
        internal static Record Begin(TeleportDataBase td)
        {
            Record prev = Current;
            PlayerData pd = MainGame.PlayerData;
            if (td == null || pd == null || MainGame.Instance == null)
            {
                return prev;
            }
            // A second teleport before the first one's arrival, or before the ridden mount's frame handled that arrival:
            // the mount still stands where the first one's snapshot says, so the first start is kept.
            bool chained = prev != null && (!prev.Arrived || prev.Cross && !prev.Handled && prev.Ridden != null && Mount.Ridden != null);
            var r = new Record
            {
                FromScene = chained ? prev.FromScene : pd.currentGameSceneId,
                FromPos = chained ? prev.FromPos : pd.position.Value,
                Preset = string.IsNullOrEmpty(td.environmentPreset) ? TeleportDataBase.DEFAULT_ENVIRONMENT_PRESET : td.environmentPreset, // as Teleport fills it
                Save = MainGame.Instance.GameSave,
                Frame = Time.frameCount,
                At = Time.unscaledTime,
            };
            try
            {
                r.ToScene = td.GetDestinationSceneData()?.id;
                r.DestinationId = td.GetDestinationId();
            }
            catch (Exception e)
            {
                Plugin.Log.LogInfo("Door: the teleport's destination could not be read: " + e.Message);
            }
            r.Cross = r.ToScene != null && r.ToScene != r.FromScene;
            try
            {
                r.FromKeptLoaded = LazySingleton<GameSceneManager>.Instance.DisabledUnloadOnTeleport(r.FromScene);
            }
            catch
            {
                r.FromKeptLoaded = false;
            }
            if (chained)
            {
                r.Ridden = prev.Ridden;
            }
            else if (Mount.Ridden != null)
            {
                Mount.Instance m = Mount.Ridden;
                using (Mount.Bind(m))
                {
                    r.Ridden = m.TakeDoorSnapshot(MainGame.PlayerController, atTheDoor: true);
                }
            }
            Current = r;
            return prev;
        }

        // The postfix: a refused teleport (CanTeleport said no; nothing faded or moved) leaves the record as it was.
        internal static void End(Record previous, bool started)
        {
            if (!started)
            {
                Current = previous;
            }
        }

        // PlayerController.OnPlayerTeleported: the keeper is in the destination now. Only marked here (this runs inside the
        // game's own async teleport); null when no teleport was noted.
        internal static Record OnArrived()
        {
            Record r = Current;
            if (r != null && !r.Arrived)
            {
                r.Arrived = true;
                r.ArrivedFrame = Time.frameCount;
            }
            return r;
        }

        // A teleport is under way: noted, the door's control (ByTeleport) still taken, the game still in game with the same
        // save, not older than SafetySeconds. Read live (the registry's frames without a current scene ask it).
        internal static bool InFlight(PlayerController pc)
        {
            Record r = Current;
            if (r == null || pc == null)
            {
                return false;
            }
            try
            {
                return !pc.IsControlEnabledByType(TakenControlType.ByTeleport) && MainGame.Instance != null
                    && MainGame.Instance.gameState == MainGame.GameState.InGame && ReferenceEquals(r.Save, MainGame.Instance.GameSave)
                    && Time.unscaledTime - r.At <= SafetySeconds;
            }
            catch
            {
                return false;
            }
        }

        // The end of a registry frame in a game: the record goes once the door gave control back (the ridden frame before
        // this one has handled its arrival), with another save, out of the game, or after SafetySeconds.
        internal static void Tick(PlayerController pc)
        {
            Record r = Current;
            if (r == null)
            {
                return;
            }
            float age = Time.unscaledTime - r.At;
            if (MainGame.Instance == null || !ReferenceEquals(r.Save, MainGame.Instance.GameSave))
            {
                Clear("another game");
            }
            else if (MainGame.Instance.gameState != MainGame.GameState.InGame)
            {
                Clear("the game left to the menu");
            }
            else if (pc != null && pc.IsControlEnabledByType(TakenControlType.ByTeleport))
            {
                string line = $"Door: {r.Describe()}: control back after {age:F1} s ({Time.frameCount - r.Frame} frame(s)), {(r.Arrived ? $"arrived at frame {r.ArrivedFrame}" : "NOT arrived")}{(r.Ridden != null ? ", riding " + r.Ridden.Mount.FullId : "")}.";
                if (r.Cross)
                {
                    Plugin.Log.LogInfo(line);
                }
                else
                {
                    Mount.DiagLog(line);
                }
                Current = null;
            }
            else if (age > SafetySeconds)
            {
                Plugin.Log.LogWarning($"Door: {r.Describe()}: the door's control is still taken after {age:F0} s ({(r.Arrived ? "arrived" : "not arrived")}); its record is dropped.");
                Current = null;
            }
        }

        // Leaving the game, another save: nothing of the old teleport applies.
        internal static void Clear(string why)
        {
            Record r = Current;
            if (r == null)
            {
                return;
            }
            Current = null;
            Plugin.Log.LogInfo($"Door: {r.Describe()}: its record dropped ({why}), {(r.Arrived ? "after" : "before")} its arrival.");
        }

        // ------------------------------------------------------------------ the registry's frames without a scene

        internal enum NoScene
        {
            Nothing,     // no ride, nothing to do
            CleanupAll,  // the game is gone: every instance goes (MountRegistry.ForceCleanup)
            EndRide,     // out of the game (the menu, a teleport cancelled by it): the ride ends "left the game"
            Hold,        // a teleport under way: the ride stays, decided at the arrival
            EndRideOdd,  // none of these: the ride ends "left the game", with a warning (never seen in a normal run)
        }

        // The registry's decision for a frame with no current scene (docs/scene-doors.md §3 step 4), alone (self-tested).
        internal static NoScene DecideNoScene(bool gone, bool anyInstances, bool riding, bool inGame, bool inFlight)
        {
            if (gone)
            {
                return anyInstances ? NoScene.CleanupAll : NoScene.Nothing;
            }
            if (!riding)
            {
                return NoScene.Nothing;
            }
            if (!inGame)
            {
                return NoScene.EndRide;
            }
            return inFlight ? NoScene.Hold : NoScene.EndRideOdd;
        }
    }

    // Every teleport (docs/scene-doors.md §3 step 1): one prefix and postfix for the three things that must happen at its
    // call, in this order: the door record (SceneDoor.Begin), the morgue's note of the door while riding
    // (MorgueHandover.NoteTeleport), and a chest on the cart set down at the cart before a teleport to another scene
    // (docs/portable-chest.md §4b). It never refuses: the game's doors take control before calling this, and a refusal
    // would leave the keeper frozen. Same-scene teleports (the house) leave the chest aboard: it rides on.
    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.Teleport))]
    internal static class PlayerController_Teleport_Patch
    {
        private const string ChestFeature = "the chest on the cart"; // GameCode's name for it (game-code.txt)

        private static void Prefix(TeleportDataBase teleportData, out SceneDoor.Record __state)
        {
            __state = SceneDoor.Current;
            try
            {
                __state = SceneDoor.Begin(teleportData);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Door: noting the teleport failed: " + e);
            }
            try
            {
                if (Mount.IsMounted)
                {
                    Mount.MorgueHandover.NoteTeleport(teleportData);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Mount: noting the door failed: " + e.Message);
            }
            if (!GameCode.IsFrozen(ChestFeature)) // frozen, the chest's code stays out (it was a patch of its own before)
            {
                CartChest.SetDownAtDoor(teleportData); // the chest feature's own code (its game members freeze the chest alone)
            }
        }

        private static void Postfix(bool __result, SceneDoor.Record __state)
        {
            try
            {
                SceneDoor.End(__state, __result);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Door: closing a refused teleport's record failed: " + e.Message);
            }
        }

    }
}
