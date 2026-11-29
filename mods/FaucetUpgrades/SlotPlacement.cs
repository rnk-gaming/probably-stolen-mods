using System;

namespace FaucetUpgrades
{
    internal static partial class GameAccess
    {
        internal static bool Place(SlotPort port)
        {
            if (!PlayerStore.HasInstance)
                return false;
            var item = port.Read();
            if (item == null)
                return false;
            var shop = EmporiumEntry.Instance;
            if (ReferenceEquals(shop, null))
                return false;
            // TryAcceptAll retains an unplaced remainder; EmporiumTryAdd destroys it.
            var previous = SlotProtection.Releasing;
            SlotProtection.Releasing = item;
            try
            {
                if (shop.invElement != null)
                    GraphUtils.TryAcceptAll(shop.invElement, item, -1);
                // Try the counter only while the same item remains in its slot.
                if (ReferenceEquals(item.parentInventory, port.Inventory) && shop.backInvinvElement != null)
                    GraphUtils.TryAcceptAll(shop.backInvinvElement, item, -1);
                bool moved = !ReferenceEquals(item.parentInventory, port.Inventory);
                if (item.unitCount == 0 && item.parentInventory == null)
                    item.Destroy();
                return moved;
            }
            finally
            {
                SlotProtection.Releasing = previous;
            }
        }
    }
}
