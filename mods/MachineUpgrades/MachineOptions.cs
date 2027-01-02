using System;
using System.Collections.Generic;

namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
        private static readonly Dictionary<string, MachineOption> MachineOptions = new()
        {
            [Furnace] = new(() => FurnaceCreatedUpgradePatch.Available, hasModuleGrid: true),
            [Printer] = new(() => PrinterCreatedStorageRestorePatch.Available),
            [BottlePrinter] = new(() => BottlePrinterCreatedPatch.Available && BottlePrinterCreatedPatch.Active,
                keepGameStats: true),
            [Hydroponic] = new(() => HydroponicCreatedStorageRestorePatch.Available, TextKeys.Hydroponic),
            [ChemFinisher] = new(() => ChemFinisherCreatedStorageRestorePatch.Available),
            [Recycler] = new(() => RecyclerCreatedStorageRestorePatch.Available, TextKeys.Recycler),
            [Deconstructor] = new(() => DeconstructorCreatedStorageRestorePatch.Available),
            [AutoButcher] = new(() => AutoButcherCreatedStorageRestorePatch.Available),
            [FeedDispenser] = new(() => FeedDispenserCreatedStorageRestorePatch.Available),
            [Recharger] = new(() => RechargerCreatedStorageRestorePatch.Available, TextKeys.Recharger,
                storageHelp: true),
            [PowerBloc] = new(() => PowerBlocCreatedChargingPatch.Available),
            [Projector] = new(help: TextKeys.Projector),
            [Desequencer] = new(hasModuleGrid: true),
            [Dna] = new(help: TextKeys.Dna),
            [Alarm] = new(help: TextKeys.Alarm),
            // The press and AgeWell set their own game stats.
            [AmmoPress] = new(() => AmmoPressCreatedStorageRestorePatch.Available, TextKeys.AmmoPress,
                storageHelp: true, keepGameStats: true),
            [AgeWell] = new(() => AgeWellDaysPatch.Available, keepGameStats: true, hasModuleGrid: true),
            [Ras] = new(() => RasFilterPatch.Available, keepGameStats: true),
        };

        private static MachineOption OptionsFor(string id) =>
            MachineOptions.TryGetValue(id, out var options) ? options : default;

        private readonly struct MachineOption
        {
            internal readonly Func<bool> Available;
            internal readonly string Help;
            internal readonly bool StorageHelp;
            internal readonly bool KeepGameStats;
            internal readonly bool HasModuleGrid;

            internal MachineOption(Func<bool> available = null, string help = null, bool storageHelp = false,
                bool keepGameStats = false, bool hasModuleGrid = false)
            {
                Available = available;
                Help = help;
                StorageHelp = storageHelp;
                KeepGameStats = keepGameStats;
                HasModuleGrid = hasModuleGrid;
            }
        }
    }
}
