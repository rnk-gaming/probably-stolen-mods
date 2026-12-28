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
        private static bool packedUsableTried, itemStacksRunning;

        internal static void InstallPackedUsable()
        {
            if (!Active || !Installed || Runtime.Mode != StackMode.Economy || packedUsableTried)
                return;
            packedUsableTried = true;
            Harmony harmony = null;
            MethodInfo target = null, postfix = null;
            try
            {
                // Economy skips its use snapshots when ItemStacks runs. Check once after mod discovery.
                itemStacksRunning = ModHelper.IsModRunning("item_stacking");
                target = FindUsable();
                if (target == null || target.Name != "Usable" || target.IsGenericMethod
                    || !Fits(target, typeof(bool), typeof(GameItem)))
                {
                    Report("stack usable shape", "Station Economy's usable-item rule is laid out differently; "
                        + "compacted materials and items with uses left stay apart.");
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
                Fault("connecting Station Economy's usable-item rule", error);
            }
        }

        internal static void PackedUsablePostfix(GameItem __0, ref bool __result)
        {
            try
            {
                if (!__result || Runtime.Mode != StackMode.Economy || !On() || __0 == null)
                    return;
                if (PackedMaterials.IsPack(__0))
                {
                    if (PackedMaterials.CanStack(__0) && !PackedMaterials.Changing(__0)
                        && __0.onToggleSlotItemFunc == null && __0.onConfigureSlotItemFunc == null
                        && !Rules.HasUseCount(__0) && !Rules.IsLottery(__0))
                        __result = false;
                }
                else if (EconomyAllowsUseCount(__0))
                    __result = false;
            }
            catch (Exception error)
            {
                Fault("checking whether a usable item can stack", error);
            }
        }

        internal static bool EconomyAllowsUseCount(GameItem item) => !itemStacksRunning
            && NestedUseGuard.Installed && RestGuard.Installed
            && GameShape.CountedUseReady && GameShape.PourReady
            // The morning single-item check must leave existing stacks intact. Pair rejects new merges.
            && (UnitCandidate.IsStack(item) || !Rules.NightRunSpends(item))
            && Rules.HasUseCount(item) && Rules.EconomyUseCountRefusal(item) == null;
    }
}
