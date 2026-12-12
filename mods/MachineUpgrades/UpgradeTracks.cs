using System.Collections.Generic;

namespace MachineUpgrades
{
    internal enum Effect { Storage, Efficiency, Quality, Performance, Batches, Output, ReinforcedBars }

    internal sealed class Track
    {
        internal readonly Effect Effect;
        internal readonly string Material;
        internal readonly string MaterialName;
        internal readonly int Max;
        internal readonly int PerStep;
        internal string Tag { get; }

        internal Track(Effect effect, string material, string materialName, int max, int perStep = 0)
        {
            Effect = effect;
            Material = material;
            MaterialName = materialName;
            Max = max;
            PerStep = perStep;
            // Levels are item tags, so they travel with the save. Build their keys once.
            Tag = "MACHINE_UPGRADES_" + effect.ToString().ToUpperInvariant() + "_INT";
        }

        // Batches and Output consume an empty copy of the machine itself.
        internal bool UsesDonorMachine => Effect == Effect.Batches || Effect == Effect.Output;
    }

    internal static partial class Upgrades
    {
        internal const string Furnace = "furnace";
        internal const string Printer = "printer";
        internal const string Recycler = "recycler";
        internal const string Deconstructor = "deconstructor";
        internal const string Hydroponic = "hydroponic";
        internal const string MoistureFarm = "moisture_farm";
        internal const string WaterPurifier = "water_purifier";
        internal const string Evaporator = "evaporator";
        internal const string Desequencer = "desequencer";
        internal const string ChemFinisher = "chem_finisher";
        internal const string Cage = "animal_cage";
        // Matched by identifier only, with no reference to the other mod's assembly.
        internal const string IntegratedFarm = "agri_integrated_farm";

        private const string Ingot = "metal_ingot";
        private const string IngotName = "item_metal_ingot_name";
        private const string Electronic = "common_electronic";
        private const string ElectronicName = "item_common_electronic_name";
        private const string Wire = "wire";
        private const string WireName = "item_wire_name";
        private const string WaterFilter = "water_filter";
        private const string WaterFilterName = "item_water_filter_name";

        private static Track Efficiency40() => new Track(Effect.Efficiency, Electronic, ElectronicName, 40, 5);

        // Storage: each Metal Ingot adds one row, ending at 12 rows on every grid.
        internal static readonly Dictionary<string, Track[]> Machines = new Dictionary<string, Track[]>
        {
            {
                Cage, new[]
                {
                    new Track(Effect.ReinforcedBars, "module_extractor", "item_module_extractor_name", 3),
                }
            },
            {
                Furnace, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 6),
                    Efficiency40(),
                    new Track(Effect.Quality, "advanced_flux_agent", "item_advanced_flux_agent_name", 20, 10),
                    new Track(Effect.Batches, Furnace, "item_furnace_name", 5),
                }
            },
            {
                Printer, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 7),
                    Efficiency40(),
                    new Track(Effect.Performance, Wire, WireName, 20, 5),
                    new Track(Effect.Quality, "gun_part", "item_gun_part_name", 25, 4),
                }
            },
            {
                Recycler, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 7),
                    Efficiency40(),
                    new Track(Effect.Performance, Wire, WireName, 8, 25),
                    new Track(Effect.Quality, "glass_cullet", "item_glass_cullet_name", 20, 5),
                }
            },
            {
                Deconstructor, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 8),
                    Efficiency40(),
                    new Track(Effect.Performance, Wire, WireName, 20, 5),
                    new Track(Effect.Quality, "module_extractor", "item_module_extractor_name", 20, 10),
                }
            },
            {
                // The game counts Performance and Quality at half on this machine.
                Hydroponic, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 6),
                    Efficiency40(),
                    new Track(Effect.Performance, Wire, WireName, 20, 10),
                    new Track(Effect.Quality, "common_chemical", "item_common_chemical_name", 40, 5),
                }
            },
            {
                // Quality produces Pure Water at 150%.
                MoistureFarm, new[]
                {
                    Efficiency40(),
                    new Track(Effect.Performance, Wire, WireName, 20, 5),
                    new Track(Effect.Quality, WaterFilter, WaterFilterName, 150, 1),
                }
            },
            {
                // Quality produces only pure water at 200%.
                WaterPurifier, new[]
                {
                    Efficiency40(),
                    new Track(Effect.Performance, Wire, WireName, 20, 5),
                    new Track(Effect.Quality, WaterFilter, WaterFilterName, 200, 1),
                }
            },
            {
                Evaporator, new[]
                {
                    Efficiency40(),
                    new Track(Effect.Performance, Wire, WireName, 20, 5),
                }
            },
            {
                // The game does not use Quality on the Desequencer.
                Desequencer, new[]
                {
                    new Track(Effect.Efficiency, "powerblock", "item_powerblock_name", 8, 25),
                    new Track(Effect.Performance, "module_extractor", "item_module_extractor_name", 8, 25),
                    new Track(Effect.Output, Desequencer, "item_desequencer_name", 3),
                }
            },
            {
                // No power or stats: only the Output grid can grow.
                ChemFinisher, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 8),
                }
            },
        };
    }
}
