using System;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Let Economy keep its normal value, split, delivery and sweep paths for full packs.
    internal static partial class Bridge
    {
        internal static Func<MethodInfo> FindUsable = () => AccessTools.Method("StationEconomy.Stacking:Usable");
        internal static bool PackedUsableInstalled;
        private static bool packedUsableTried;

        internal static void InstallPackedUsable()
        {
            if (!Active || !Installed || Runtime.Mode != StackMode.Economy || packedUsableTried)
                return;
            packedUsableTried = true;
            Harmony harmony = null;
            MethodInfo target = null, postfix = null;
            try
            {
                target = FindUsable();
                if (!PackedMaterials.Installed || target == null || target.IsGenericMethod
                    || !Fits(target, typeof(bool), typeof(GameItem)))
                {
                    Report("packed usable shape", "Station Economy's usable-item rule or the material compactor "
                        + "is laid out differently; compacted materials stay apart.");
                    return;
                }
                harmony = new Harmony(HarmonyId);
                postfix = AccessTools.Method(typeof(Bridge), nameof(PackedUsablePostfix));
                harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                PackedUsableInstalled = true;
            }
            catch (Exception error)
            {
                Remove(harmony, target, postfix);
                Fault("connecting compacted materials to Station Economy", error);
            }
        }

        internal static void PackedUsablePostfix(GameItem __0, ref bool __result)
        {
            try
            {
                if (!__result || Runtime.Mode != StackMode.Economy || !On()
                    || !PackedMaterials.IsPack(__0) || !PackedMaterials.CanStack(__0)
                    || PackedMaterials.Changing(__0) || __0.onToggleSlotItemFunc != null
                    || __0.onConfigureSlotItemFunc != null || __0.IsTag("USE_COUNT_ITEM_TAG")
                    || __0.IsTag("SCRATCHER_TAG") || (__0.itemTypes?.Contains("LOTTERY") ?? false)
                    || (__0.identifier?.StartsWith("scratcher", StringComparison.Ordinal) ?? false)
                    || (__0.identifier?.StartsWith("lottery_ticket", StringComparison.Ordinal) ?? false))
                    return;
                __result = false;
            }
            catch (Exception error)
            {
                Fault("checking a compacted material's usability", error);
            }
        }
    }
}
