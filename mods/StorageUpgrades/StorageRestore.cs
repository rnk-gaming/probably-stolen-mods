using System;
using StorageUpgrades;

namespace LocalMods
{
    internal static partial class Storage
    {
        internal static void Restore(GameItem item)
        {
            try
            { RestoreChecked(item); }
            catch (Exception error) { Fault("restoring storage", error); }
        }

        // Trades need the throwing form to restore a new empty reward if sizing fails.
        internal static void RestoreChecked(GameItem item)
        {
            if (item == null)
                return;
            // Makeshift and Hypertech bays take allowances without becoming upgradeable.
            MachineBayAllowance.Prepare(item, item.identifier);
            if (!Supported(item.identifier))
                return;
            StorageSize current = Current(item);
            if (!current.Exists)
                return;
            StorageSize size;
            if (StorageRules.Bays.TryGetValue(item.identifier, out int[] bay))
            {
                // An untagged bay stays exactly as the game built it.
                if (Read(item, ColumnsTag) <= 0 && Read(item, RowsTag) <= 0)
                    return;
                size = BaySize(item, bay, current);
            }
            else
            {
                int multiplier = Multiplier(item);
                if (multiplier <= 1)
                    return;
                StorageSize basis = Basis(item, current);
                size = JoinedSize(item.identifier, basis, multiplier);
                // A multiplier outside the table keeps its saved dimensions.
                if (!size.Exists)
                    size = basis;
                StorageSize achieved = StorageRules.BayDimensions(basis.Width, basis.Height,
                    Read(item, ColumnsTag), Read(item, RowsTag), default);
                size = size.AtLeast(achieved).AtLeast(current);
            }
            // Corrupt tags cannot request a grid large enough to hang the game.
            int width = Math.Max(current.Width, Math.Min(size.Width, StorageRules.Sane));
            int height = Math.Max(current.Height, Math.Min(size.Height, StorageRules.Sane));
            Resize(item, width, height);
        }

        internal static void Attach(GameItem item, string identifier)
        {
            try
            {
                if (item != null && (Supported(identifier) || MachineBayAllowance.SettingFor(identifier) != null))
                {
                    MachineBayAllowance.Prepare(item, identifier);
                    item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)Restore);
                }
            }
            catch (Exception error) { Fault("preparing storage", error); }
        }
    }
}
