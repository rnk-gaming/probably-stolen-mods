using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using LocalMods;

namespace Backpacks
{
    internal static partial class Pockets
    {
        private static readonly ConditionalWeakTable<GameItem,
            GameSlotInventory> reservedToolboxes = new ConditionalWeakTable<GameItem, GameSlotInventory>();

        // Counts: row, slot panel, side bag slots, toolbox panel, toolbox slots.
        // Layouts 1 and 2's last two values describe the reserved slot in ATTACHED.
        // All window construction is behind replaceable boundaries for the harness.
        internal static Func<GameItem, int[]> Layout = ReadLayout;
        internal static Action<GameItem, int, int> AddAttachedPanel = (item, pockets,
            toolbox) => Row(item).Add(AttachedPanel(item, pockets, Storage.Read(item, LayoutTag)));
        internal static Action<GameItem, int> AddAttachedSlot = (item, index) =>
        {
            var grid = Inner(Row(item).GetPanel(AttachedRole)) as GridPixelElement;
            if (grid == null)
                throw new InvalidOperationException("Attached panel differs");
            GameSlotInventory slot = Slot(item, false);
            // Layout 1 deliberately keeps the three-argument Attach overload:
            // those numbers are minimum sizes; its first-free cells are saved.
            bool attached = PocketRules.PlaceAttached(item.identifier, Storage.Read(item, PocketsTag), index,
                Storage.Read(item, LayoutTag),
                row => grid.Attach(slot, 0, row), cell => PlaceCell(grid, slot, cell));
            if (!attached)
                throw new InvalidOperationException("Side bag slot was not attached");
        };
        internal static Action<GameItem> UpdateToolbox = item =>
        {
            if (reservedToolboxes.TryGetValue(item, out GameSlotInventory slot))
                slot.SetTooltipName(ToolboxName(Storage.Read(item, ToolboxTag)));
        };
        internal static Action<GameItem> AddPocketPanel = item
            => Row(item).Add(MachineHelper.Panel(TextTable.Get(TextKeys.PanelAttached), new GridPixelElement(1, 4,
            false), PocketRole));
        internal static Action<GameItem, int> AddPocketSlot = (item, index) =>
        {
            var grid = Inner(Row(item).GetPanel(PocketRole)) as GridPixelElement;
            if (grid == null || !grid.Attach(Slot(item, false), 0, index))
                throw new InvalidOperationException("Pocket slot was not attached");
        };
        internal static Action<GameItem> AddToolboxPanel = item
            => Row(item).Add(MachineHelper.Panel(TextTable.Get(TextKeys.PanelToolbox), Slot(item, true), ToolboxRole));
        // A slot standing alone in a panel makes the panel several times wider than the
        // slot; inside a grid it takes the slot's own
        // width, as the pocket slots do. The grid is one more inventory level, which
        // changes the numbers a save uses, so toolbox tag value 1 keeps the standalone
        // structure and value 2 uses this grid.
        internal static Action<GameItem> AddToolboxPanelNarrow = item =>
        {
            var grid = new GridPixelElement(1, 1, false);
            if (!grid.Attach(Slot(item, true), 0, 0))
                throw new InvalidOperationException("Toolbox slot was not attached");
            Row(item).Add(MachineHelper.Panel(TextTable.Get(TextKeys.PanelToolbox), grid, ToolboxRole));
        };
        internal static Action<GameItem> Validate = item =>
        {
            MachineryPanelRow row = Row(item);
            // Show ATTACHED (or the legacy side bag panel) left of storage.
            // Display order never changes the held order that saves number.
            var order = new List<int>();
            for (int i = 0; i < row.Panels.Count; i++)
                if (row.Panels[i].role == PocketRole || row.Panels[i].role == AttachedRole)
                    order.Add(i);
            for (int i = 0; i < row.Panels.Count; i++)
                if (row.Panels[i].role != PocketRole && row.Panels[i].role != ToolboxRole
                    && row.Panels[i].role != AttachedRole)
                    order.Add(i);
            for (int i = 0; i < row.Panels.Count; i++)
                if (row.Panels[i].role == ToolboxRole)
                    order.Add(i);
            row.SetColumns(2);
            row.SetDisplayOrder(order.ToArray());
            row.Validate();
            item.contentWindow.Validate();
        };

        // The game's panel helper wraps an inventory or a grid of them in an intake
        // frame, so a panel's content is that frame and ours lies inside it.
        private static PixelElement Inner(MachineryPanel panel) =>
            panel == null ? null : panel.content is MachineryIntake intake ? intake.content : panel.content;

        private static MachineryPanelRow Row(GameItem item)
        {
            var row = item.contentWindow?.child as MachineryPanelRow
                ?? throw new InvalidOperationException("Missing backpack panel row");
            BackpackWindowLayout.Track(row);
            return row;
        }

        private static int SlotCount(GraphNodeStorage root)
        {
            var nodes = PocketRules.Pages(root, node => node.children, node => node is GameItem,
                node => node is GameSlotInventory);
            return nodes.Count;
        }

        private static int[] ReadLayout(GameItem item)
        {
            if (!(item.contentWindow?.child is MachineryPanelRow row))
                return new int[5];
            MachineryPanel attached = row.GetPanel(AttachedRole);
            if (attached != null)
            {
                if (!(Inner(attached) is GridPixelElement grid))
                    throw new InvalidOperationException("Attached panel differs");
                int reserved = PocketRules.Toolbox(item.identifier) ? 1 : 0;
                return new[] { 1, 1, SlotCount(grid) - reserved, reserved, reserved };
            }
            MachineryPanel pocket = row.GetPanel(PocketRole), toolbox = row.GetPanel(ToolboxRole);
            if (pocket != null && !(Inner(pocket) is GridPixelElement))
                throw new InvalidOperationException("Pocket panel differs");
            if (toolbox != null && !(Inner(toolbox) is GameSlotInventory) && !(Inner(toolbox) is GridPixelElement))
                throw new InvalidOperationException("Toolbox panel differs");
            return new[] { 1, pocket == null ? 0 : 1, pocket == null ? 0 : SlotCount((GridPixelElement)Inner(pocket)),
                toolbox == null ? 0 : 1, toolbox == null ? 0 : 1 };
        }

        // Layout 2: the side bags lie in a grid of their own, two wide, and
        // that grid and the toolbox slot lie one under the other in a centred column, so
        // that the toolbox slot is centred under the bags. The nesting determines
        // saved inventory numbers. Changing it requires a distinct layout number
        // and a migration, as for layouts 0 and 1.
        private static GridPixelElement NestedGrid()
        {
            var outer = new GridPixelElement(1, 2, true);
            if (!outer.AttachPos(new GridPixelElement(PocketRules.AttachedColumns, 2, true), 0, 0))
                throw new InvalidOperationException("Side bag grid was not attached");
            return outer;
        }

        private static bool PlaceCell(GridPixelElement outer, GameSlotInventory slot, int cell)
        {
            if (cell == 4)
                return outer.AttachPos(slot, 0, 1);
            return outer.GetElement(0, 0) is GridPixelElement bags && bags.AttachPos(slot, PocketRules.CellColumn(cell),
                PocketRules.CellRow(cell));
        }

        private static MachineryPanel AttachedPanel(GameItem item, int pockets, int layout)
        {
            // Null cells have zero row height and no row padding in the game's
            // grid. Leave them null, with no minimum size or placeholder element.
            // Layout 2 is two wide to keep the window short; see NestedGrid.
            var grid = layout == 2 ? NestedGrid()
                : new GridPixelElement(1, PocketRules.AttachedRows(item.identifier, pockets, layout), false);
            GameSlotInventory reserved = null;
            foreach (int entry in PocketRules.AttachOrder(item.identifier, pockets, 0, layout))
            {
                bool toolbox = entry == -1;
                GameSlotInventory slot = Slot(item, toolbox);
                if (toolbox)
                {
                    reserved = slot;
                    slot.mayInventoryAddItemFunc = (candidate, inventory) => AcceptAttachedToolbox(candidate, item);
                }
                // Keep the first-free overload for layout 1; changing it would
                // renumber inventories in saved games.
                bool attached = PocketRules.PlaceAttached(item.identifier, pockets, entry, layout,
                    row => grid.Attach(slot, 0, row), cell => PlaceCell(grid, slot, cell));
                if (!attached)
                    throw new InvalidOperationException("Attached slot was not attached");
            }
            MachineryPanel panel = MachineHelper.Panel(TextTable.Get(TextKeys.PanelAttached), grid, AttachedRole);
            reservedToolboxes.Remove(item);
            if (reserved != null)
                reservedToolboxes.Add(item, reserved);
            return panel;
        }
    }
}
