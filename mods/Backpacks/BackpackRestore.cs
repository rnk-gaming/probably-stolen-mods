using System;

using LocalMods;

namespace Backpacks
{
    internal static partial class Backpacks
    {
        internal static void Restore(GameItem item)
        {
            try
            {
                if (item == null || !Supported(item.identifier))
                    return;
                BackpackWindowLayout.Track(item.contentWindow?.child as MachineryPanelRow);
                int[] current = Current(item);
                if (current == null)
                    return;
                // What was saved is put back, whatever the table allows today: the table
                // only limits new pages. Four extra pages is the game's own most.
                int tabs = StorageRules.Clamp(Storage.Read(item, TabsTag), 0, 4);
                // The rows are put back even when the pages cannot be, so that a change
                // in the game's tab code cannot leave the first page without its rows.
                try
                {
                    EnsureTabs(item, tabs);
                }
                catch (Exception error)
                {
                    Storage.Fault("restoring backpack tabs", error);
                }
                // The save numbers inventories before attaching their contents.
                // Always rebuild pages, pockets, toolbox, then sizes, from tags.
                try
                {
                    Pockets.Restore(item);
                }
                catch (Exception error)
                {
                    Storage.Fault("restoring backpack slots", error);
                }
                int[] bag = BackpackRules.Bags[item.identifier];
                int rows = StorageRules.Clamp(Storage.Read(item, Storage.RowsTag), 0, StorageRules.Sane - bag[1]);
                int columns = StorageRules.Clamp(Storage.Read(item, Storage.ColumnsTag), 0, StorageRules.Sane - bag[0]);
                int width = Math.Max(current[0], bag[0] + columns), height = Math.Max(current[1], bag[1] + rows);
                foreach (int[] page in Storage.Sizes(item))
                    if (page[0] < width || page[1] < height)
                    {
                        Storage.Resize(item, width, height);
                        break;
                    }
                EmptyBagCarry.Prepare(item);
            }
            catch (Exception error)
            {
                Storage.FaultWithStack("restoring backpacks", error);
            }
        }

        internal static void Attach(GameItem item, string identifier)
        {
            try
            {
                UpgradeView.Attach(item, identifier);
                if (item != null && Supported(identifier))
                {
                    EmptyBagCarry.Prepare(item);
                    if (item.onLoaded != null)
                        foreach (Delegate handler in item.onLoaded.GetInvocationList())
                            if (handler.Equals((Action<GameItem>)Loaded))
                                return;
                    item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)Loaded);
                }
            }
            catch (Exception error)
            {
                Storage.Fault("preparing backpacks", error);
            }
        }

        private static void Loaded(GameItem item)
        {
            Restore(item);
            // onLoaded is after saved children have been attached. The decode
            // restore must never migrate, even when its as-yet empty slots look safe.
            Storage.Guard("moving loaded backpack slots", () =>
            {
                if (item != null && Supported(item.identifier))
                    Pockets.TryMove(item);
            });
        }
    }
}
