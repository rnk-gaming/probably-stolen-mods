using System;
using System.Collections.Generic;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal static Action<SlotPort> DiscardSpent = port =>
        {
            var item = port.Read();
            port.Inventory.Expel(item);
            item.Destroy();
        };

        private void FinishFilters(List<WearSnapshot> changes)
        {
            // Removal is after the treatment transaction. A callback fault cannot roll back a discarded item.
            foreach (var change in changes)
                if (GameAccess.Read(change.Item, "DURABILITY_TAG") == 0)
                    FaucetRuntime.Guard("handling spent faucet filter " + change.Key, () =>
                    {
                        var port = Archive.Ports[change.Key];
                        if (!ReferenceEquals(port.Read(), change.Item))
                            return;
                        if (change.Item.identifier != "water_filter_adv")
                        {
                            DiscardSpent(port);
                            if (port.Read() != null)
                                throw new InvalidOperationException("The spent filter still occupies its slot.");
                            Record.State.Slots.Remove(change.Key);
                            Archive.Forget(change.Key);
                            filterCarries.Remove(change.Key);
                            if (change.Key == "prefilter")
                                prefilterCarry = 0;
                        }
                        string destination = change.Key;
                        if (SlotLayout.IsFilter(change.Key))
                            foreach (var slot in SlotLayout.All)
                                if (SlotLayout.IsFilter(slot.Key) && SlotLayout.Open(slot.Key, Record.State.Level)
                                    && Archive.Ports.TryGetValue(slot.Key, out var free) && free.Read() == null)
                                {
                                    destination = slot.Key;
                                    break;
                                }
                        FetchFilter(destination, change.Item.identifier, true);
                    });
        }
    }
}
