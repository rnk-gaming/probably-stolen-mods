using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal static partial class Rules
    {
        internal const long Litre = 1000000;
        internal const int Cap = 9899;
        private static readonly string[] wasteTanks = { "sludge", "mineral", "heavy_metal" };

        internal static decimal Factor(int level)
        {
            if (level < 1)
                throw new ArgumentOutOfRangeException(nameof(level));
            decimal above = .65m;
            // Decimal cannot represent the infinite tail; retain its smallest positive representable value.
            for (int i = 1; i < level; i++)
            {
                decimal next = Math.Max(.0000000000000000000000000001m, above * .8m);
                if (next >= above)
                    break;
                above = next;
            }
            return .35m + above;
        }

        internal static int FilterSlots(int level) => Levels.At(level).FilterSlots;
        internal static long TankCapacity(int steps, bool storage) =>
            Litre * (storage ? 1 + Math.Max(0, Math.Min(9, steps)) : 1);

        internal static decimal Renew(Filter filter, bool nightPassed)
        {
            if (filter == null)
                return 0;
            return nightPassed && filter.Id == "water_filter_adv"
                ? Math.Max(filter.Durability, Math.Min(filter.Maximum, Math.Max(0, filter.Durability) + 50))
                : filter.Durability;
        }

        internal static long Amount(Dictionary<string, long> amounts, string liquid) =>
            amounts.TryGetValue(liquid, out long n) ? n : 0;

        internal static long Total(Dictionary<string, long> amounts)
        {
            long sum = 0;
            foreach (var pair in amounts)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value < 0)
                    throw new ArgumentException("Invalid liquid amount.");
                sum = checked(sum + pair.Value);
            }
            return sum;
        }

        internal static long Whole(decimal amount) => checked((long)decimal.Floor(amount));
        internal static int Size(int size) => size <= 0 || size > 200 ? 22 : size;
        internal static bool Wearing(Filter filter) => filter != null && filter.WaterFilter && filter.Id != "uv_filter"
            && filter.Id != "portable_water_purifier" && filter.Maximum > 0 && filter.Durability > 0
            && filter.WearCarry >= 0 && filter.WearCarry < 1 && filter.Durability > filter.WearCarry;

        internal static bool Catches(Filter filter, string liquid)
        {
            if (!Wearing(filter))
                return false;
            int particle = liquid == "organic_waste" ? 40 : liquid == "physical_contaminant" ? 100
                : liquid == "mineral" ? 30 : liquid == "microplastic" ? 25 : -1;
            return particle >= Size(filter.Size);
        }

        private static Dictionary<string, Dictionary<string, long>> CopyTanks(Equipment equipment)
        {
            var result = new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
            foreach (var tank in equipment.Tanks)
            {
                Total(tank.Value);
                result.Add(tank.Key, new Dictionary<string, long>(tank.Value, StringComparer.Ordinal));
            }
            foreach (string name in wasteTanks)
                if (!result.ContainsKey(name))
                    result.Add(name, new Dictionary<string, long>(StringComparer.Ordinal));
            return result;
        }

        private static long Capacity(Equipment equipment, string tank) =>
            TankCapacity(equipment.TankSteps.TryGetValue(tank, out int steps) ? steps : 0, equipment.StorageUpgrades);
        private static string Destination(string liquid) => liquid == "mineral" ? "mineral"
            : liquid == "heavy_metal" ? "heavy_metal"
            : liquid == "organic_waste" || liquid == "physical_contaminant" || liquid == "microplastic"
                ? "sludge" : null;

        private static long Remove(Treatment result, Equipment equipment, string liquid, decimal proposed)
        {
            long take = Whole(Math.Min(Amount(result.Output, liquid), Math.Max(0, proposed)));
            string tank = Destination(liquid);
            if (tank != null)
            {
                long held = Total(result.Tanks[tank]), capacity = Capacity(equipment, tank);
                if (tank == "sludge" && held > capacity)
                    return 0;
                if (tank != "sludge")
                    take = Math.Min(take, TankRules.Full(held, capacity) ? 0 : capacity - held);
            }
            if (take == 0)
                return 0;
            result.Output[liquid] = Amount(result.Output, liquid) - take;
            result.Output["water"] = checked(Amount(result.Output, "water") + take);
            result.Removed[liquid] = checked(Amount(result.Removed, liquid) + take);
            result.WaterMade = checked(result.WaterMade + take);
            if (tank != null)
                CreditWaste(result, equipment, liquid, tank, take);
            return take;
        }

        private static void CreditWaste(Treatment result, Equipment equipment, string liquid, string tank, long take)
        {
            var contents = result.Tanks[tank];
            contents[liquid] = checked(Amount(contents, liquid) + take);
            if (tank == "sludge" && Total(contents) >= Capacity(equipment, tank))
            {
                // Complete fills drain automatically; retain the next partial fill without subtracting water twice.
                long held = Total(contents), capacity = Capacity(equipment, tank);
                long drain = held / capacity * capacity;
                result.SludgeDrained = checked(result.SludgeDrained + drain);
                result.Tanks[tank] = TankRules.Subtract(contents, TankRules.Portion(contents, drain));
            }
        }

        internal static Treatment Treat(Dictionary<string, long> added, Equipment equipment)
        {
            var unchanged = new Treatment();
            try
            {
                unchanged.Output = new Dictionary<string, long>(added, StringComparer.Ordinal);
                long total = Total(added);
                if (equipment == null || equipment.Level < 1 || equipment.Regenerant < 0 || equipment.Chlorine < 0)
                    throw new ArgumentException("Invalid equipment.");
                if (equipment.RegenerantCarry < 0 || equipment.RegenerantCarry >= 1
                    || equipment.ChlorineCarry < 0 || equipment.ChlorineCarry >= 1)
                    throw new ArgumentException("Invalid supply carry.");
                unchanged.RegenerantCarry = equipment.RegenerantCarry;
                unchanged.ChlorineCarry = equipment.ChlorineCarry;
                unchanged.PrefilterCarry = equipment.Prefilter?.WearCarry ?? 0;
                unchanged.Tanks = CopyTanks(equipment);
                unchanged.Valid = true;
                if (total == 0 || Amount(added, "water") * (decimal)10000 >= total * (decimal)Cap)
                    return unchanged;
                Treatment full = Calculate(added, equipment, total);
                long allowance = (long)decimal.Floor(total * (decimal)Cap / 10000) - Amount(added, "water");
                if (full.WaterMade > allowance)
                    ApplyCap(full, added, equipment, allowance);
                return Verify(full, added, total);
            }
            catch (Exception error)
            {
                unchanged.Valid = false;
                unchanged.Fault = error.GetType().Name + ": " + error.Message;
                return unchanged;
            }
        }

        private static void ApplyCap(
            Treatment full, Dictionary<string, long> added, Equipment equipment, long allowance)
        {
            // Apportion the permitted removal once. Re-flooring stages would penalise better equipment.
            var kept = TankRules.Portion(full.Removed, allowance);
            full.Output = new Dictionary<string, long>(added, StringComparer.Ordinal);
            full.Tanks = CopyTanks(equipment);
            full.Removed.Clear();
            full.WaterMade = full.SludgeDrained = 0;
            foreach (var part in kept)
                Remove(full, equipment, part.Key, part.Value);
        }

        private static bool WithinCap(Treatment result, long total) =>
            Amount(result.Output, "water") * (decimal)10000 <= total * (decimal)Cap;

        private static Treatment Verify(Treatment result, Dictionary<string, long> added, long total)
        {
            if (Total(result.Output) != total || !WithinCap(result, total)
                || Amount(result.Output, "water") < Amount(added, "water") || Total(result.Removed) != result.WaterMade)
                throw new InvalidOperationException("Treatment invariant failed.");
            result.Valid = true;
            return result;
        }
    }
}
