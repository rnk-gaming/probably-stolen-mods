using System;
using StorageUpgrades;

namespace LocalMods
{
    internal static partial class Storage
    {
        internal static bool Restore(GameItem item)
        {
            try
            { return RestoreChecked(item); }
            catch (Exception error)
            {
                Fault("restoring storage", error);
                return false;
            }
        }

        // Trades need the throwing form to restore a new empty reward if sizing fails.
        internal static bool RestoreChecked(GameItem item)
        {
            if (item == null)
                return false;
            // Makeshift and Hypertech bays take allowances without becoming upgradeable.
            MachineBayAllowance.Prepare(item, item.identifier);
            if (!Supported(item.identifier))
                return false;
            int[][] pages = Sizes(item);
            StorageSize current = Current(pages);
            if (!current.Exists)
                return false;
            StorageSize size;
            if (StorageRules.Bays.TryGetValue(item.identifier, out int[] bay))
            {
                // An untagged bay stays exactly as the game built it.
                if (Read(item, ColumnsTag) <= 0 && Read(item, RowsTag) <= 0)
                    return false;
                size = BaySize(item, bay, current);
            }
            else
            {
                int multiplier = Multiplier(item);
                if (multiplier <= 1)
                    return false;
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
            foreach (int[] page in pages)
                if (page[0] != width || page[1] != height)
                {
                    Resize(item, width, height);
                    return true;
                }
            return false;
        }

        internal static void Attach(GameItem item, string identifier)
        {
            try
            {
                if (item != null && (Supported(identifier) || MachineBayAllowance.SettingFor(identifier) != null))
                {
                    MachineBayAllowance.Prepare(item, identifier);
                    item.onLoaded += loaded => Restore(loaded);
                }
            }
            catch (Exception error) { Fault("preparing storage", error); }
        }
    }
}
