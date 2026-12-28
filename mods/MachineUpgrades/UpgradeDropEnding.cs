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

