using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GK2DonkeyAPI.Api;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // Days passing with mounts in the world: the game's own rest (EnergySystem.StartResting(days), the campfire rest
    // and game 1.014's Skip Days: no bench needed, no window, no save; the game runs its update manager at its rest
    // speed until the morning of the last day, EnergySystem.IsRestFinished, then StopResting gives everything back).
    // docs/game-update-27480838.md "Skip Days".
    //
    // Set up: a donkey with a cart and four items (A), a free cart with two (B), a standing donkey with its baby, both
    // with the idle shuffle on (C), the keeper riding a donkey (R). Three days rested; then: the clock at the last day's
    // morning, the rest speed and the keeper's control back, the ride ended by the rest (the game takes control "ByRest"),
    // the carts where they stood with their items, the shufflers within their area, the baby with its parent, the views
    // there; the frame times before and during the rest. Put back: the rest stopped if it still runs, the speed and the
    // control, the test mounts removed, the slots setting. The days can't be put back: they passed in memory only, and
    // nothing is saved (a rest never saves; only sleeping does, EnergySystem.StopSleeping), which the test checks on the
    // save folder's files.
    internal static class DaySkipTests
    {
        internal const string Group = "Days passing";
        internal const int Days = 3;

        private sealed class Spot
        {
            internal MountHandle H;
            internal Vector3 At;
            internal List<string> Items = new List<string>();
        }

        private static List<string> Guids(MountHandle h)
        {
            var l = new List<string>();
            foreach (Item it in h.I.CargoRig.ItemsNow()) l.Add(it.UniqueId.ToString());
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        private static bool SameList(List<string> a, List<string> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // Frame times: count, mean, median, 95th percentile, longest, and frames over 100 ms.
        private static string Stats(List<float> dts)
        {
            if (dts.Count == 0) return "no frames";
            var s = new List<float>(dts);
            s.Sort();
            double sum = 0;
            int slow = 0;
            foreach (float d in s)
            {
                sum += d;
                if (d > 0.1f) slow++;
            }
            float p50 = s[s.Count / 2], p95 = s[Math.Min(s.Count - 1, (int)(s.Count * 0.95f))], max = s[s.Count - 1];
            return $"{s.Count} frames, mean {sum / s.Count * 1000.0:F1} ms, median {p50 * 1000f:F1}, 95% {p95 * 1000f:F1}, longest {max * 1000f:F1}, {slow} over 100 ms";
        }

        // Whether the loaded slot was saved since this was made: its files in the save folder (the game's save and our side
        // file are named by the slot) and its save time. The folder holds other files the game writes on its own (its
        // log, settings): those are said, not counted.
        internal sealed class SaveWatch
        {
            private readonly Dictionary<string, DateTime> files = SaveFiles();
            private readonly string slot = MainGame.Instance.SaveSlotData?.slotName, saved = MainGame.Instance.SaveSlotData?.saveDateTime;

            private bool OfSlot(string name) => !string.IsNullOrEmpty(slot)
                && (string.Equals(Path.GetFileNameWithoutExtension(name), slot, StringComparison.OrdinalIgnoreCase) || name.StartsWith(slot + ".", StringComparison.OrdinalIgnoreCase));

            internal void Check(string over)
            {
                var slotFiles = new List<string>();
                var others = new List<string>();
                foreach (var kv in SaveFiles())
                {
                    if (files.TryGetValue(kv.Key, out DateTime was) && was == kv.Value) continue;
                    string n = Path.GetFileName(kv.Key);
                    if (OfSlot(n)) slotFiles.Add(n); else others.Add(n);
                }
                string now = MainGame.Instance.SaveSlotData?.saveDateTime;
                SelfTest.Check(slotFiles.Count == 0 && now == saved,
                    $"nothing saved {over}: no file of the slot '{slot}' written ({(slotFiles.Count == 0 ? "none" : string.Join(", ", slotFiles))}), its save time unchanged ({now})");
                if (others.Count > 0) SelfTest.Info($"other files in the save folder written {over} (not the slot's): {string.Join(", ", others)}");
            }
        }

        // The save folder's files and when each was last written (the game's slots and our side files are there).
        private static Dictionary<string, DateTime> SaveFiles()
        {
            var d = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string f in Directory.GetFiles(SaveSystem.SaveFolder, "*", SearchOption.AllDirectories)) d[f] = File.GetLastWriteTimeUtc(f);
            }
            catch (Exception e)
            {
                SelfTest.Info("the save folder could not be read: " + e.Message);
            }
            return d;
        }

        // Every drop of the world: all, the game's resource drops (the rest gathers those to the keeper), tech points.
        private static string DropCounts()
        {
            int all = 0, res = 0, tech = 0;
            foreach (GameSceneData sd in MainGame.WorldData.gameSceneDataList)
            {
                if (sd == null) continue;
                foreach (List<DropData> l in new[] { sd.droppedItems, sd.queuedDrops })
                {
                    foreach (DropData d in l)
                    {
                        if (d == null || d.IsRemoving) continue;
                        all++;
                        if (d.IsResDrop) res++;
                    }
                }
                tech += sd.techPointDrops.Count;
            }
            return $"{all} drops ({res} resource drops), {tech} tech point drops";
        }

        internal static IEnumerator ThreeDays()
        {
            string why = SelfTest.WhyNotFromHere();
            if (why != null)
            {
                SelfTest.Skip(why);
                yield break;
            }
            PlayerData pd = MainGame.PlayerData;
            EnergySystem es = pd.energySystem;
            EnvironmentEngine env = EnvironmentEngine.Instance;
            UpdateManager um = MainGame.UpdateManager;
            if (es.IsResting || es.IsSleeping || es.IsInTransitionBetweenSleep)
            {
                SelfTest.Skip("the keeper rests or sleeps already");
                yield break;
            }
            if (env == null || env.IsPaused || um == null || !um.IsActive || !Mathf.Approximately(um.TimeMultiplier, 1f))
            {
                SelfTest.Skip($"the game's clock isn't running at its own speed (environment {(env == null ? "missing" : env.IsPaused ? "paused" : "running")}, updates {(um != null && um.IsActive ? "on" : "paused")}, speed x{(um != null ? um.TimeMultiplier : 0f):F1})");
                yield break;
            }
            string slotsOwner = Mounts.Behaviour.OverriddenBy("CartSlots");
            object slotsWas = slotsOwner == null ? null : Mounts.Behaviour.Get<object>("CartSlots");
            var reasons = new List<string>();
            Action<string> onDismount = r => reasons.Add(r);
            Spot a = new Spot(), b = new Spot(), c = new Spot(), f = new Spot();
            MountHandle rider = null;
            bool started = false;
            try
            {
                Mounts.Behaviour.ClearAny("CartSlots"); // four items on A whatever the player's setting (SelfTest.Cargo.cs does the same)
                Mounts.Behaviour.Set(SelfTest.Owner, "CartSlots", 4);
                a.H = SelfTest.Spawn(SelfTest.Spot(SelfTest.home, 4f) ?? SelfTest.home, true, withCart: true);
                b.H = SelfTest.Spawn(SelfTest.Spot(SelfTest.home, 8f) ?? SelfTest.home, true, donkey: false);
                c.H = SelfTest.Spawn(SelfTest.Spot(SelfTest.home, 12f) ?? SelfTest.home, true);
                rider = SelfTest.Spawn(SelfTest.Spot(SelfTest.home, 2f) ?? SelfTest.home, true);
                if (a.H == null || b.H == null || c.H == null || rider == null)
                {
                    SelfTest.Fail("the test mounts could not be spawned");
                    yield break;
                }
                c.H.Tuning.Set(SelfTest.Owner, "IdleShuffle", true);
                Vector3 cHome = c.H.Position; // its shuffle area is around where it was spawned (IdleShuffle: its home)
                yield return SelfTest.Until(() => a.H.IsReady && b.H.IsReady && c.H.IsReady && rider.IsReady && a.H.I.CargoRig.Inv != null && b.H.I.CargoRig.Inv != null, 8f);
                f.H = Mounts.SpawnFoal(SelfTest.Owner, c.H, 0.6f, persist: false);
                if (f.H == null)
                {
                    SelfTest.Fail("the baby could not be spawned");
                    yield break;
                }
                f.H.Tuning.Set(SelfTest.Owner, "IdleShuffle", true);
                int onA = 0, onB = 0;
                foreach (string id in new[] { "wood", "wood", "wood", "wood" }) if (a.H.I.CargoRig.Inv.AddItemToInventory(new Item(id))) onA++;
                foreach (string id in new[] { "wood", "wood" }) if (b.H.I.CargoRig.Inv.AddItemToInventory(new Item(id))) onB++;
                rider.ComeToKeeper(true, showMessage: false);
                yield return SelfTest.Until(() => rider.IsReady && f.H.IsReady, 6f);
                MountResult ride = rider.Ride(showMessage: false);
                yield return SelfTest.Until(() => Mounts.IsMounted, 3f);
                if (onA != 4 || onB != 2 || !ride.Ok || !f.H.IsReady)
                {
                    SelfTest.Fail($"the set-up: {onA} of 4 items on A, {onB} of 2 on B, the ride {(ride.Ok ? "on" : ride.Reason)}, the baby {(f.H.IsReady ? "ready" : "not ready")}");
                    yield break;
                }
                yield return SelfTest.Seconds(1f);
                foreach (Spot s in new[] { a, b, c, f })
                {
                    s.At = s.H.Position;
                    if (s.H.I.HasCart) s.Items = Guids(s.H);
                }
                c.At = cHome;
                Mounts.Dismounted += onDismount;

                EnvironmentData ed = env.Data;
                int day0 = ed.Day;
                float time0 = ed.TimeOfDay;
                float energy0 = pd.GetRes("energy");
                string preset0 = env.TimesOfDay != null ? env.TimesOfDay.name : null;
                var saves = new SaveWatch();
                string drops0 = DropCounts();

                // the baseline: 3 s of frames as they are
                var baseFrames = new List<float>();
                Perf.PhaseStart();
                float end = Time.unscaledTime + 3f;
                while (Time.unscaledTime < end && !SelfTest.abort)
                {
                    yield return null;
                    baseFrames.Add(Time.unscaledDeltaTime);
                }
                string baseMod = Perf.PhaseEnd("days passing, before the rest");

                SelfTest.Info($"=== DAYS PASS IN MEMORY ONLY: the game rests {Days} day(s) now (day {day0} at {time0:F3} of the day, energy {energy0:F0}). The days are NOT put back; nothing is saved by a rest (the test checks the save folder). Load the save to have those days back. ===");
                Plugin.Log.LogInfo($"[test] ===== {Days} game day(s) pass now by the game's rest, in memory only: nothing is saved, the days are not put back (load the save to have them back) =====");
                es.StartResting(Days);
                started = true;
                float speed = um.TimeMultiplier;
                double daySeconds = env.gameplayDayInMinutes * 60.0;
                double gameDays = day0 + Days + 0.25 - (day0 + time0);
                double predicted = gameDays * daySeconds / Math.Max(1f, speed);
                double timeout = predicted * 2.0 + 30.0;
                var restFrames = new List<float>();
                float t0 = Time.unscaledTime;
                Perf.PhaseStart();
                while (es.IsResting && Time.unscaledTime - t0 < timeout && !SelfTest.abort)
                {
                    yield return null;
                    restFrames.Add(Time.unscaledDeltaTime);
                }
                float took = Time.unscaledTime - t0;
                string restMod = Perf.PhaseEnd("days passing, during the rest");
                bool finished = !es.IsResting;
                if (!finished)
                {
                    if (SelfTest.abort) SelfTest.Info($"the run was stopped during the rest (after {took:F0} s of {predicted:F0} s predicted): the rest is stopped here, day {ed.Day} at {ed.TimeOfDay:F3}");
                    else SelfTest.Fail($"the rest ended by itself within {timeout:F0} s (twice the {predicted:F0} s predicted, and 30): it still runs after {took:F0} s, day {ed.Day} at {ed.TimeOfDay:F3}; stopped here");
                    yield break;
                }
                Mounts.Dismounted -= onDismount;
                yield return SelfTest.Frames(5);

                int day1 = ed.Day;
                float time1 = ed.TimeOfDay;
                SelfTest.Check(day1 == day0 + Days && time1 >= 0.25f && time1 < 0.30f,
                    $"the rest of {Days} days ended by itself on day {day1} at {time1:F3} of the day (the game's own end: day {day0 + Days}, from 0.25 on; it started on day {day0} at {time0:F3})");
                bool restControl = SelfTest.PC.IsControlEnabledByType(TakenControlType.ByRest);
                SelfTest.Check(Mathf.Approximately(um.TimeMultiplier, 1f) && restControl,
                    $"the game's speed back to x{um.TimeMultiplier:F1} (x{speed:F0} while resting), the control the rest took back ({restControl}); all of the keeper's controls {(SelfTest.PC.IsControlsEnabled ? "free" : "STILL TAKEN by something else")}");
                bool endedByRest = reasons.Contains("control taken " + TakenControlType.ByRest);
                SelfTest.Check(!Mounts.IsMounted && endedByRest && rider.Exists && !rider.IsRidden,
                    $"the ride ended by the rest (reasons heard: {(reasons.Count == 0 ? "none" : string.Join(", ", reasons))}); the donkey ridden stands in the world ({rider.Exists && !rider.IsRidden})");

                yield return SelfTest.Until(() => a.H.IsReady && b.H.IsReady && c.H.IsReady && f.H.IsReady && rider.IsReady, 5f);
                SelfTest.Check(SelfTest.waited, $"every test mount has its view after the rest (A {a.H.IsReady}, B {b.H.IsReady}, C {c.H.IsReady}, the baby {f.H.IsReady}, the ridden one {rider.IsReady})");
                foreach (Spot s in new[] { a, b })
                {
                    float moved = SelfTest.Flat(s.H.Position, s.At);
                    bool items = SameList(Guids(s.H), s.Items);
                    SelfTest.Check(moved < 0.05f && items, $"{(s == a ? "A, a donkey with its cart and four items" : "B, a free cart with two items")}: moved {moved:F3} (a cart never shuffles), the same items ({items}: {Guids(s.H).Count} of {s.Items.Count})");
                }
                Vector3 cd = c.H.Position - c.At;
                float w = IdleShuffle.AreaWidth.Value, dep = IdleShuffle.AreaDepth.Value;
                SelfTest.Check(Mathf.Abs(cd.x) <= w + 0.15f && Mathf.Abs(cd.z) <= dep + 0.15f,
                    $"C, a standing donkey with the idle shuffle on: {SelfTest.Flat(c.H.Position, c.At):F2} from where it stood ({cd.x:F2} across, {cd.z:F2} in depth; its area is {w:F1} by {dep:F1} either way)");
                float reach = IdleShuffle.FollowMaxDistance.Value;
                float fromParent = SelfTest.Flat(f.H.Position, c.H.Position);
                SelfTest.Check(fromParent <= reach, $"its baby {fromParent:F2} from it (it keeps within {reach:F1}), {SelfTest.Flat(f.H.Position, f.At):F2} from where it stood");

                // the frames and the time
                string verdict = took > predicted * 1.5 + 5.0 ? "LONGER" : "as predicted";
                SelfTest.Info($"days passing, frames before the rest: {Stats(baseFrames)}; {baseMod}");
                SelfTest.Info($"days passing, frames during the rest (x{speed:F0}): {Stats(restFrames)}; {restMod}");
                string timing = $"{gameDays:F2} game days of {daySeconds:F0} s at x{speed:F0} took {took:F1} s, {predicted:F1} s predicted ({verdict})";
                if (verdict == "LONGER") SelfTest.Warn("the rest ran slower than the game's clock: " + timing + " (the frames above: the game's own updates at the rest speed and ours)");
                else SelfTest.Info(timing);

                saves.Check($"over the {Days} days' rest");
                string preset1 = env.TimesOfDay != null ? env.TimesOfDay.name : null;
                SelfTest.Info($"=== {Days} DAY(S) PASSED IN MEMORY ONLY (day {day0} -> {day1}), NOTHING SAVED; they are not put back. Energy {energy0:F0} -> {pd.GetRes("energy"):F0} (the rest's own, kept), the light {preset0} -> {preset1}; the world's drops before: {drops0}, after: {DropCounts()} (the rest gathers resource drops and tech points to the keeper; corpses' and the crows' timers ran at the rest speed) ===");
            }
            finally
            {
                Mounts.Dismounted -= onDismount;
                if (es.IsResting)
                {
                    es.StopResting(); // gives back the speed, the pose and the control
                    SelfTest.Info("the rest still ran at the end of the scenario: stopped (StopResting)");
                }
                if (um != null && !Mathf.Approximately(um.TimeMultiplier, 1f) && started) um.SetTimeSpeedMultiplier(1f);
                if (!SelfTest.PC.IsControlEnabledByType(TakenControlType.ByRest)) SelfTest.PC.SetControlTakenType(TakenControlType.ByRest, true);
                if (Mounts.IsMounted) Mounts.Dismount("self-test");
                foreach (MountHandle h in new[] { f.H, c.H, b.H, a.H, rider })
                {
                    if (h != null && h.Exists) h.Remove();
                }
                Mounts.Behaviour.ClearAny("CartSlots");
                if (slotsOwner != null && slotsWas != null) Mounts.Behaviour.Set(slotsOwner, "CartSlots", slotsWas);
                if (started) Plugin.Log.LogInfo($"[test] ===== the game's clock stays where the rest left it (day {MainGame.Instance?.GameSave?.environmentData?.Day}): days can't be put back; nothing was saved =====");
            }
        }
    }
}
