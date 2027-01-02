using System;
using System.Collections.Generic;
using System.Linq;

namespace MachineUpgrades
{
    internal enum Effect
    {
        Storage, Efficiency, Quality, Performance, Batches, Output, ReinforcedBars, Charging, Cycles, Capacity,
        FilterWear
    }

    internal sealed class TrackTier
    {
        internal readonly string Material;
        internal readonly string MaterialName;
        internal readonly int Steps;
        internal readonly int PerStep;

        internal TrackTier(string material, string materialName, int steps, int perStep)
        {
            Material = material;
            MaterialName = materialName;
            Steps = steps;
            PerStep = perStep;
        }
    }

    internal sealed class Track
    {
        internal readonly Effect Effect;
        internal readonly string Material;
        internal readonly string MaterialName;
        internal readonly int Max;
        internal readonly int PerStep;
        private readonly Func<bool> availability;
        internal readonly TrackTier[] Tiers;
        internal readonly bool FullChargeValue;
        internal string Tag { get; }

        internal Track(Effect effect, string material, string materialName, int max, int perStep = 0,
            Func<bool> availability = null)
        {
            Effect = effect;
            Material = material;
            MaterialName = materialName;
            Max = max;
            PerStep = perStep;
            this.availability = availability;
            // Levels are item tags, so they travel with the save. Build their keys once.
            Tag = "MACHINE_UPGRADES_" + effect.ToString().ToUpperInvariant() + "_INT";
        }

        internal int RowsPerStep => PerStep == 0 ? 1 : PerStep;
        internal bool Available => availability?.Invoke() ?? true;

        internal Track(Effect effect, bool fullChargeValue, params TrackTier[] tiers)
            : this(effect, null, null, tiers.Sum(tier => tier.Steps))
        {
            Tiers = tiers;
            FullChargeValue = fullChargeValue;
        }

        internal TrackTier NextTier(int level)
        {
            foreach (TrackTier tier in Tiers)
            {
                if (level < tier.Steps)
                    return tier;
                level -= tier.Steps;
            }
            return null;
        }

        internal int BonusAt(int level)
        {
            if (Tiers == null)
                return Math.Min(level, Max) * PerStep;
            int bonus = 0;
            foreach (TrackTier tier in Tiers)
            {
                int steps = Math.Min(level, tier.Steps);
                bonus += steps * tier.PerStep;
                level -= steps;
                if (level == 0)
                    break;
            }
            return bonus;
        }
    }

    internal static partial class Upgrades
    {
        internal const string Furnace = "furnace";
        internal const string Printer = "printer";
        internal const string BottlePrinter = "bottle_printer";
        internal const string Recycler = "recycler";
        internal const string Deconstructor = "deconstructor";
        internal const string Hydroponic = "hydroponic";
        internal const string MoistureFarm = "moisture_farm";
        internal const string WaterPurifier = "water_purifier";
        internal const string Evaporator = "evaporator";
        internal const string Desequencer = "desequencer";
        internal const string ChemFinisher = "chem_finisher";
        internal const string Cage = "animal_cage";
        internal const string AmmoPress = "ammo_press";
        internal const string AutoButcher = "auto_butcher";
        internal const string FeedDispenser = "livestock_feed_dispenser";
        internal const string Projector = "mirage_projector";
        internal const string Dna = "plant_dna_manipulator";
        internal const string Alarm = "security_alarm";
        internal const string Recharger = "recharger";
        internal const string PowerBloc = "powerblock";
        internal const string AgeWell = "wine_rack";
        internal const string Ras = "ras";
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
        private static Track Performance(int max = 20, int step = 5) =>
            new Track(Effect.Performance, Wire, WireName, max, step);
        private static Track GlassQuality() =>
            new Track(Effect.Quality, "glass_cullet", "item_glass_cullet_name", 20, 5);

        // Each Metal Ingot adds one row to each grid that has fewer than twelve rows.
        internal static readonly Dictionary<string, Track[]> Machines = new Dictionary<string, Track[]>
        {
            { BottlePrinter, new[] { new Track(Effect.Capacity, Electronic, ElectronicName, 7) } },
            { Projector, new[] { Efficiency40(), Performance(), GlassQuality() } },
            {
                Dna, new[]
                {
                    Efficiency40(),
                    Performance(step: 10),
                    new Track(Effect.Quality, "common_chemical", "item_common_chemical_name", 20, 2),
                }
            },
            { Alarm, new[] { Performance(40, 1) } },
            {
                Recharger, new[]
                {
                    new Track(Effect.Storage, Recharger, "item_recharger_name", 3, 2),
                    new Track(Effect.Charging, PowerBloc, "item_powerblock_name", 3, 2,
                        () => RechargerCreatedStorageRestorePatch.ChargingAvailable),
                }
            },
            {
                PowerBloc, new[]
                {
                    new Track(Effect.Output, fullChargeValue: true,
                        new TrackTier("energy_credit", "item_energy_credit_name", 2, 1),
                        new TrackTier("energy_credit_ext", "item_energy_credit_ext_name", 2, 1),
                        new TrackTier("energy_credit_breeder", "item_energy_credit_breeder_name", 1, 4)),
                }
            },
            {
                AgeWell, new[] { new Track(Effect.Cycles, AgeWell, "item_age_well_name", 3, 1) }
            },
            {
                Ras, new[]
                {
                    new Track(Effect.FilterWear, fullChargeValue: false,
                        new TrackTier(WaterPurifier, "item_water_purifier_name", 4, 25),
                        new TrackTier(Ras, "item_ras_name", 1, 25)),
                }
            },
            { AutoButcher, new[] { new Track(Effect.Storage, Ingot, IngotName, 2) } },
            { FeedDispenser, new[] { new Track(Effect.Storage, Ingot, IngotName, 8) } },
            { AmmoPress, new[] { new Track(Effect.Storage, Ingot, IngotName, 8) } },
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
                    Performance(),
                    new Track(Effect.Quality, "gun_part", "item_gun_part_name", 25, 4),
                }
            },
            {
                Recycler, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, MaxRows - RecyclerBaseRows),
                    Efficiency40(),
                    Performance(8, 25),
                    GlassQuality(),
                }
            },
            {
                Deconstructor, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 8),
                    Efficiency40(),
                    Performance(),
                    new Track(Effect.Quality, "module_extractor", "item_module_extractor_name", 20, 10),
                }
            },
            {
                // The game counts Performance and Quality at half on this machine.
                Hydroponic, new[]
                {
                    new Track(Effect.Storage, Ingot, IngotName, 6),
                    Efficiency40(),
                    Performance(step: 10),
                    new Track(Effect.Quality, "common_chemical", "item_common_chemical_name", 40, 5),
                }
            },
            {
                // Quality produces Pure Water at 150%.
                MoistureFarm, new[]
                {
                    Efficiency40(),
                    Performance(),
                    new Track(Effect.Quality, WaterFilter, WaterFilterName, 150, 1),
                }
            },
            {
                // Quality produces only pure water at 200%.
                WaterPurifier, new[]
                {
                    Efficiency40(),
                    Performance(),
                    new Track(Effect.Quality, WaterFilter, WaterFilterName, 200, 1),
                }
            },
            {
                Evaporator, new[]
                {
                    Efficiency40(),
                    Performance(),
                }
            },
            {
                // The game does not use Quality on the Desequencer.
                Desequencer, new[]
                {
                    new Track(Effect.Efficiency, PowerBloc, "item_powerblock_name", 8, 25),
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
