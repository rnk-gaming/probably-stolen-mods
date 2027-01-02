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
            if (DropEnding.Match(source, target)?.Paused == true)
            {
                result = false;
                return;
            }
            if (!result && (Upgrades.CanApplySafely(source, target) || CompactedMaterial.CanTarget(source, target)))
                result = true;
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanTarget))]
    internal static class MachineCanTargetUpgradePatch
    {
        private static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            bool before = __result;
            MachineMayTargetUpgradePatch.AllowUpgrade(__instance, targetItem, ref __result);
            DropEnding.ObservePreviewAdmission(__instance, targetItem, before, __result);
        }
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
            var attempt = DropEnding.Match(__instance, targetItem);
            // A pack admitted at group release may use a game callback as well as our fallback.
            if (attempt?.KeepAtSource == true && CompactedMaterial.Kind(__instance) != null
                && DropEnding.Faulted(DropEnding.Active))
                return false;
            if (CompactedMaterial.NeedsTargetUse(__instance, targetItem))
            {
                if (OtherAllows(__instance, targetItem))
                    return true;
                if (attempt != null && DropEnding.Faulted(DropEnding.Active))
                    return false;
                CompactedMaterial.UseOn(__instance, targetItem);
                DropEnding.Used(__instance, targetItem);
                return false;
            }
            if (attempt != null && !DropEnding.UpgradeReady)
                attempt = null;
            bool native = attempt != null && BottlePrinterPaymentPatch.CanPay(__instance, targetItem);
            if (!native && !Upgrades.CanApplySafely(__instance, targetItem))
                return true;
            if (attempt != null && attempt.BeforeUse == 0)
                DropEnding.StartUpgrade(attempt);
            if (native)
                return ApplyDrop(attempt, targetItem, native: true);
            // The game or another mod already handles this pair: leave it alone.
            // Its exceptions propagate; only our work belongs inside the guard.
            bool handledElsewhere = OtherAllows(__instance, targetItem);
            if (handledElsewhere)
                return true;
            if (attempt != null)
                return ApplyDrop(attempt, targetItem);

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

        private static bool ApplyDrop(DropEnding.Attempt attempt, GameItem target, bool native = false)
        {
            var drop = DropEnding.Active;
            GameItem source = attempt.Source;
            if (attempt.Paused || DropEnding.Faulted(drop) || attempt.Held <= 0
                || !DropEnding.Unmoved(attempt) || Material.Spent(source))
                return false;
            attempt.Paused = true;
            if (native)
            {
                NativeUpgradePayment.Start(attempt);
                return true;
            }
            attempt.Progress = Material.Step(source, target, CanApply, ApplyStep);
            if (!attempt.Progress)
                return !DropEnding.Faulted(drop);
            DropEnding.Used(source, target);
            return false;
        }

        // Keep the captured callback off queries and drops that another handler owns.
        private static bool Drop(GameItem source, GameItem target) =>
            Material.Held(source, () => Material.Dropped(source, target,
                ApplyStep, NoPendingStep, false, Upgrades.StackSteps(), CanApply));

        // Open before any other prefix; close after every postfix so stack restorers
        // still see the spent final unit until the entire targeting call has ended.
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Enter(out NativeUpgradePayment.Frame __state) => __state = NativeUpgradePayment.Enter();

        [HarmonyPriority(Priority.First)]
        private static void Postfix(GameItem __instance, GameItem targetItem, bool __runOriginal) =>
            NativeUpgradePayment.Finish(__instance, targetItem, __runOriginal);

        private static void Finalizer(NativeUpgradePayment.Frame __state) => NativeUpgradePayment.Leave(__state);
    }
}
