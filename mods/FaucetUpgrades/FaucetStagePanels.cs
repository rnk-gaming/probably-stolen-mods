using System;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private MachineryText mineralText;
        private MachineryButton mineralDrain, mineralTransfer;
        private MachineryPanel filtersPanel;
        private GridPixelElement filterGrid;
        private int drawnFilters = -1;
        internal static Func<GridPixelElement, GameSlotInventory, int, bool> PlaceFilter =
            ReplaceFilterCell;
        internal static Action<SlotPort> RedrawSlot = port =>
        {
            port.Inventory.Validate();
            port.Read()?.Validate();
        };

        private static bool ReplaceFilterCell(GridPixelElement grid, GameSlotInventory slot, int column)
        {
            var previous = grid.GetElement(column, 0);
            if (previous != null && !grid.Detach(previous))
                return false;
            return grid.AttachPos(slot, column, 0);
        }

        private void BuildStagePanels()
        {
            foreach (var definition in SlotLayout.All)
            {
                if (definition.Level == 1)
                    continue;
                var port = Slot(definition.Key, definition.Width, definition.Height, definition.Picture);
                if (SlotLayout.IsFilter(definition.Key))
                    continue;
                PixelElement body = port.Intake;
                if (definition.Key == "mineral_container")
                {
                    mineralText = new MachineryText("");
                    mineralDrain = Button(TextKeys.ButtonToDrain, () => DrainTank("mineral"), 72);
                    mineralTransfer = Button(TextKeys.ButtonToContainer, () => TransferTank("mineral"), 96);
                    body = MachineryStack.Vertical(port.Intake, mineralText, mineralDrain, mineralTransfer);
                }
                port.Panel = new MachineryPanel(TextTable.Get(definition.Name), body, definition.Key);
                port.Panel.SetHidden(Record.State == null || Record.State.Level < definition.Level);
            }
            RefreshFilterPanel();
        }

        private void RefreshFilterPanel()
        {
            int count = Rules.FilterSlots(Record.State?.Level ?? 1);
            // A readable or blocked saved slot above the level must remain available for recovery.
            if (SlotLayout.All.Any(slot => SlotLayout.IsFilter(slot.Key) && slot.Level > (Record.State?.Level ?? 1)
                && (Archive.Ports[slot.Key].Read() != null || Record.State?.Slots.ContainsKey(slot.Key) == true)))
                count = 4;
            if (drawnFilters == count)
                return;
            if (filterGrid == null)
            {
                // Empty columns have no slot to render; reuse the same grid and panel for every level.
                filterGrid = new GridPixelElement(4, 1, false);
                filtersPanel = MachineHelper.Panel(TextTable.Get(TextKeys.StageFilters), filterGrid, "filters");
            }
            for (int i = 0; i < 4; i++)
            {
                var port = Archive.Ports["filter_" + (i + 1)];
                int column = i;
                port.Panel = filtersPanel;
                port.Drawn = i < count;
                port.Reattach = () => PlaceFilter(filterGrid, port.Inventory, column);
                if (port.Drawn)
                    port.RestoreCell();
            }
            filtersPanel.SetHidden(count == 0);
            windowPanels["filters"] = filtersPanel;
            drawnFilters = count;
            visiblePanels = null;
        }

        private void RefreshStagePanels()
        {
            if (Record.State == null)
                return;
            RefreshFilterPanel();
            foreach (var definition in SlotLayout.All)
                if (definition.Level > 1 && !SlotLayout.IsFilter(definition.Key)
                    && Archive.Ports.TryGetValue(definition.Key, out var port))
                {
                    // Recovery stays visible even if this record holds a slot above its saved level.
                    bool held = port.Read() != null || Record.State.Slots.ContainsKey(definition.Key);
                    bool hidden = Record.State.Level < definition.Level && !held;
                    if (port.Panel != null && port.Panel.isHidden != hidden)
                        port.Panel.SetHidden(hidden);
                }
            if (windowPanels.Count > 0)
                ArrangePanels();
            if (mineralText == null)
                return;
            long amount = Rules.Total(TankContents("mineral"));
            mineralText.SetText(TextTable.Get(TextKeys.TankVolume, amount / 1000m, 1000));
            mineralDrain.SetDisabled(!TanksAvailable || amount == 0 && !QuarantinedTank("mineral"));
            mineralTransfer.SetDisabled(!TanksAvailable || amount == 0
                || !TankRules.Accepts("mineral", GameAccess.Describe(Archive.Ports["mineral_container"].Read())));
        }
    }
}
