using System;
using MachineUpgrades;

namespace LocalMods
{
    internal static partial class DropEnding
    {
        private const string LogName = "[Machine Upgrades]";
        private static readonly bool Sections = false;
        private static Action<string> Log => Storage.Log;
        private static Action<string, Exception> LogFault => null;
        private static bool Enabled() => MachineUpgrades.MachineUpgradesMod.Running;
        private static long FaultCount() => Storage.Faults;
        private static int PackedUnits(GameItem source) => CompactedMaterial.ContainedUnits(source);

        static partial void ConfigureUpgradeDrop(ref Func<GameItem, GameItem, bool> pair) => pair = UpgradePairAllowed;
        static partial void ConfigureUpgradeClick(ref Func<GameItem, GameItem, bool> pair) => pair = Upgrades.ClickPair;

        [ThreadStatic] private static bool previewAdmission;
        private static readonly Func<GameItem, GameItem, bool> compactedPreview = CheckPreviewTarget;

        static partial void ConfigureUpgradePreview(ref Func<GameItem, GameItem, bool> question) =>
            question = (source, target) => Upgrades.CanApplySafely(source, target)
                ? CheckPreviewTarget(source, target) : CompactedMaterial.CanTarget(source, target)
                && CompactedMaterial.OtherAllows(source, target, compactedPreview);

        private static bool CheckPreviewTarget(GameItem source, GameItem target)
        {
            previewAdmission = false;
            return TargetAllows(source, target) && previewAdmission;
        }

        // Observe both answers from the same CanTarget invocation. The release still checks competing handlers live.
        internal static void ObservePreviewAdmission(GameItem source, GameItem target, bool before, bool after)
        {
            if (AskingPreview(source, target))
                previewAdmission = !before && after;
        }

        private static bool UpgradePairAllowed(GameItem source, GameItem target) =>
            (Upgrades.CanApplySafely(source, target) && !MachineTargetUpgradePatch.OtherAllows(source, target))
            || (CompactedMaterial.CanTarget(source, target)
                && !CompactedMaterial.OtherAllows(source, target, MachineTargetUpgradePatch.OtherAllows));

        static partial void ConfigureUpgradeRepeat(ref Func<bool> repeat, ref Func<GameItem, bool> spent)
        {
            repeat = () => Upgrades.StackSteps();
            spent = Material.Spent;
        }

        private static void ReportAttempt(GameItem source, Drop drop) =>
            ReportUpgrade(source, drop.Target, Upgrades.DropReasons, OtherAllowsDrop);

        private static bool OtherAllowsDrop(GameItem source, GameItem target)
        {
            bool before = MachineMayTargetUpgradePatch.Suppress;
            MachineMayTargetUpgradePatch.Suppress = true;
            try
            {
                return source.MayTarget(target) && source.CanTarget(target);
            }
            finally
            {
                MachineMayTargetUpgradePatch.Suppress = before;
            }
        }
    }
}

