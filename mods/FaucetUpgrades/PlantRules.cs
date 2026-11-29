using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal sealed class Drying
    {
        internal long HeavyMetalUsed, Progress;
        internal int Cakes, Power;
    }

    internal sealed class Stock
    {
        internal string Id;
        internal long Price;
        internal bool Owned = true, Locked, OnCounter, ForSale, InFaucet, Flagged, HoldsItems;
    }

    internal static class Operations
    {
        internal static int PumpDraw(int level, int baseDraw = 4) =>
            (int)Math.Max(2, (long)Math.Max(2, baseDraw) - Math.Max(0, (long)level - 7));

        // A completed night is one atomic job; progress is reserved and partial nights consume nothing.
        internal static Drying Night(int level, bool bought, bool on, bool powered,
            long heavyMetal, int outputRoom, bool nightPassed, int pumpDraw)
        {
            if (level < 5 || !bought || !on || !powered || heavyMetal < 500000 || outputRoom < 1 || !nightPassed)
                return new Drying();
            return new Drying
            {
                HeavyMetalUsed = 500000,
                Cakes = 1,
                Power = (int)((Math.Max(0, (long)pumpDraw) + 1) / 2),
                Progress = 0
            };
        }

        internal static Stock Fetch(IEnumerable<Stock> items, string previous, Func<Stock, bool> accepts)
        {
            Stock found = null;
            foreach (var item in items)
            {
                if (item == null || !item.Owned || item.Locked || item.OnCounter || item.ForSale
                    || item.InFaucet || item.Flagged || item.HoldsItems || !accepts(item))
                    continue;
                bool same = item.Id == previous, oldSame = found != null && found.Id == previous;
                if (found == null || same && !oldSame || same == oldSame && item.Price < found.Price)
                    found = item;
            }
            return found;
        }

        internal static bool CanFetchFilter(bool fetch, bool spent, int freeSlots) => fetch && spent && freeSlots > 0;
        internal static bool CanFetchSupply(bool fetch, long held, bool slotEmpty) =>
            fetch && held >= 0 && held < Rules.Litre && slotEmpty;
        internal static long NightFill(long freeCapacity, bool on, bool powered) =>
            on && powered ? Math.Max(0, Math.Min(20 * Rules.Litre, freeCapacity)) : 0;
        internal static long NightExport(long requested, bool on, bool powered) =>
            on && powered ? Math.Max(0, Math.Min(30 * Rules.Litre, requested)) : 0;
        internal static bool Controls(bool bought, bool on, bool powered) => bought && on && powered;

        internal static bool SludgeOnly(Dictionary<string, long> contents)
        {
            bool any = false;
            foreach (var part in contents)
            {
                if (part.Value <= 0)
                    continue;
                any = true;
                if (!TankRules.Contains("sludge", part.Key))
                    return false;
            }
            return any;
        }
    }
}
