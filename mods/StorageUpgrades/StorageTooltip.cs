using System;
using StorageUpgrades;

namespace LocalMods
{
    internal static partial class Storage
    {
        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            try
            {
                if (item == null || !Supported(item.identifier))
                    return;
                StorageSize current = Current(item);
                if (!current.Exists)
                    return;
                string detail;
                if (StorageRules.Bays.TryGetValue(item.identifier, out int[] bay))
                {
                    current = BaySize(item, bay, current);
                    StorageSize next = NextBay(item, bay, current);
                    detail = !next.Exists ? TextTable.Get(TextKeys.TooltipLimit)
                        : TextTable.Get(TextKeys.TooltipNextBay, next.Width, next.Height);
                }
                else
                    detail = DescribeJoin(item, current);
                if (!On(item.identifier))
                    detail = TextTable.Get(TextKeys.TooltipDisabled, detail);
                Line(builder, TextTable.Get(TextKeys.TooltipStorage, current.Width, current.Height, detail));
            }
            catch (Exception error) { Fault("storage tooltip", error); }
        }

        private static string DescribeJoin(GameItem item, StorageSize current)
        {
            int multiplier = Multiplier(item);
            int sum = StorageRules.Sum(multiplier, 1, Setting("crate_limit", 6));
            StorageSize basis = Basis(item, current);
            StorageSize next = JoinedSize(item.identifier, basis, sum);
            int limit = StorageRules.Clamp(Setting("crate_limit", 6), 1, 6);
            // A crate with a large factory grid can reach its end before the configured limit.
            int most = item.identifier == "beerCase" ? limit
                : Math.Max(multiplier, StorageRules.MostCrates(basis.Width, basis.Height, limit));
            string detail = TextTable.Get(TextKeys.TooltipCrate, multiplier, most,
                !next.Exists ? TextTable.Get(most < limit ? TextKeys.TooltipLargest : TextKeys.TooltipLimit)
                    : TextTable.Get(item.identifier == "beerCase"
                        ? TextKeys.TooltipNextBeer : TextKeys.TooltipNextCrate));
            if (item.identifier == "beerCase" && multiplier >= 3 && multiplier < 6)
                detail = TextTable.Get(TextKeys.TooltipBeerSecondRow, detail);
            return detail;
        }
    }
}
