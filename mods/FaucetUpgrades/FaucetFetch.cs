using System;
using System.Collections.Generic;
using System.Linq;

namespace FaucetUpgrades
{
    internal sealed class FaucetStock
    {
        internal GameItem Item;
        internal Stock Facts;
    }

    internal sealed partial class FaucetSession
    {
        internal static Func<IEnumerable<FaucetStock>> ShopStock = FaucetStockAccess.Read;
        internal static Func<SlotPort, GameItem, bool> FetchInto = (port, item) =>
        {
            SlotSplit split = item.unitCount > 1 ? SlotSplit.Begin(item, unit => FetchAccepts(port.Key, unit)) : null;
            if (item.unitCount > 1 && split == null)
                return false;
            GameItem unit = split?.Unit ?? item;
            try
            {
                if (GraphUtils.TryAcceptAll(port.Inventory, unit, 1) != 0)
                    return false;
                return ReferenceEquals(port.Read(), unit);
            }
            finally
            {
                if (split != null && !ReferenceEquals(port.Read(), unit))
                    split.Rollback();
            }
        };
        internal bool FetchUnavailable => Record.State?.Fetch == true && !FaucetStockAccess.Fits();
        private bool fetching;

        internal static bool FetchAccepts(string slot, GameItem item)
        {
            if (item == null || !GameAccess.Owned(item) || GameAccess.Flagged(item) || GameAccess.HasItems(item))
                return false;
            // UV lamps have no wear and are never replaced by the spent-filter path.
            if (slot != "prefilter" && !SlotLayout.IsFilter(slot))
                return false;
            Filter filter = slot == "prefilter" ? GameAccess.Prefilter(item, 0) : GameAccess.Mechanical(item, 0);
            if (item.unitCount > 1)
            {
                // Admission is rechecked on the split unit, including its saved wear, before any move.
                if (!GameAccess.SafeDurability(item))
                    return false;
                filter = new Filter(item.identifier, GameAccess.Read(item, "DURABILITY_TAG"),
                    GameAccess.Read(item, "MAX_DURABILITY_TAG"), Rules.Size(GameAccess.Read(item, "FILTER_SIZE_TAG")))
                { WaterFilter = item.IsTag("WATER_FILTER") };
            }
            if (!Rules.Wearing(filter))
                return false;
            return slot == "prefilter" ? item.identifier == "kotton_fabric"
                : new[] { "organic_waste", "physical_contaminant", "mineral", "microplastic" }
                    .Any(liquid => Rules.Catches(filter, liquid));
        }

        internal bool FetchFilter(string slot, string previous, bool spent)
        {
            if (!Ready || !Record.State.Fetch || FetchUnavailable || !spent
                || !Archive.Ports.TryGetValue(slot, out var port)
                || port.Read() != null || Archive.Failed.Contains(slot) || !SlotLayout.Open(slot, Record.State.Level)
                || Record.State.Slots.TryGetValue(slot, out var saved) && (!saved.Probed || saved.Blocked))
                return false;
            try
            {
                var stock = ShopStock().Where(s => s?.Facts != null && s.Item != null).ToList();
                Stock chosen = Operations.Fetch(stock.Select(s => s.Facts), previous,
                    facts => stock.Any(s => ReferenceEquals(s.Facts, facts) && FetchAccepts(slot, s.Item)));
                var source = stock.FirstOrDefault(s => ReferenceEquals(s.Facts, chosen));
                if (source == null)
                    return false;
                fetching = true;
                return FetchInto(port, source.Item);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("fetching a spare from main storage", error);
                return false;
            }
            finally
            {
                fetching = false;
            }
        }
    }
}
