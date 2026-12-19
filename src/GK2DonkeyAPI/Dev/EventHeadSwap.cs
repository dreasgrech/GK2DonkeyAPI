using System;
using System.Reflection;
using HarmonyLib;

namespace GK2DonkeyAPI
{
    // The game's event head swap forced for a self-test (docs/game-update-26404424.md "Halloween",
    // docs/game-update-27480838.md): a prefix on TemporaryEventHeadSkinOverride.Resolve, which every head and every lying
    // or carried zombie picture goes through (ResolveDropIconId, IsReplaced, SkinPresetGK2), so a scenario sees one
    // event's table, or none, on any date. Since game 1.014 one Resolve serves both events (Halloween's table first,
    // then Christmas's); before it was HalloweenHeadSkinOverride.Resolve (this class was HalloweenSwap). Begin, Set, End
    // in a finally.
    internal static class EventHeadSwap
    {
        internal enum Table
        {
            None,       // every head its own
            Halloween,
            Christmas,
        }

        private static Table? force; // null: the game's own answer (its dates and settings)
        private static Harmony harmony;

        // False with the reason when the method is not there or can't be patched (a game update): the scenario skips.
        internal static bool Begin(out string error)
        {
            End();
            error = null;
            try
            {
                // looked up by a literal type and name (the dependency manifest reads those)
                MethodInfo resolve = AccessTools.DeclaredMethod(typeof(TemporaryEventHeadSkinOverride), "Resolve", new[] { typeof(int) });
                if (resolve == null)
                {
                    error = "TemporaryEventHeadSkinOverride.Resolve not found";
                    return false;
                }
                harmony = new Harmony(Plugin.Guid + ".selftest.eventhead");
                harmony.Patch(resolve, prefix: new HarmonyMethod(typeof(EventHeadSwap), nameof(ResolvePrefix)));
                return true;
            }
            catch (Exception e)
            {
                error = "patching TemporaryEventHeadSkinOverride.Resolve failed: " + e.Message;
                End();
                return false;
            }
        }

        internal static void Set(Table table) => force = table;

        internal static void End()
        {
            force = null;
            if (harmony == null) return;
            try { harmony.UnpatchSelf(); } catch (Exception e) { Plugin.Log.LogWarning("[test] unpatching TemporaryEventHeadSkinOverride.Resolve failed: " + e.Message); }
            harmony = null;
        }

        // One event's table, as the game reads it (EventHeadSkinOverride<T>.ReplaceHead: the head itself when the table
        // asset is missing).
        internal static int Replace(Table table, int headId)
        {
            switch (table)
            {
                case Table.Halloween: return EventHeadSkinOverride<HalloweenHeadSkinOverride>.ReplaceHead(headId);
                case Table.Christmas: return EventHeadSkinOverride<ChristmasHeadSkinOverride>.ReplaceHead(headId);
                default: return headId;
            }
        }

        private static bool ResolvePrefix(int headId, ref int __result)
        {
            if (force == null)
            {
                return true;
            }
            __result = Replace(force.Value, headId);
            return false;
        }
    }
}
