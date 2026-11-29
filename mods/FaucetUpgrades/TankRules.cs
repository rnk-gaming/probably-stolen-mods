using System;
using System.Collections.Generic;
using System.Numerics;

namespace FaucetUpgrades
{
    internal sealed class Container
    {
        internal bool Owned = true, LiquidContainer = true, Flagged, HoldsItems, SafeScanner, DrawsFromTarget;
        internal bool WaterFilter;
        internal long Capacity = Rules.Litre;
        internal Dictionary<string, long> Contents = new Dictionary<string, long>();
    }

    internal sealed class TankMove
    {
        internal Dictionary<string, long> Remaining = new Dictionary<string, long>();
        internal Dictionary<string, long> Moved = new Dictionary<string, long>();
        internal long Drained;
    }

    internal static class TankRules
    {
        internal static bool Total(Dictionary<string, long> contents, out long total)
        {
            total = 0;
            try
            {
                total = Rules.Total(contents);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // One microlitre is the smallest possible catch everywhere.
        internal static bool Full(long held, long capacity) => capacity > 0 && held >= capacity;
        internal static bool Contains(string tank, string liquid) => tank == "sludge"
            ? liquid == "organic_waste" || liquid == "physical_contaminant" || liquid == "microplastic"
            : tank == "mineral" && liquid == "mineral";

        internal static bool Accepts(string tank, Container container)
        {
            if (container == null || !container.Owned || !container.LiquidContainer || container.Flagged
                || container.HoldsItems && !container.SafeScanner || container.DrawsFromTarget
                || tank != "sludge" && tank != "mineral" || container.Capacity <= 0)
                return false;
            if (!Total(container.Contents, out long held) || Full(held, container.Capacity))
                return false;
            foreach (var liquid in container.Contents)
                if (liquid.Value > 0 && !Contains(tank, liquid.Key))
                    return false;
            return true;
        }

        // Floor proportional parts, then give remaining microlitres to the largest remainders,
        // with ordinal ties. Transferring waste must conserve every microlitre.
        internal static Dictionary<string, long> Portion(Dictionary<string, long> contents, long amount)
        {
            if (!Total(contents, out long total))
                return new Dictionary<string, long>(StringComparer.Ordinal);
            amount = Math.Max(0, Math.Min(total, amount));
            var result = new Dictionary<string, long>(StringComparer.Ordinal);
            if (total == 0 || amount == 0)
                return result;
            var keys = new List<string>(contents.Keys);
            keys.Sort(StringComparer.Ordinal);
            var fractions = new Dictionary<string, BigInteger>();
            long used = 0;
            foreach (string key in keys)
            {
                long n = (long)BigInteger.DivRem((BigInteger)contents[key] * amount, total, out var remainder);
                result[key] = n;
                used += n;
                fractions[key] = remainder;
            }
            keys.Sort((a, b) =>
            {
                int compare = fractions[b].CompareTo(fractions[a]);
                return compare == 0 ? StringComparer.Ordinal.Compare(a, b) : compare;
            });
            for (int i = 0; used < amount; i++, used++)
                result[keys[i]]++;
            return result;
        }

        internal static Dictionary<string, long> Subtract(
            Dictionary<string, long> contents, Dictionary<string, long> moved)
        {
            var result = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var part in contents)
            {
                long n = part.Value - Rules.Amount(moved, part.Key);
                if (n > 0)
                    result.Add(part.Key, n);
            }
            return result;
        }

        private static Dictionary<string, long> Copy(Dictionary<string, long> contents) => contents == null
            ? new Dictionary<string, long>() : new Dictionary<string, long>(contents, StringComparer.Ordinal);

        internal static TankMove ToContainer(string tank, Dictionary<string, long> contents, Container container)
        {
            var move = new TankMove { Remaining = Copy(contents) };
            if (!Total(contents, out _))
                return move;
            foreach (var part in contents)
                if (part.Value > 0 && !Contains(tank, part.Key))
                    return move;
            if (!Accepts(tank, container))
                return move;
            move.Moved = Portion(contents, container.Capacity - Rules.Total(container.Contents));
            move.Remaining = Subtract(contents, move.Moved);
            return move;
        }

        internal static TankMove ToDrain(Dictionary<string, long> contents) => Total(contents, out long total)
            ? new TankMove { Drained = total }
            : new TankMove
            {
                Remaining = contents == null
                ? new Dictionary<string, long>() : new Dictionary<string, long>(contents)
            };

        internal static TankMove Pump(string tank, Dictionary<string, long> contents, long capacity,
            Container container, bool on, bool powered, bool mayDrain, int threshold = 100)
        {
            var idle = new TankMove { Remaining = Copy(contents) };
            if (!Total(contents, out long held) || !on || !powered || !Status.WasteWarning(held, capacity, threshold))
                return idle;
            var move = ToContainer(tank, contents, container);
            // A compatible destination retains the remainder; only its absence allows the drain fallback.
            if (mayDrain && !Accepts(tank, container))
            {
                move.Drained = Rules.Total(move.Remaining);
                move.Remaining.Clear();
            }
            return move;
        }
    }
}
