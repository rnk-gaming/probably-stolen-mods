using System;

namespace LocalMods
{
    internal static partial class DropEnding
    {
        private const string LogName = "[Storage Upgrades]";
        private static readonly bool Sections = false;
        private static Action<string> Log => Storage.Log;
        private static Action<string, Exception> LogFault => null;
        private static bool Enabled() => StorageUpgrades.StorageUpgradesMod.Running;
        private static long FaultCount() => Storage.Faults;
        private static int PackedUnits(GameItem source) => 0;

        private static void ReportAttempt(GameItem source, Drop drop) =>
            ReportUpgrade(source, drop.Target, Storage.DropReasons, StorageUpgrades.TargetPatch.GameAllows);
    }
}

