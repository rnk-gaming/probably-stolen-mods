using System;
using System.Collections.Generic;
using System.Linq;

namespace FaucetUpgrades
{
    internal static class FaucetStockAccess
    {
        internal static Func<bool> Fits = FaucetShapes.StockFits;
        internal static Func<GameGridInventory> Main = () => EmporiumEntry.Instance?.invElement;
        // Resolve optional game calls only after the shape gate; a missing method must not poison this type.
        internal static Func<GameItem, bool> Owned = item => GeneralHelper.IsItemEffectivelyOwned(item);
        internal static Func<GameItem, bool> Locked = item => GeneralHelper.IsItemLocked(item);
        internal static Func<GameItem, long> Price = item => item.GetCurrentValue();

        internal static IEnumerable<FaucetStock> Read()
        {
            if (!Fits())
                return Array.Empty<FaucetStock>();
            var main = Main();
            if (main == null)
                return Array.Empty<FaucetStock>();
            // Only this graph is stock. Counter, showcase and the other shop inventories are separate roots.
            // The cheap test first: Loose walks an item's contents, and most of the shop is no filter.
            return GraphUtils.FindAllChildrenType<GameItem>(main).Where(item => item != null
                && (item.identifier == "kotton_fabric" || item.IsTag("WATER_FILTER")) && Loose(item))
                .Select(item => new FaucetStock
                {
                    Item = item,
                    Facts = new Stock { Id = item.identifier, Price = Price(item) }
                }).ToList();
        }

        internal static bool Loose(GameItem item) => item != null && item.parentInventory is GameGridInventory
            && SlotProtection.Slot(item) == null && Owned(item) && !Locked(item)
            && !GameAccess.Flagged(item) && !GameAccess.HasItems(item);
    }
}
