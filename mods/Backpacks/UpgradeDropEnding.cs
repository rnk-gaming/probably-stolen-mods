using System;

namespace LocalMods
{
    internal static partial class DropEnding
    {
        private const string LogName = "[Backpacks]";
        private static readonly bool Sections = false;
        private static Action<string> Log => Storage.Log;
        private static Action<string, Exception> LogFault => null;
        private static bool Enabled() => Backpacks.BackpacksMod.Running;
        private static long FaultCount() => Storage.Faults;
        private static int PackedUnits(GameItem source) => CompactedMaterial.ContainedUnits(source);

        private static void ReportAttempt(GameItem source, Drop drop) =>
            ReportUpgrade(source, drop.Target, Backpacks.Backpacks.DropReasons, Backpacks.BackpackTargetUpgradePatch.GameAllows);
    }
}

