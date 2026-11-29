using System;
using System.Linq;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal static Action<GameItem> EndCycle = item =>
            item.onCycleEndSlotItemFunc?.Invoke(item, item.parentInventory, item.GetIncompleteSlotInInventory());

        private void RenewSlots()
        {
            if (!Ready || !FaucetShapes.NightFits())
                return;
            foreach (var port in Archive.Ports.Values.ToArray())
            {
                var item = port.Read();
                if (item == null)
                    continue;
                FaucetRuntime.Guard("night callback in faucet slot " + port.Key, () =>
                {
                    // Re-add missing durability features before an item's own renewal changes its tags.
                    GameAccess.RestoreFeatures(item);
                    EndCycle(item);
                });
            }
        }
    }
}
