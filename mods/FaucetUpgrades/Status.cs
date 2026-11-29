using System;

namespace FaucetUpgrades
{
    internal enum Lamp { Off, Green, Amber, Red }

    [Flags]
    internal enum Attention
    {
        None = 0, Breakthrough = 1, SupplyEmpty = 2, FiltersSpent = 4, NoPower = 8,
        WasteNearFull = 16, SupplyLow = 32, FilterLow = 64, OutputFull = 128,
        WasteContainerFull = 256, EmptySupplyContainer = 512, BlockedSlot = 1024
    }

    internal static class Status
    {
        internal const Attention Red = Attention.Breakthrough | Attention.SupplyEmpty
            | Attention.FiltersSpent | Attention.NoPower;
        internal static Lamp Colour(bool enabled, Attention causes) =>
            Colour(enabled, (causes & Red) != 0, (causes & ~Red) != 0);
        internal static Lamp Colour(bool enabled, bool red, bool amber) =>
            !enabled ? Lamp.Off : red ? Lamp.Red : amber ? Lamp.Amber : Lamp.Green;
        internal static bool WasteWarning(long held, long capacity, int threshold = 80) =>
            capacity > 0 && held >= 0 && (threshold >= 100 ? TankRules.Full(held, capacity)
                : held * 100m >= capacity * (decimal)Math.Max(1, threshold));
        internal static bool SupplyWarning(long held, long capacity, int threshold = 20) =>
            capacity > 0 && held >= 0 && held * 100m <= capacity * (decimal)Math.Max(0, Math.Min(100, threshold));
        internal static bool FilterWarning(decimal remaining, decimal maximum, bool spare) =>
            maximum > 0 && remaining <= maximum * .2m && !spare;
    }
}
