using System;
using System.Collections.Generic;

namespace StationEconomyCompat
{
    // These engine boundaries are replaced by the offline harness.
    internal sealed class EventItemAccess
    {
        internal Func<GameItem, int> Count = item => item.unitCount;
        internal Func<GameItem, double> Value = item => item.GetNegociatedValue();
        internal Func<GameItem, string> Name = item => item.name;
        internal Func<GameItem, bool> Owned = item => GeneralHelper.IsItemOwned(item);
        internal Func<GameItem, bool> InInventory = item => item.parentInventory != null;
        internal Func<GameItem, int, GameItem> Split = (item, amount) => item.GetSplitItem(amount);
        internal Action<GameItem> Destroy = item => item.Destroy();
        internal Func<Func<GameItem, bool>, List<GameItem>[]> Search = Find;

        private static List<GameItem>[] Find(Func<GameItem, bool> pick)
        {
            EmporiumEntry shop = EmporiumEntry.Instance;
            if (shop == null)
                return null;
            return FindInventories(index => GraphUtils.FindAllChildrenType(index switch
            {
                0 => shop.frontInvinvElement,
                1 => shop.invElement,
                _ => shop.backInvinvElement
            }, pick));
        }

        private static List<GameItem>[] FindInventories(Func<int, List<GameItem>> find)
        {
            var inventories = new List<GameItem>[3];
            Exception firstFault = null;
            int failed = 0;
            for (int index = 0; index < inventories.Length; index++)
            {
                try
                {
                    inventories[index] = find(index) ?? new List<GameItem>();
                }
                catch (Exception error)
                {
                    firstFault ??= error;
                    failed++;
                    inventories[index] = new List<GameItem>();
                }
            }
            if (firstFault != null)
                Bridge.EventFault("searching shop inventories for event goods", firstFault);
            return failed == inventories.Length ? null : inventories;
        }
    }
}
