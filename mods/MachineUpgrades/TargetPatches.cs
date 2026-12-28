using System;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayTarget))]
    internal static class MachineMayTargetUpgradePatch
    {
        internal static bool Suppress;

        private static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result) =>
            AllowUpgrade(__instance, targetItem, ref __result);

        internal static void AllowUpgrade(GameItem source, GameItem target, ref bool result)
        {
            if (Suppress)
                return;
            if (!result && (Upgrades.CanApplySafely(source, target) || CompactedMaterial.CanTarget(source, target)))
                result = true;
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanTarget))]
    internal static class MachineCanTargetUpgradePatch
    {
        private static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result) =>
            MachineMayTargetUpgradePatch.AllowUpgrade(__instance, targetItem, ref __result);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target))]
    internal static class MachineTargetUpgradePatch
    {
        private static readonly Func<GameItem, GameItem, bool> ApplyStep = Upgrades.ApplyStep;
        private static readonly Func<GameItem, GameItem, bool> CanApply = Upgrades.CanApplySafely;
        private static readonly Func<bool> NoPendingStep = () => false;
        internal static Func<GameItem, GameItem, bool> OtherAllows = OtherAllowsUpgrade;

        private static bool OtherAllowsUpgrade(GameItem source, GameItem target)
        {
            bool before = MachineMayTargetUpgradePatch.Suppress;
            MachineMayTargetUpgradePatch.Suppress = true;
            try
            {
                return source.CanTarget(target);
            }
            finally
            {
                MachineMayTargetUpgradePatch.Suppress = before;
            }
        }

        private static bool Prefix(GameItem __instance, GameItem targetItem)
        {
            if (CompactedMaterial.NeedsTargetUse(__instance, targetItem))
            {
                if (OtherAllows(__instance, targetItem))
                    return true;
                CompactedMaterial.UseOn(__instance, targetItem);
                DropEnding.Used(__instance, targetItem);
                return false;
            }
            if (!Upgrades.CanApplySafely(__instance, targetItem))
                return true;

            // The game or another mod already handles this pair: leave it alone.
            // Its exceptions propagate; only our work belongs inside the guard.
            bool handledElsewhere = OtherAllows(__instance, targetItem);
            if (handledElsewhere)
                return true;

            try
            {
                if (Drop(__instance, targetItem))
                {
                    DropEnding.Used(__instance, targetItem);
                    return false;
                }
            }
            catch (Exception error)
            {
                Storage.Fault("machine upgrade", error);
            }
            return true;
        }

        // Keep the captured callback off queries and drops that another handler owns.
        private static bool Drop(GameItem source, GameItem target) =>
            Material.Held(source, () => Material.Dropped(source, target,
                ApplyStep, NoPendingStep, false, Upgrades.StackSteps(), CanApply));

        // Open before any other prefix; close after every postfix so stack restorers
        // still see the spent final unit until the entire targeting call has ended.
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Enter(out Material.Frame __state) => __state = Material.Enter();

        private static void Postfix(GameItem __instance, GameItem targetItem, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Used(__instance, targetItem);
        }

        private static void Finalizer(Material.Frame __state) => Material.Leave(__state);
    }
}
