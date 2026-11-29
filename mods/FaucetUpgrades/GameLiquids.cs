using System;
using System.Collections.Generic;
using System.Linq;

namespace FaucetUpgrades
{
    internal static partial class GameAccess
    {
        internal static Func<GameItem, Dictionary<string, long>> Liquids = ReadLiquids;
        internal static Action<GameItem, Dictionary<string, long>> SetLiquids = WriteLiquids;
        internal static Action<GameItem> RefreshLiquid = item => WaterFeatureHelper.InitWaterFeature(item, false);

        private static Dictionary<string, long> ReadLiquids(GameItem item)
        {
            // A mutable container needs a fresh snapshot across game callbacks, rather than a cache by identity.
            var amounts = new Dictionary<string, long>(Liquid.Liquids.Count, StringComparer.Ordinal);
            foreach (var liquid in Liquid.Liquids)
                amounts.Add(liquid.identifier, Read(item, liquid.currentPart));
            return amounts;
        }

        private static void WriteLiquids(GameItem item, Dictionary<string, long> amounts)
        {
            // Validate the complete write set before changing the first tag.
            var writes = new List<KeyValuePair<string, int>>(Liquid.Liquids.Count);
            foreach (var liquid in Liquid.Liquids)
                writes.Add(new KeyValuePair<string, int>(liquid.currentPart,
                    checked((int)Rules.Amount(amounts, liquid.identifier))));
            if (amounts.Any(p => p.Value < 0 || !Liquid.LiquidDict.ContainsKey(p.Key)))
                throw new InvalidOperationException("Unknown or negative liquid in plan.");
            foreach (var entry in writes)
                Write(item, entry.Key, entry.Value);
        }

        internal static void SetContents(GameItem item, Dictionary<string, long> amounts)
        {
            SetLiquids(item, amounts);
            RefreshLiquid(item);
        }
    }
}
