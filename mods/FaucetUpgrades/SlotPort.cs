using System;

namespace FaucetUpgrades
{
    internal sealed class SlotPort
    {
        internal readonly string Key;
        internal GameSlotInventory Inventory;
        internal MachineryIntake Intake;
        internal MachineryPanel Panel;
        internal Func<GameItem> Read;
        internal Func<GameItem, bool> CanAdd;
        internal Func<bool> Reattach;
        internal bool Drawn = true;
        internal bool AttachmentFailed;

        internal bool RestoreCell()
        {
            try
            {
                if (!(Reattach?.Invoke() ?? Intake.Attach(Inventory)))
                    throw new InvalidOperationException("The slot could not be reattached; its saved item is kept.");
                AttachmentFailed = false;
                return true;
            }
            catch (Exception error)
            {
                AttachmentFailed = true;
                FaucetMod.Fault("reattaching faucet slot " + Key, error);
                return false;
            }
        }

        internal SlotPort(string key)
        {
            Key = key;
        }
    }
}
