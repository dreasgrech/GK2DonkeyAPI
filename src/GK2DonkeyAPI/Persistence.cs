using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx.Configuration;
using GK2DonkeyAPI.Api;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // Donkeys and carts kept with a save (docs/persistence.md). The game's save is never touched: right after a
    // save is written (the game's own success callback, SaveSystem_Save_Patch) every instance marked Persist is written
    // to a side file of that slot, <slot>.gk2donkeyapi.dat next to the game's saves. The cargo is in the save already as
    // ground drops at each cart (LendCargoToSave); the side file keeps those items' GUIDs. When that save is loaded
    // again the instances are spawned again (BecomeReady, before Mounts.GameReady), in their own scenes, under their
    // own owner and number, and their items are taken off the ground back onto their carts by GUID.
    //
    // The side file records the slot's save time and day (GameSave.PrepareToSave sets both on every save). A loaded slot
    // whose values differ (saved again without the mod, a backup, a cloud copy) ignores the file: nothing comes back and
    // the cargo stays on the ground, which is what the save itself says.
    //
    // Several mods: one file for all, every record carrying its owner and its number within that owner, links by
    // (owner, id). An owner that isn't installed: its records are dormant, not spawned but written back unchanged, so
    // its donkeys come back with the mod (their numbers stay reserved meanwhile).
    //
    // Why that name and place: Steam Auto-Cloud syncs *.dat and *.info at the top of the save folder only (the game's
    // ufs rule, read from Steam's appinfo.vdf 2026-10-01). The game itself never lists or opens it: its save list reads
    // *.info only, a .dat is opened by its exact slot name, and backups are <slot>_backup_N.dat. Text inside.
    internal static partial class Mount
    {
        internal sealed partial class Instance
        {
            // Kept with the save (MountSpawn.Persist, MountHandle.SetPersist); never the summon.
            internal bool Persist;

            // The owner's own name for it (MountSpawn.Key), unique within the owner, kept with the save.
            internal string Key;

            // The name players see in its prompt ("Ride Bella"; MountHandle.SetDisplayName), kept with the save.
            internal string DisplayName;

            // Its colours are its own (MountCompanion sets this): only its own overrides and the mod defaults (the
            // game's art), never the player's cfg colours or another mod's session colours (Tuned.IsLook). Set
            // again by the companion after every load, so it isn't saved.
            internal bool OwnLook;

            // Any mod's own values on it, by that mod's id, then key (MountHandle.SetData); kept with the save.
            internal readonly Dictionary<string, Dictionary<string, string>> Data = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        }

        // Hitching: the free cart's data goes onto the donkey, without replacing the donkey's own values.
        internal static void MergeData(Instance from, Instance to)
        {
            foreach (var mod in from.Data)
            {
                if (!to.Data.TryGetValue(mod.Key, out Dictionary<string, string> d))
                {
                    to.Data[mod.Key] = d = new Dictionary<string, string>(StringComparer.Ordinal);
                }
                foreach (var kv in mod.Value)
                {
                    if (!d.ContainsKey(kv.Key))
                    {
                        d[kv.Key] = kv.Value;
                    }
                }
            }
        }

        // The side file's format. Every format a public release wrote must stay readable (docs/compatibility.md): a
        // bump comes with a reader for the old one, never with "nothing restored". A file of a format this version
        // doesn't read is set aside (SetAside), never overwritten or deleted by the next save.
        internal const int SideFileFormat = 2;

        // How far from where its cart stood an item may lie to be taken back onto it (the lend drops at the cart).
        private const float ReclaimRadius = 3f;

        // For the panel: what the last write or restore did.
        internal static string PersistenceNote { get; private set; } = "Nothing saved or restored yet this game.";

        internal static string SideFile(string slotName) => Path.Combine(SaveSystem.SaveFolder, slotName + ".gk2donkeyapi.dat");

        // The side file is held: left on disk as it is, neither rewritten nor deleted by a save, after the kept instances
        // were taken away by something other than the player (an error in the update, ForceCleanup "error"; the API
        // switched off mid-game; a restore that failed). A save then would have written the file without them, or deleted
        // it (docs/multi-mod-loading.md 1.1). Released when the next game is loaded; that load finds the file older than
        // its save and sets it aside (".stale-day<N>.dat"), so nothing in it is lost.
        private static string sideFileHeld;
        internal static string SideFileHeld => sideFileHeld;

        internal static void HoldSideFile(string why)
        {
            if (sideFileHeld != null) return;
            sideFileHeld = why;
            Plugin.Log.LogWarning($"Persistence: the side file is left as it is until another game is loaded ({why}): a save now would write it without the donkeys and carts that were taken away.");
        }

        internal static void ReleaseSideFile() => sideFileHeld = null;

        // A failed restore of one record (the self-tests' hook): its full id, or null.
        internal static string TestFailRestore;

        // ------------------------------------------------------------------ owners

        // The core and its panel: always there, and allowed to change any instance (the panel is the player's tool).
        // Exactly these two: the example mods' GUIDs also start with dreas.gk2.donkeyapi.
        internal static bool IsCoreOwner(string owner) => owner == Plugin.Guid || owner == TuningWindow.PanelOwner || owner == SelfTest.Owner;

        // Any owner but the core's is a BepInEx plugin GUID.
        internal static bool OwnerPresent(string owner)
        {
            if (string.IsNullOrEmpty(owner))
            {
                return false;
            }
            if (IsCoreOwner(owner))
            {
                return true;
            }
            try
            {
                return BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(owner);
            }
            catch
            {
                return true; // can't tell: treat as there rather than hide its donkeys
            }
        }

        // The owner's name for the panel: the plugin's own name, else its id.
        internal static string OwnerName(string owner)
        {
            if (owner == Plugin.Guid)
            {
                return "GK2 Donkey API";
            }
            if (owner == TuningWindow.PanelOwner)
            {
                return "GK2 Donkey API panel";
            }
            try
            {
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(owner, out BepInEx.PluginInfo p) && p?.Metadata != null)
                {
                    return p.Metadata.Name;
                }
            }
            catch
            {
            }
            return owner;
        }

        // ------------------------------------------------------------------ dormant records (owner not installed)

        internal sealed class DormantRecord
        {
            internal string Owner, Key, Scene, Label, Parent;
            internal int Id, Cargo;
            internal Vector3 Position;
            internal string Why;
            internal List<string> Lines; // the record as read, written back unchanged
            internal string FullId => FullIdOf(Owner, Id);
        }

        private static readonly List<DormantRecord> dormant = new List<DormantRecord>();

        internal static IReadOnlyList<DormantRecord> Dormant => dormant;

        internal static bool IsDormant(string owner, int id)
        {
            foreach (DormantRecord d in dormant)
            {
                if (d.Id == id && d.Owner == owner)
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool DormantKeyTaken(string owner, string key)
        {
            foreach (DormantRecord d in dormant)
            {
                if (d.Owner == owner && d.Key == key)
                {
                    return true;
                }
            }
            return false;
        }

        // The panel's "Forget": not written into the next side file, so it is gone with the next save (its cargo, if
        // any, stays where it lies). Its children's records follow it.
        internal static void ForgetDormant(DormantRecord d)
        {
            if (!dormant.Remove(d))
            {
                return;
            }
            Plugin.Log.LogInfo($"Persistence: forgot the dormant {d.FullId} {d.Label}; it is gone with the next save.");
            foreach (DormantRecord c in dormant.ToArray())
            {
                if (c.Parent == d.FullId)
                {
                    ForgetDormant(c);
                }
            }
        }

        // ------------------------------------------------------------------ writing (after a successful save)

        // The instances kept with a save (or those 'include' picks, for the self-tests), parents first (only for reading
        // the file by eye: links are by identity). A child whose parent isn't kept goes only when it would outlive the
        // parent anyway (RemoveWithParent false), as an orphan.
        internal static List<Instance> KeptInstances(Func<Instance, bool> include, bool log)
        {
            var kept = new List<Instance>();
            foreach (Instance i in instances)
            {
                if (i.Persist && !i.Ephemeral && i.Parent == null && include(i))
                {
                    kept.Add(i);
                }
            }
            foreach (Instance i in instances)
            {
                if (!i.Persist || i.Ephemeral || i.Parent == null || !include(i))
                {
                    continue;
                }
                if (kept.Contains(i.Parent) || !i.RemoveWithParent)
                {
                    kept.Add(i);
                }
                else if (log)
                {
                    Plugin.Log.LogInfo($"Persistence: {i.Describe()} is kept, but its parent {i.Parent.FullId} isn't; it goes with its parent at a reload.");
                }
            }

            return kept;
        }

        // The side file's text: the header, every kept instance's record, and (withDormant) the dormant records as read.
        internal static string BuildSideText(string slotName, string saved, int day, List<Instance> kept, bool withDormant, out int items)
        {
            var sb = new StringBuilder();
            sb.Append("# GK2 Donkey API: the donkeys and carts kept with this save, written after each save (docs/persistence.md).\n");
            sb.Append("# The game's own save does not need this file; without it the donkeys simply don't come back.\n");
            Line(sb, "format", SideFileFormat.ToString(CultureInfo.InvariantCulture));
            Line(sb, "slot", slotName);
            Line(sb, "saved", saved ?? "");
            Line(sb, "day", day.ToString(CultureInfo.InvariantCulture));
            foreach (var kv in nextIds)
            {
                Line(sb, "next", kv.Key, kv.Value.ToString(CultureInfo.InvariantCulture));
            }
            items = 0;
            foreach (Instance i in kept)
            {
                sb.Append("instance\n");
                Line(sb, "owner", i.OwnerId);
                Line(sb, "id", i.Id.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(i.Key))
                {
                    Line(sb, "key", i.Key);
                }
                if (!string.IsNullOrEmpty(i.DisplayName))
                {
                    Line(sb, "name", i.DisplayName);
                }
                Line(sb, "donkey", Bool(i.HasDonkey));
                Line(sb, "cart", Bool(i.HasCart));
                Line(sb, "scene", i.SceneId ?? "");
                Line(sb, "position", F(i.Position.x), F(i.Position.y), F(i.Position.z));
                Line(sb, "facing", i.FacingRight ? "right" : "left");
                Line(sb, "scale", F(i.ViewScale));
                Line(sb, "rideable", Bool(i.Rideable));
                if (i.Parent != null && kept.Contains(i.Parent))
                {
                    Line(sb, "parent", i.Parent.OwnerId, i.Parent.Id.ToString(CultureInfo.InvariantCulture));
                }
                Line(sb, "removeWithParent", Bool(i.RemoveWithParent));
                foreach (string guid in LentGuidsOf(i))
                {
                    Line(sb, "cargo", guid);
                    items++;
                }
                if (!string.IsNullOrEmpty(i.ChestRig.LentChestGuid))
                {
                    Line(sb, "chest", i.ChestRig.LentChestGuid); // the chest standing at the cart for this save (CartChest)
                }
                foreach (var kv in i.Overrides)
                {
                    i.OverrideOwners.TryGetValue(kv.Key, out string by);
                    if (by == Looks.TuningOwner || IsAbilityOwner(by)) continue; // a skin's own tuning, and an ability's values: set again in play (Mounted), never saved (docs/mounts-foundation-2.md 2.1)
                    string value;
                    try
                    {
                        value = TomlTypeConverter.ConvertToString(kv.Value, kv.Value.GetType());
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning($"Persistence: {i.Describe()}'s setting {kv.Key} can't be written ({e.Message}); it isn't kept.");
                        continue;
                    }
                    Line(sb, "set", kv.Key, by ?? "", value);
                }
                foreach (string[] aside in i.AsideSets)
                {
                    if (i.OverrideOwners.TryGetValue(aside[0], out string live) && live != Looks.TuningOwner && !IsAbilityOwner(live)) continue; // another mod holds the key now (and is written above): the aside line would overwrite it on the next load; the mount's merge and an ability's value are never written, so the line stays
                    Line(sb, "set", aside[0], aside[1], aside[2]); // an unloaded owner's, kept as read
                }
                foreach (var mod in i.Data)
                {
                    foreach (var kv in mod.Value)
                    {
                        Line(sb, "data", mod.Key, kv.Key, kv.Value);
                    }
                }
                foreach (string l in i.ExtraLines)
                {
                    sb.Append(l).Append('\n'); // a newer version's, as read
                }
                sb.Append("end\n");
            }
            foreach (DormantRecord d in withDormant ? dormant : new List<DormantRecord>())
            {
                foreach (string l in d.Lines)
                {
                    sb.Append(l).Append('\n');
                }
            }

            return sb.ToString();
        }

        internal static void WriteSideFile(SaveSlotData slot)
        {
            if (slot == null || string.IsNullOrEmpty(slot.slotName))
            {
                return;
            }
            WriteSideFileAt(SideFile(slot.slotName), slot.slotName, slot.saveDateTime, slot.day);
        }

        // The write itself, at a path (the self-tests write into a temp folder). The file before is kept as
        // "<file>.bak" (not synced: Steam takes *.dat only); a locked file is tried again three times.
        internal static void WriteSideFileAt(string path, string slotName, string saved, int day)
        {
            if (sideFileHeld != null)
            {
                PersistenceNote = $"Last save ({slotName}): the side file was left as it was ({sideFileHeld}).";
                Plugin.Log.LogInfo($"Persistence: {slotName} saved; its side file is left as it was ({sideFileHeld}).");
                return;
            }

            List<Instance> kept = KeptInstances(i => true, log: true);
            string bak = path + ".bak";

            if (kept.Count == 0 && dormant.Count == 0)
            {
                if (File.Exists(path))
                {
                    Retry(() =>
                    {
                        if (File.Exists(bak)) File.Delete(bak);
                        File.Move(path, bak);
                    }, path);
                    Plugin.Log.LogInfo($"Persistence: nothing to keep with {slotName}; its side file was removed (the last one is {Path.GetFileName(bak)}).");
                }
                PersistenceNote = $"Last save ({slotName}): nothing kept.";
                return;
            }

            string text = BuildSideText(slotName, saved, day, kept, withDormant: true, out int items);

            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            Retry(() =>
            {
                if (File.Exists(path))
                {
                    File.Replace(tmp, path, bak, true);
                }
                else
                {
                    File.Move(tmp, path);
                }
            }, path);
            string dormantNote = dormant.Count > 0 ? $", {dormant.Count} dormant carried over" : "";
            PersistenceNote = $"Last save ({slotName}): {kept.Count} kept, {items} cargo item(s){dormantNote}.";
            Plugin.Log.LogInfo($"Persistence: {kept.Count} donkey(s)/cart(s) with {items} cargo item(s) kept with {slotName}{dormantNote} ({path}).");
        }

        // A file another program holds for a moment (Steam Cloud, an antivirus): tried again, three times in all.
        private static void Retry(Action act, string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    act();
                    return;
                }
                catch (Exception e) when (attempt < 3 && (e is IOException || e is UnauthorizedAccessException))
                {
                    Plugin.Log.LogInfo($"Persistence: {Path.GetFileName(path)} is busy ({e.Message}); trying again.");
                    System.Threading.Thread.Sleep(100 * attempt);
                }
            }
        }

        // A side file of a format this version can't read, moved to "<slot>.gk2donkeyapi.format<N>.dat" next to it, so
        // the next save (which deletes or replaces the side file) never touches it. A file already there under that
        // name is replaced: the one set aside now is the newer. The new path, or null when the move failed.
        internal static string SetAside(string path, string format)
        {
            var tag = new StringBuilder();
            foreach (char c in format ?? "") if (char.IsLetterOrDigit(c)) tag.Append(c);
            return SetAsideAs(path, "format" + (tag.Length > 0 ? tag.ToString() : "unknown"));
        }

        // The side file moved to "<slot>.gk2donkeyapi.<what>.dat" (a format's, a stale one's: "stale-day<N>").
        internal static string SetAsideAs(string path, string what)
        {
            try
            {
                string aside = Path.ChangeExtension(path, null) + "." + what + ".dat";
                if (File.Exists(aside)) File.Delete(aside);
                File.Move(path, aside);
                return aside;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Persistence: {path} could not be set aside: {e.Message}");
                return null;
            }
        }

        internal static void DeleteSideFile(SaveSlotData slot)
        {
            if (slot == null || string.IsNullOrEmpty(slot.slotName))
            {
                return;
            }
            string path = SideFile(slot.slotName);
            if (File.Exists(path))
            {
                File.Delete(path);
                Plugin.Log.LogInfo($"Persistence: save {slot.slotName} was deleted; so was its side file ({Path.GetFileName(path)}).");
            }
            // its last one and the ones set aside go with it
            try
            {
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                foreach (string f in Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + ".*.dat"))
                {
                    File.Delete(f);
                    Plugin.Log.LogInfo($"Persistence: ... and {Path.GetFileName(f)}, set aside for it.");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Persistence: the files set aside for {slot.slotName} could not be removed: {e.Message}");
            }
        }

        // ------------------------------------------------------------------ restoring (a save was loaded)

        internal sealed class Record
        {
            internal string Owner, Key, Scene, ParentOwner, Name;
            internal int Id, ParentId;
            internal bool Complete; // its "end" line was read: a file cut off mid-record leaves the last one without
            internal bool Donkey = true, Cart, FacingRight = true, Rideable = true, RemoveWithParent = true;
            internal Vector3 Position;
            internal float Scale = 1f;
            internal readonly List<string> Cargo = new List<string>();
            internal string Chest; // the GUID of the chest that rode on this cart (standing at the cart in the save)
            internal readonly List<string[]> Sets = new List<string[]>();
            internal readonly List<string[]> DataLines = new List<string[]>();
            internal readonly List<string> Extra = new List<string>(); // lines of a kind this version doesn't read (a newer version's): written back as they are
            internal readonly List<string> Lines = new List<string>();
            internal string FullId => FullIdOf(Owner, Id);
            internal string ParentFull => ParentOwner != null ? FullIdOf(ParentOwner, ParentId) : null;
            // The record's mount, from its saved Skin key: "crab with cart", "giant crab", "foal"; a plain one is a donkey.
            internal string Label
            {
                get
                {
                    if (!Donkey) return "free cart";
                    string noun = "donkey";
                    foreach (string[] s in Sets)
                    {
                        if (s.Length >= 3 && s[0] == "Skin" && !string.IsNullOrEmpty(s[2]))   // a set is [key, owner, value]
                        {
                            Looks.SkinDef sd = Looks.Find(Looks.StandIn(s[2])); // the look worn for it (docs/missing-skin.md)
                            Catalog.Entry k = sd != null && sd.Unavailable == null ? sd.Mount : null; // set aside: it is a donkey in play
                            if (k != null && k != Catalog.Donkey) noun = k.NounText;
                            break;
                        }
                    }
                    return Cart ? noun + " with cart" : !Rideable && Scale < 1f ? "foal" : noun;
                }
            }
        }

        // The side file's text read back: the header's fields, the owners' counters ('next'), and every record.
        internal static void ParseSideText(IEnumerable<string> lines, Dictionary<string, string> header, List<string[]> nexts, List<Record> records)
        {
            Record cur = null;
            foreach (string raw in lines)
            {
                if (raw.Length == 0 || raw[0] == '#')
                {
                    continue;
                }
                string[] f = raw.Split('\t');
                for (int k = 0; k < f.Length; k++)
                {
                    f[k] = Unesc(f[k]);
                }
                if (f[0] == "instance")
                {
                    cur = new Record();
                    records.Add(cur);
                    cur.Lines.Add(raw);
                    continue;
                }
                if (cur == null)
                {
                    if (f[0] == "next" && f.Length >= 3)
                    {
                        nexts.Add(f);
                    }
                    else
                    {
                        header[f[0]] = f.Length > 1 ? f[1] : "";
                    }
                    continue;
                }
                cur.Lines.Add(raw);
                if (f[0] == "end")
                {
                    cur.Complete = true;
                    cur = null;
                    continue;
                }
                string a = f.Length > 1 ? f[1] : "";
                switch (f[0])
                {
                    case "owner": cur.Owner = a; break;
                    case "id": int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out cur.Id); break;
                    case "key": cur.Key = a; break;
                    case "name": cur.Name = a; break; // 0.14.0; older versions skip the line
                    case "donkey": cur.Donkey = a == "true"; break;
                    case "cart": cur.Cart = a == "true"; break;
                    case "scene": cur.Scene = a; break;
                    case "position":
                        if (f.Length >= 4)
                        {
                            cur.Position = new Vector3(P(f[1]), P(f[2]), P(f[3]));
                        }
                        break;
                    case "facing": cur.FacingRight = a != "left"; break;
                    case "scale": cur.Scale = P(a); break;
                    case "rideable": cur.Rideable = a == "true"; break;
                    case "parent":
                        if (f.Length >= 3)
                        {
                            cur.ParentOwner = a;
                            int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out cur.ParentId);
                        }
                        break;
                    case "removeWithParent": cur.RemoveWithParent = a == "true"; break;
                    case "cargo": cur.Cargo.Add(a); break;
                    case "chest": cur.Chest = a; break;
                    case "set":
                        if (f.Length >= 4)
                        {
                            cur.Sets.Add(new[] { f[1], f[2], f[3] });
                        }
                        break;
                    case "data":
                        if (f.Length >= 4)
                        {
                            cur.DataLines.Add(new[] { f[1], f[2], f[3] });
                        }
                        break;
                    default:
                        cur.Extra.Add(raw);
                        break;
                }
            }

        }

        // Called once per loaded game (BecomeReady), before Mounts.GameReady: the kept ones back, the dormant ones held.
        // Returns the handles that came back.
        internal static List<MountHandle> RestoreFromSideFile()
        {
            var restored = new List<MountHandle>();
            SaveSlotData slot = MainGame.Instance != null ? MainGame.Instance.SaveSlotData : null;
            if (slot == null || string.IsNullOrEmpty(slot.slotName))
            {
                PersistenceNote = "A new game: nothing to restore.";
                return restored;
            }
            return RestoreFromFile(SideFile(slot.slotName), slot.slotName, slot.saveDateTime, slot.day);
        }

        internal static List<MountHandle> RestoreFromFile(string path, string slotName, string saveTime, int saveDay)
        {
            var restored = new List<MountHandle>();
            if (!File.Exists(path))
            {
                PersistenceNote = $"Loaded {slotName}: no side file, nothing to restore.";
                return restored;
            }

            var header = new Dictionary<string, string>();
            var nexts = new List<string[]>();
            var records = new List<Record>();
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            ParseSideText(lines, header, nexts, records);

            header.TryGetValue("format", out string format);
            header.TryGetValue("saved", out string saved);
            header.TryGetValue("day", out string day);
            if (format != SideFileFormat.ToString(CultureInfo.InvariantCulture))
            {
                // Not ours to read, and not ours to lose: the next save would delete or overwrite it (WriteSideFile),
                // and with it every parked cart's load. Set aside under its format's name instead.
                string aside = SetAside(path, format);
                Plugin.Log.LogWarning($"Persistence: {path} has format {format ?? "(none)"}, this version reads {SideFileFormat}; nothing restored. " +
                    (aside != null ? $"The file is kept as {Path.GetFileName(aside)}: a version that reads that format brings the donkeys and their load back." : "The file could not be set aside; the next save overwrites it."));
                PersistenceNote = $"Loaded {slotName}: side file of another format, ignored" + (aside != null ? " and kept aside." : ".");
                return restored;
            }
            if (saved != (saveTime ?? "") || day != saveDay.ToString(CultureInfo.InvariantCulture))
            {
                // The slot was saved again without the side file being written (the mod was off, the write failed, the
                // file was held), or the save came back from a backup or the cloud: what the file holds is from another
                // point in time. Not restored, and not left for the next save to replace: set aside (docs/multi-mod-loading.md 1.2).
                var tag = new StringBuilder();
                foreach (char c in day ?? "") if (char.IsDigit(c)) tag.Append(c);
                string aside = SetAsideAs(path, "stale-day" + (tag.Length > 0 ? tag.ToString() : "unknown"));
                Plugin.Log.LogWarning($"Persistence: {path} belongs to the save of {saved} (day {day}), but {slotName} was saved {saveTime} (day {saveDay}); nothing restored. Any cargo lies on the ground where the carts stood. " +
                    (aside != null ? $"The file is kept as {Path.GetFileName(aside)}." : "The file could not be set aside; the next save overwrites it."));
                PersistenceNote = $"Loaded {slotName}: the side file is from another save time, ignored" + (aside != null ? " and kept aside." : ".");
                return restored;
            }

            // The owners' counters, then every number in the file (a counter can never fall behind a number in use).
            foreach (string[] n in nexts)
            {
                if (int.TryParse(n[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > 0)
                {
                    nextIds[n[1]] = v;
                }
            }

            // Sort the records out: bad ones dropped, owners not installed (and their foals' foals) dormant, children
            // whose parent is missing orphaned or dropped.
            var byFull = new Dictionary<string, Record>(StringComparer.Ordinal);
            var valid = new List<Record>();
            foreach (Record r in records)
            {
                if (string.IsNullOrEmpty(r.Owner) || r.Id <= 0)
                {
                    Plugin.Log.LogWarning($"Persistence: a record without an owner or number ({r.Owner}#{r.Id}) was skipped.");
                    continue;
                }
                if (!r.Complete || string.IsNullOrEmpty(r.Scene))
                {
                    // Spawned from defaults it would stand at 0,0,0 in whatever scene the keeper is in.
                    Plugin.Log.LogWarning($"Persistence: the record of {r.FullId} is {(!r.Complete ? "cut off (no end line; the file was truncated)" : "without a scene")}; skipped.");
                    continue;
                }
                if (byFull.ContainsKey(r.FullId))
                {
                    Plugin.Log.LogWarning($"Persistence: {r.FullId} is in the file twice; the second one was skipped.");
                    continue;
                }
                byFull[r.FullId] = r;
                valid.Add(r);
                NoteIdUsed(r.Owner, r.Id);
            }
            var isDormant = new HashSet<Record>();
            var dropped = new HashSet<Record>();
            foreach (Record r in valid)
            {
                if (!OwnerPresent(r.Owner))
                {
                    isDormant.Add(r);
                }
            }
            foreach (Record r in valid)
            {
                if (r.ParentFull == null)
                {
                    continue;
                }
                if (!byFull.TryGetValue(r.ParentFull, out Record p))
                {
                    if (r.RemoveWithParent)
                    {
                        dropped.Add(r);
                        Plugin.Log.LogInfo($"Persistence: {r.FullId} {r.Label}: its parent {r.ParentFull} isn't kept; it went with it.");
                    }
                    else
                    {
                        r.ParentOwner = null; // an orphan, as it would have become
                    }
                }
                else if (isDormant.Contains(p))
                {
                    isDormant.Add(r); // back when its parent is
                }
            }
            foreach (Record r in valid)
            {
                if (!isDormant.Contains(r))
                {
                    continue;
                }
                dormant.Add(new DormantRecord
                {
                    Owner = r.Owner,
                    Id = r.Id,
                    Key = r.Key,
                    Scene = r.Scene,
                    Label = r.Label,
                    Parent = r.ParentFull,
                    Position = r.Position,
                    Cargo = r.Cargo.Count,
                    Why = OwnerPresent(r.Owner) ? $"its parent {r.ParentFull} is dormant" : $"{r.Owner} isn't installed",
                    Lines = r.Lines,
                });
            }
            foreach (DormantRecord d in dormant)
            {
                Plugin.Log.LogInfo($"Persistence: {d.FullId} {d.Label} is dormant ({d.Why}); kept in the file, back when its mod is.");
            }

            // Parents before children (no chains: two passes).
            var made = new Dictionary<string, Instance>(StringComparer.Ordinal);
            int items = 0, missing = 0, failed = 0, total = 0, chests = 0, chestsLeft = 0;
            var reclaimedChests = new HashSet<string>(StringComparer.Ordinal); // one cart per chest, whatever the records say
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (Record r in valid)
                {
                    if (isDormant.Contains(r) || dropped.Contains(r) || (r.ParentFull == null) != (pass == 0))
                    {
                        continue;
                    }
                    total++;
                    Instance parent = null;
                    if (r.ParentFull != null && !made.TryGetValue(r.ParentFull, out parent))
                    {
                        if (r.RemoveWithParent)
                        {
                            Plugin.Log.LogWarning($"Persistence: {r.FullId} {r.Label}: its parent {r.ParentFull} didn't come back; neither did it (its record is kept for the next load).");
                            failed++;
                            CarryForward(r, $"its parent {r.ParentFull} didn't come back");
                            continue;
                        }
                        parent = null;
                    }
                    Instance i = null;
                    var carried = new List<Item>();
                    try
                    {
                    if (TestFailRestore != null && TestFailRestore == r.FullId) throw new InvalidOperationException("the self-test's failure");
                    i = Spawn(new SpawnArgs
                    {
                        Owner = r.Owner,
                        Id = r.Id,
                        Key = string.IsNullOrEmpty(r.Key) ? null : r.Key,
                        Position = r.Position,
                        HasDonkey = r.Donkey,
                        HasCart = r.Cart,
                        FacingRight = r.FacingRight,
                        Scale = r.Scale,
                        Rideable = r.Rideable,
                        Parent = parent,
                        RemoveWithParent = r.RemoveWithParent,
                        SceneId = r.Scene, // its own scene, also a foal left behind by its parent: it catches up from there
                        Snap = false,
                        Persist = true,
                        Register = false,
                        Restoring = true,
                    }, out string why);
                    if (i == null)
                    {
                        Plugin.Log.LogWarning($"Persistence: {r.FullId} {r.Label} ({r.Scene}) could not be spawned again: {why} (its record is kept for the next load)");
                        failed++;
                        CarryForward(r, "it could not be spawned: " + why);
                        continue;
                    }
                    made[r.FullId] = i;
                    i.DisplayName = string.IsNullOrEmpty(r.Name) ? null : r.Name;
                    foreach (string[] s in r.Sets)
                    {
                        RestoreSetting(i, s[0], s[1], s[2]);
                    }
                    foreach (string[] d in r.DataLines)
                    {
                        if (!i.Data.TryGetValue(d[0], out Dictionary<string, string> m))
                        {
                            i.Data[d[0]] = m = new Dictionary<string, string>(StringComparer.Ordinal);
                        }
                        m[d[1]] = d[2];
                    }
                    i.ExtraLines.AddRange(r.Extra);
                    i.ColorsRig.MarkDirty(); // its own colours, built with its view
                    foreach (string guid in r.Cargo)
                    {
                        Item it = TakeDropBack(i.SceneId, guid, r.Position);
                        if (it != null)
                        {
                            carried.Add(it);
                        }
                        else
                        {
                            missing++;
                        }
                    }
                    if (carried.Count > 0)
                    {
                        i.CargoRig.SetCarried(carried); // onto its inventory when its view is prepared
                        items += carried.Count;
                    }
                    if (!string.IsNullOrEmpty(r.Chest) && r.Cart && reclaimedChests.Add(r.Chest))
                    {
                        if (ReclaimChest(i, r.Chest, r.Position, out Vector3? standing))
                        {
                            chests++;
                        }
                        else
                        {
                            chestsLeft++; // standing where it is (said above), never lost
                            if (standing.HasValue)
                            {
                                ClearCartOfChest(i, standing.Value, r.FacingRight);
                            }
                        }
                    }
                    Register(i); // InstanceSpawned, now that it is complete
                    restored.Add(i.Handle);
                    }
                    catch (Exception e)
                    {
                        if (i != null && instances.Contains(i))
                        {
                            Plugin.Log.LogWarning($"Persistence: {r.FullId} {r.Label}: part of its restore failed ({e.Message}); it is back.");
                            if (!restored.Contains(i.Handle)) restored.Add(i.Handle);
                            continue;
                        }
                        // One record's failure is its own (docs/multi-mod-loading.md 1.3): the items it took off the ground
                        // go back down where it stood, its view goes, and its record is written back as read.
                        Plugin.Log.LogWarning($"Persistence: {r.FullId} {r.Label} could not be restored ({e.Message}); its record is kept as it was and tried again at the next load. {e}");
                        failed++;
                        made.Remove(r.FullId);
                        foreach (Item it in carried)
                        {
                            try { MainGame.Instance.dropSystem.DropItem(it, r.Scene, r.Position); } catch (Exception e2) { Plugin.Log.LogWarning($"Persistence: {it.id} could not be set down again: {e2.Message}"); }
                        }
                        if (i != null)
                        {
                            try { i.Discard(); } catch (Exception e2) { Plugin.Log.LogWarning("Persistence: " + e2.Message); }
                        }
                        CarryForward(r, "its restore failed: " + e.Message);
                    }
                }
            }
            total += dropped.Count; // every record that wasn't dormant: back, dropped with its parent, or failed
            string note = $"{restored.Count} of {total} donkey(s)/cart(s) back, {items} cargo item(s) back on their carts"
                + (chests > 0 ? $", {chests} chest(s) back on their carts" : "")
                + (chestsLeft > 0 ? $", {chestsLeft} chest(s) left standing" : "")
                + (missing > 0 ? $", {missing} not found on the ground" : "")
                + (dormant.Count > 0 ? $", {dormant.Count} dormant" : "")
                + (dropped.Count + failed > 0 ? $", {dropped.Count + failed} not back (see above)" : "");
            PersistenceNote = $"Loaded {slotName}: {note}.";
            Plugin.Log.LogInfo($"Persistence: {slotName}: {note}.");
            return restored;
        }

        // A record that didn't come back though its owner is here (spawn refused, an error, its parent missing): kept
        // as read, like a dormant one, so the next save writes it again and the next load tries again; never lost
        // because one load went wrong (docs/multi-mod-loading.md 1.4).
        private static void CarryForward(Record r, string why)
        {
            dormant.Add(new DormantRecord
            {
                Owner = r.Owner,
                Id = r.Id,
                Key = r.Key,
                Scene = r.Scene,
                Label = r.Label,
                Parent = r.ParentFull,
                Position = r.Position,
                Cargo = r.Cargo.Count,
                Why = why,
                Lines = r.Lines,
            });
        }

        private static readonly HashSet<string> asideLogged = new HashSet<string>(StringComparer.Ordinal);

        // An override's owner counts as loaded when it is a plugin's GUID, or derived from one ("<guid>.ability.<mount>",
        // the panel's, the self-tests' sub-owners): a removed mod's values are set aside and written back unchanged
        // (docs/mounts-foundation-2.md 2.1: before, they were applied under a GUID nothing would ever clear).
        internal static bool OverrideOwnerLoaded(string by)
        {
            if (string.IsNullOrEmpty(by) || OwnerPresent(by)) return true;
            // the core's sub-owners (the panel, the self-tests) count; a plugin's GUID must match exactly, never by
            // prefix: "dreas.gk2.donkeyapi.example.skins" extends the API's GUID and is a mod of its own that may be gone
            foreach (string core in new[] { TuningWindow.PanelOwner, SelfTest.Owner })
            {
                if (by.StartsWith(core + ".", StringComparison.Ordinal)) return true;
            }
            int ab = by.IndexOf(AbilityOwnerMark, StringComparison.Ordinal);
            if (ab > 0) return OwnerPresent(by.Substring(0, ab)); // "<guid>.ability.<mount>": the mount's mod must be loaded (RestoreSetting drops ability lines before asking, by design: session-only values)
            return false;
        }

        internal const string AbilityOwnerMark = ".ability."; // MountCatalog.Register: an ability's owner is "<the mount's owner>.ability.<mount id>"
        // Exactly "<owner>.ability.<mount id>": a mount of a mod always has a dot in its id (Catalog.CheckId), so a mod's
        // own GUID that happens to hold ".ability." ("com.x.ability.tweaks") is not taken for one (its values were dropped).
        internal static bool IsAbilityOwner(string by)
        {
            if (by == null) return false;
            int ab = by.IndexOf(AbilityOwnerMark, StringComparison.Ordinal);
            if (ab <= 0) return false;
            string mount = by.Substring(ab + AbilityOwnerMark.Length);
            int dot = mount.IndexOf('.');
            return dot > 0 && dot < mount.Length - 1;
        }

        internal static void RestoreSetting(Instance i, string key, string by, string value) // internal for the self-test of the set-aside lines
        {
            if (by == Looks.TuningOwner || IsAbilityOwner(by)) return; // a creature's value, or an ability's, from an older side file: set again in play, never a fixed value
            if (key == "Effect" || key == "EffectWhen") return; // retired (2026-10-25, Effects.cs): a side file written while a mod's Effect row set them; dropped, not written back
            if (!OverrideOwnerLoaded(by))
            {
                i.AsideSets.Add(new[] { key, by, value });
                if (asideLogged.Add(by)) Plugin.Log.LogInfo($"Persistence: {i.Describe()} has settings set by {by}, which isn't loaded ({key} and maybe more); kept as they are, not applied, back when it is.");
                return;
            }
            try
            {
                ITuned t = new InstanceTuning(i).Find(key);
                object v = t.Clamp(TomlTypeConverter.ConvertToValue(value, t.ValueType));
                i.Overrides[t.Key] = v;
                i.OverrideOwners[t.Key] = string.IsNullOrEmpty(by) ? Plugin.Guid : by;
            }
            catch (Exception e)
            {
                // a key this version doesn't know (a newer one's), or a value it can't read: kept as read and written
                // back, never dropped (docs/multi-mod-loading.md 1.5)
                i.AsideSets.Add(new[] { key, by, value });
                Plugin.Log.LogWarning($"Persistence: {i.Describe()}'s setting {key} = {value} wasn't applied ({e.Message}); kept as it is in the side file.");
            }
        }

        // The chest with this GUID, standing within ReclaimRadius of where its cart stood, back onto the cart (CartChest).
        // standing: where the chest was left when it stands on the cart's own point (the cart then moves, ClearCartOfChest).
        private static bool ReclaimChest(Instance i, string guid, Vector3 at, out Vector3? standing)
        {
            standing = null;
            try
            {
                WgoData d = MainGame.WorldData.GetWgoData(new SGuid(Guid.Parse(guid)));
                if (d == null)
                {
                    Plugin.Log.LogWarning($"Persistence: the chest {guid} of {i.Describe()} is not in the save; nothing to put back.");
                    return false;
                }
                // 'at' is the donkey's root; the chest stood at the cart body, up to about 1.5 behind it: a wider ring.
                if (new Vector2(d.Position.x - at.x, d.Position.z - at.z).magnitude > ReclaimRadius + 1.5f || d.WorldId != i.SceneId)
                {
                    Plugin.Log.LogInfo($"Persistence: the chest {d.id} of {i.Describe()} stands at {d.Position:F1}, not at the cart ({at:F1}); left where it is.");
                    return false;
                }
                if (!i.ChestRig.Restore(d, "restored with the save"))
                {
                    Plugin.Log.LogInfo($"Persistence: the chest {d.id} of {i.Describe()} is left standing at {d.Position:F1} (see the line above).");
                    if (new Vector2(d.Position.x - at.x, d.Position.z - at.z).magnitude <= 0.8f)
                    {
                        standing = d.Position;
                    }
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Persistence: putting the chest {guid} back onto {i.Describe()} failed: {e.Message}");
                return false;
            }
        }

        // A chest left standing on the cart's own point (SetDownForSave stands it at the cart point, which is a free cart's
        // root) blocks the seat, so the cart could not be hitched again and nothing lifts the chest while the feature is
        // off (seen 2026-10-14). The cart is the mod's own temporary object: it moves one cart length ahead, so the chest
        // ends up behind its back end, where a set-down chest lies. Only in the loaded scene (the game's drop-spot search
        // is physics); elsewhere it stays until that scene's next load.
        private static void ClearCartOfChest(Instance i, Vector3 chest, bool facingRight)
        {
            try
            {
                if (LoadedScene(i.SceneId) == null)
                {
                    return;
                }
                Vector3 ahead = new Vector3(facingRight ? 1f : -1f, 0f, 0f);
                const float Length = 1.6f;    // the cart body (0.9) and a chest (0.8) with a gap between
                const float NearestRing = 0.75f; // GetPlayerDropPosition's first distance
                Vector3 anchor = chest + ahead * (Length - NearestRing);
                if (!SpecialPhysicsCastUtils.GetPlayerDropPosition(anchor, new Vector2(ahead.x, ahead.z), out Vector3 spot)
                    || new Vector2(spot.x - chest.x, spot.z - chest.z).magnitude < 1.2f)
                {
                    Plugin.Log.LogInfo($"Persistence: {i.Describe()} stays where its chest stands (no free spot ahead of it); move the chest to hitch it.");
                    return;
                }
                i.MoveTo(spot, null);
                Plugin.Log.LogInfo($"Persistence: {i.Describe()} moved to {spot:F1}, one length ahead of its chest at {chest:F1}, so it can be hitched with the chest standing behind it.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Persistence: moving {i.Describe()} clear of its chest failed; it stays where it is: {e.Message}");
            }
        }

        // The item with this GUID off the ground of its cart's scene (dropped, or in the scene's queue), wherever it lies
        // there, or null when it isn't in that scene (picked up, gone; one moved to another scene is said and stays).
        // Taken by its id, not by where it lies (the user, 2026-12-19): the side file belongs to this save (an older one
        // is set aside at the load) and names the item as this cart's, which the lend put down at the cart. The ground
        // can move it before the restore runs: the game's save fixer for saves before 1.014 moves a zombie's body lying
        // within 4 of the spot where its zombie last stood onto that spot (SaveCodeFixes_Helper.RestoreLostZombieBodies),
        // one before 1.013 a sunken drop onto a GD point (RelocateSunkenDrops), and a queued drop is placed at an open
        // spot near where it was put. The 3 of the old rule (ReclaimRadius) is only what counts as "where the cart
        // stood" in the log. Two drops of one id (a copy made before this load): the nearer goes on the cart, the other
        // stays, said.
        private static Item TakeDropBack(string sceneId, string guid, Vector3 near)
        {
            GameSceneData sd;
            try
            {
                sd = MainGame.WorldData.GetGameSceneDataById(sceneId);
            }
            catch
            {
                return null;
            }
            if (sd == null)
            {
                return null;
            }
            DropData d = null;
            bool queued = false;
            int found = 0;
            float best = float.MaxValue;
            Nearest(sd.droppedItems, guid, near, false, ref d, ref queued, ref found, ref best);
            Nearest(sd.queuedDrops, guid, near, true, ref d, ref queued, ref found, ref best);
            if (d == null)
            {
                string elsewhere = DropElsewhere(sceneId, guid);
                if (elsewhere != null)
                {
                    Plugin.Log.LogInfo($"Persistence: item {guid} of a cart in {sceneId} lies {elsewhere}; it stays there.");
                }
                return null;
            }
            if (found > 1)
            {
                Plugin.Log.LogWarning($"Persistence: {found} drops of one item ({d.Item?.id} {guid}) lie in {sceneId}: the one {best:F1} from where its cart stood goes back on the cart, the other(s) stay where they lie (the item was copied before this load).");
            }
            if (best > ReclaimRadius)
            {
                Plugin.Log.LogInfo($"Persistence: {d.Item?.id} {guid} lay {best:F1} from where its cart stood ({(queued ? "in the scene's queue" : "on the ground")} at {d.Position:F1}); taken back onto the cart by its id (the game's save fixer moves a zombie's body to where the zombie last stood).");
            }
            try
            {
                Item it = d.Item;
                MainGame.Instance.dropSystem.RemoveDrop(d, sceneId);
                if (it?.UniqueId != null)
                {
                    ZombieRoster.CancelReturn(it.UniqueId); // as the game's own pickup off the ground (BigDropInteractionHandler.Interact): no delivery brings it back from here; its Follow stays (the arrow is over the cart now)
                }
                return it;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Persistence: taking {d.Item?.id} back off the ground failed; it stays there: {e.Message}");
                return null;
            }
        }

        // The drop of this GUID in the list nearest to 'near' so far (flat distance), and how many there are.
        private static void Nearest(List<DropData> drops, string guid, Vector3 near, bool isQueue, ref DropData d, ref bool queued, ref int found, ref float best)
        {
            if (drops == null) return;
            for (int k = 0; k < drops.Count; k++)
            {
                DropData x = drops[k];
                if (x == null || x.IsRemoving || !SameGuid(x, guid)) continue;
                found++;
                Vector3 at = x.Position;
                float dist = new Vector2(at.x - near.x, at.z - near.z).magnitude;
                if (dist < best || d == null)
                {
                    best = dist;
                    d = x;
                    queued = isQueue;
                }
            }
        }

        // Where a drop of this GUID lies outside its cart's scene ("in <scene> at <position>"), or null: for the log only.
        private static string DropElsewhere(string sceneId, string guid)
        {
            try
            {
                List<GameSceneData> scenes = MainGame.WorldData?.gameSceneDataList;
                if (scenes == null) return null;
                for (int s = 0; s < scenes.Count; s++)
                {
                    GameSceneData sd = scenes[s];
                    if (sd == null || sd.id == sceneId) continue;
                    DropData d = null;
                    bool queued = false;
                    int found = 0;
                    float best = float.MaxValue;
                    Nearest(sd.droppedItems, guid, Vector3.zero, false, ref d, ref queued, ref found, ref best);
                    Nearest(sd.queuedDrops, guid, Vector3.zero, true, ref d, ref queued, ref found, ref best);
                    if (d != null) return $"in {sd.id} at {d.Position:F1}{(queued ? " (in the scene's queue)" : "")}";
                }
            }
            catch
            {
            }
            return null;
        }

        private static bool SameGuid(DropData d, string guid)
        {
            try
            {
                return d?.Item?.UniqueId != null && string.Equals(d.Item.UniqueId.Id, guid, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        // ------------------------------------------------------------------ helpers

        private static void Line(StringBuilder sb, string name, params string[] values)
        {
            sb.Append(name);
            foreach (string v in values)
            {
                sb.Append('\t').Append(Esc(v));
            }
            sb.Append('\n');
        }

        // Tabs separate fields and a line is a field list: tabs, line breaks and backslashes inside a value are escaped.
        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return "";
            }
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        private static string Unesc(string s)
        {
            if (s.IndexOf('\\') < 0)
            {
                return s;
            }
            var sb = new StringBuilder(s.Length);
            for (int k = 0; k < s.Length; k++)
            {
                char c = s[k];
                if (c == '\\' && k + 1 < s.Length)
                {
                    char n = s[++k];
                    sb.Append(n == 't' ? '\t' : n == 'n' ? '\n' : n == 'r' ? '\r' : n);
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static string Bool(bool b) => b ? "true" : "false";

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        private static float P(string s) => Numbers.TryFloat(s, out float v) ? v : 0f; // never NaN: a donkey at NaN would be nowhere
    }
}
