using System;
using System.Collections.Generic;
using LocalMods;

namespace Backpacks
{
    internal static partial class Pockets
    {
        internal static Func<GameItem, bool> SlotsEmpty = EmptySlots;
        // Builds off-row, then replaces panels. The returned action restores the
        // exact original panel order if validation or writing the layout tag fails.
        internal static Func<GameItem, int, int, Action> MovePanels = ReplacePanels;

        private static List<GraphNodeStorage> Slots(GraphNodeStorage root) =>
            PocketRules.Pages(root, node => node.children, node => node is GameItem, node => node is GameSlotInventory);

        private static bool EmptySlots(GameItem item)
        {
            MachineryPanelRow row = Row(item);
            int layout = Storage.Read(item, LayoutTag);
            int expected = PocketRules.ExpectedSlots(item.identifier, Storage.Read(item, PocketsTag), Storage.Read(item,
                ToolboxTag), layout);
            var occupied = new List<bool>();
            foreach (string role in new[] { PocketRole, ToolboxRole, AttachedRole })
            {
                foreach (GraphNodeStorage node in Slots(Inner(row.GetPanel(role)) as GraphNodeStorage))
                {
                    occupied.Add(((GameSlotInventory)node).childItem != null);
                }
            }
            // A missing slot is a damaged rebuild, not an empty backpack.
            return PocketRules.SlotsEmpty(expected, occupied.ToArray());
        }

        private static Action ReplacePanels(GameItem item, int pockets, int toolbox)
        {
            reservedToolboxes.TryGetValue(item, out GameSlotInventory previous);
            void RestoreReference()
            {
                reservedToolboxes.Remove(item);
                if (previous != null)
                    reservedToolboxes.Add(item, previous);
            }
            MachineryPanel replacement = AttachedPanel(item, pockets, 2);
            MachineryPanelRow row = Row(item);
            try
            {
                Action rollback = PocketRules.ReplacePanels(() => row.Panels, panel => panel.role,
                    panel => row.Detach(panel), panel => row.Add(panel), replacement);
                return () =>
                {
                    rollback();
                    RestoreReference();
                };
            }
            catch
            {
                if (!new List<MachineryPanel>(row.Panels).Contains(replacement))
                    RestoreReference();
                try
                {
                    Validate(item);
                }
                catch (Exception error)
                {
                    Storage.Fault("validating restored backpack panels", error);
                }
                throw;
            }
        }

        internal static bool TryMove(GameItem item)
        {
            Action rollback = null;
            int oldLayout = 0;
            try
            {
                oldLayout = Storage.Read(item, LayoutTag);
                int pockets = StorageRules.Clamp(Storage.Read(item, PocketsTag), 0, 4);
                int toolbox = StorageRules.Clamp(Storage.Read(item, ToolboxTag), 0, 2);
                if ((oldLayout != 0 && oldLayout != 1) || (pockets == 0 && toolbox == 0))
                    return false;
                // Do not discard an old slot that today's table cannot represent.
                if (toolbox > 0 && !PocketRules.Toolbox(item.identifier))
                    return false;
                if (!PocketRules.CanMove(oldLayout, pockets, toolbox, SlotsEmpty(item)))
                    return false;
                rollback = MovePanels(item, pockets, toolbox);
                Validate(item);
                Storage.Write(item, LayoutTag, 2);
                Storage.Guard("naming reserved toolbox slot", () => UpdateToolbox(item));
                return true;
            }
            catch (Exception error)
            {
                if (rollback != null)
                {
                    bool restored = false;
                    try
                    {
                        rollback();
                        restored = true;
                    }
                    catch (Exception restoreError)
                    {
                        Storage.Fault("putting backpack panels back", restoreError);
                    }
                    if (restored)
                    {
                        try
                        {
                            Storage.Write(item, LayoutTag, oldLayout);
                        }
                        catch (Exception tagError)
                        {
                            Storage.Fault("putting backpack layout tag back", tagError);
                        }
                    }
                    try
                    {
                        Validate(item);
                    }
                    catch (Exception validateError)
                    {
                        Storage.Fault("validating restored backpack panels", validateError);
                    }
                }
                Storage.Fault("moving backpack attached slots", error);
                return false;
            }
        }
    }
}
