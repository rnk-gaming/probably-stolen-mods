using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal static partial class Rules
    {
        private static Treatment Calculate(Dictionary<string, long> added, Equipment equipment, long total)
        {
            var result = new Treatment
            {
                Output = new Dictionary<string, long>(added, StringComparer.Ordinal),
                Tanks = CopyTanks(equipment),
                PrefilterCarry = equipment.Prefilter?.WearCarry ?? 0
            };
            var level = Levels.At(equipment.Level);
            decimal factor = Factor(equipment.Level), litres = total / (decimal)Litre;
            decimal preCoverage = ApplyPrefilter(result, equipment, litres, factor);
            ApplyFilters(result, equipment, level, litres, factor, preCoverage);
            result.RegenerantCarry = equipment.RegenerantCarry;
            result.ChlorineCarry = equipment.ChlorineCarry;
            ApplySoftener(result, equipment, level, litres, factor);
            if (level.UV && equipment.UV)
                Remove(result, equipment, "microbe", Amount(result.Output, "microbe"));
            ApplyDosing(result, equipment, level, litres, factor);
            return result;
        }

        private static decimal ApplyPrefilter(Treatment result, Equipment equipment, decimal litres, decimal factor)
        {
            decimal preCoverage = 0;
            if (Wearing(equipment.Prefilter) && equipment.Prefilter.Id == "kotton_fabric")
            {
                decimal cost = litres * 4 * factor;
                if (Amount(result.Output, "physical_contaminant") > 0
                    && Total(result.Tanks["sludge"]) <= Capacity(equipment, "sludge"))
                {
                    decimal available = equipment.Prefilter.Durability - equipment.Prefilter.WearCarry;
                    preCoverage = Math.Min(1, available / cost);
                    Remove(result, equipment, "physical_contaminant",
                        Amount(result.Output, "physical_contaminant") * .5m * preCoverage);
                    result.PrefilterWear = Math.Min(available, cost);
                    decimal charged = equipment.Prefilter.WearCarry + result.PrefilterWear;
                    result.PrefilterUnits = (long)decimal.Floor(charged);
                    result.PrefilterCarry = charged - result.PrefilterUnits;
                }
            }
            return preCoverage;
        }

        private static void ApplyFilters(Treatment result, Equipment equipment, Level level,
            decimal litres, decimal factor, decimal preCoverage)
        {
            // Filters treat successive portions of the post-strainer mix, rather than re-filtering the same flow.
            var afterPre = new Dictionary<string, long>(result.Output, StringComparer.Ordinal);
            decimal position = 0;
            for (int i = 0; i < Math.Min(level.FilterSlots, equipment.Filters.Count) && position < 1; i++)
            {
                Filter filter = equipment.Filters[i];
                if (!Wearing(filter))
                    continue;
                bool effective = false;
                foreach (var part in afterPre)
                {
                    string tank = Destination(part.Key);
                    if (part.Value > 0 && Catches(filter, part.Key) && (tank == null || (tank == "sludge"
                        ? Total(result.Tanks[tank]) <= Capacity(equipment, tank)
                        : !TankRules.Full(Total(result.Tanks[tank]), Capacity(equipment, tank)))))
                        effective = true;
                }
                // A live filter that cannot catch anything stays first, preventing a spare from taking over.
                if (!effective)
                    break;
                ApplyFilter(result, equipment, afterPre, i, litres * 2.5m * factor, preCoverage, ref position);
            }
        }

        private static void ApplyFilter(Treatment result, Equipment equipment, Dictionary<string, long> afterPre,
            int index, decimal unitCost, decimal preCoverage, ref decimal position)
        {
            Filter filter = equipment.Filters[index];
            decimal available = filter.Durability - filter.WearCarry;
            decimal left = available, start = position;
            decimal protectedPart = Math.Max(0, preCoverage - position);
            decimal cover = Math.Min(protectedPart, left / (unitCost * .8m));
            decimal cost = Math.Min(left, cover * unitCost * .8m);
            position += cover;
            left -= cost;
            cover = Math.Min(1 - position, left / unitCost);
            position += cover;
            cost += cover * unitCost;
            foreach (var part in afterPre)
                if (Catches(filter, part.Key))
                    Remove(result, equipment, part.Key,
                        part.Value * (part.Key == "mineral" ? .6m : .9m) * (position - start));
            // A sub-microlitre catch still pays for its flow before handing over to a spare.
            result.FilterWear[index] = Math.Min(available, position < 1 ? available : cost);
            decimal charged = filter.WearCarry + result.FilterWear[index];
            result.FilterUnits[index] = (long)decimal.Floor(charged);
            result.FilterCarry[index] = charged - result.FilterUnits[index];
        }

        private static void ApplySoftener(
            Treatment result, Equipment equipment, Level level, decimal litres, decimal factor)
        {
            if (level.Softener && equipment.Regenerant + equipment.RegenerantCarry > 0)
            {
                bool effective = Amount(result.Output, "mineral") > 0
                    && !TankRules.Full(Total(result.Tanks["mineral"]), Capacity(equipment, "mineral"))
                    || Amount(result.Output, "heavy_metal") > 0
                    && !TankRules.Full(Total(result.Tanks["heavy_metal"]), Capacity(equipment, "heavy_metal"));
                if (effective)
                {
                    decimal cost = litres * 5000 * factor;
                    decimal demand = Math.Min(cost, equipment.Regenerant + equipment.RegenerantCarry);
                    decimal coverage = demand / cost;
                    Remove(result, equipment, "mineral", Amount(result.Output, "mineral") * .9m * coverage);
                    Remove(result, equipment, "heavy_metal", Amount(result.Output, "heavy_metal") * .9m * coverage);
                    result.RegenerantUsed = Math.Min(equipment.Regenerant,
                        (long)decimal.Ceiling(Math.Max(0, demand - equipment.RegenerantCarry)));
                    result.RegenerantCarry = equipment.RegenerantCarry + result.RegenerantUsed - demand;
                }
            }
        }

        private static void ApplyDosing(
            Treatment result, Equipment equipment, Level level, decimal litres, decimal factor)
        {
            if (level.Dosing && equipment.Chlorine + equipment.ChlorineCarry > 0
                && Amount(result.Output, "chemical_contaminant") > 0)
            {
                decimal cost = litres * 5000 * factor;
                decimal demand = Math.Min(cost, equipment.Chlorine + equipment.ChlorineCarry);
                Remove(result, equipment, "chemical_contaminant",
                    Amount(result.Output, "chemical_contaminant") * level.ChemicalShare * (demand / cost));
                result.ChlorineUsed = Math.Min(equipment.Chlorine,
                    (long)decimal.Ceiling(Math.Max(0, demand - equipment.ChlorineCarry)));
                result.ChlorineCarry = equipment.ChlorineCarry + result.ChlorineUsed - demand;
            }
        }
    }
}
