using System;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal bool AcceptsEquipment(GameItem item)
        {
            foreach (var port in Archive.Ports.Values)
                if (!SlotPolicy.IsContainer(port.Key) && port.Read() == null && port.CanAdd?.Invoke(item) == true)
                    return true;
            return false;
        }

        private SlotPort Slot(string key, int width, int height, string itemId)
        {
            // Explicit dimensions cap acceptance; the game's default slot grows to any tank's shape.
            var slot = SlotPolicy.IsContainer(key) ? new GameSlotInventory() : new GameSlotInventory(width, height);
            slot.SetMachineryStyle();
            slot.maxSlotAmountItemFunc = (item, inventory, marker) => 1;
            // Use the game's item definition rather than assuming a sprite sheet.
            GameAccess.SlotPicture(slot, itemId);
            var port = new SlotPort(key)
            {
                Inventory = slot,
                Intake = SlotLayout.IsFilter(key) ? null : new MachineryIntake(slot),
                Read = () => slot.childItem
            };
            Archive.Ports.Add(key, port);
            if (port.Intake != null)
                port.Reattach = () => port.Intake.Attach(slot);
            port.CanAdd = item => CanAdd(port, item);
            slot.mayInventoryAddItemFunc = (item, inventory) => port.CanAdd(item);
            slot.mayInventoryRemoveItemFunc = (item, inventory) => !port.AttachmentFailed && CanRemove();
            // Decode fires these too. Do not encode or re-parent during UncheckedAccept's callback.
            slot.onSlotAddItemEndFunc += (item, inventory, marker) =>
            {
                FaucetRuntime.Guard("protecting faucet container contents", item, SlotProtection.GuardContents);
                Changed();
            };
            slot.onSlotRemoveItemEndFunc += (item, inventory, marker) =>
            {
                Archive.Forget(key);
                if (key == "prefilter")
                    prefilterCarry = 0;
                filterCarries.Remove(key);
                Changed();
            };
            return port;
        }

        private bool CanAdd(SlotPort port, GameItem item)
        {
            try
            {
                string key = port.Key;
                // The closed tap still accepts equipment; hidden stages and undrawn grid cells refuse it.
                if (!Ready || port.AttachmentFailed || !fetching && (Window == null
                    || port.Panel == null || port.Panel.isHidden || !port.Drawn)
                    || !SlotLayout.Open(key, Record.State.Level)
                    || Archive.Restoring || mutating && !fetching || Archive.Failed.Contains(key))
                    return false;
                if (Record.State?.Slots.TryGetValue(key, out var saved) == true && (!saved.Probed || saved.Blocked))
                    return false;
                if (item?.unitCount > 1 && !FaucetShapes.SplitFits())
                    return false;
                return SlotPolicy.AcceptDrop(key, item?.identifier, item?.unitCount ?? 0, GameAccess.Describe(item),
                    Ready, fetching || Window != null,
                    fetching || port.Panel != null && !port.Panel.isHidden);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("faucet slot admission", error);
                return false;
            }
        }

        private bool CanRemove()
        {
            try
            {
                return FaucetRuntime.Running && ReferenceEquals(FaucetRuntime.Current, this)
                    && ReferenceEquals(Token, FaucetRuntime.Token);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("faucet slot removal", error);
                return true;
            }
        }

        private void Changed()
        {
            if (!Archive.Restoring && !mutating)
                FaucetRuntime.Guard("faucet slot change", Refresh);
        }
    }
}
