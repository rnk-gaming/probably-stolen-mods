using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private MachineryText status, tank, warning;
        private MachineryPanel warningPanel;
        private MachineryButton fill, toContainer, toDrain;
        private readonly Dictionary<string, MachineryPanel> windowPanels = new Dictionary<string, MachineryPanel>();
        private string visiblePanels;
        private FaucetInstruction instruction;
        private MachineryStack firstRow, secondRow, rowStack;
        private MachineryPanelRow panelRow;

        internal void Attach()
        {
            Record.ReadRun(Token);
            var filter = Slot("prefilter", 3, 1, "kotton_fabric");
            var waste = Slot("sludge_container", 3, 4, "bottled_water");
            var water = Slot("container", 3, 4, "bottled_water");
            status = new MachineryText("");
            tank = new MachineryText("");
            warning = new MachineryText("");
            warningPanel = new MachineryPanel("", warning, "warning");
            status.WithInfoLink("faucet_status", () => StatusTooltip);
            fill = Button(TextKeys.ButtonFill, Fill, 72);
            toContainer = Button(TextKeys.ButtonToContainer, ToContainer, 96);
            toDrain = Button(TextKeys.ButtonToDrain, Drain, 72);
            var filterPanel = new MachineryPanel(TextTable.Get(TextKeys.StagePrefilter), filter.Intake, "prefilter");
            filter.Panel = filterPanel;
            var wastePanel = new MachineryPanel(TextTable.Get(TextKeys.WasteSludge),
                MachineryStack.Vertical(waste.Intake, tank, toDrain, toContainer), "sludge");
            waste.Panel = wastePanel;
            var containerPanel = new MachineryPanel(TextTable.Get(TextKeys.SlotContainer),
                MachineryStack.Vertical(water.Intake, fill), "container");
            water.Panel = containerPanel;
            var statusPanel = new MachineryPanel(TextTable.Get(TextKeys.PanelControl), MachineryStack.Vertical(
                status, warningPanel, Button(TextKeys.ButtonTakeEverythingOut, TakeOut, 156),
                MachineryStack.Vertical(FetchSwitch())), "controls");
            BuildStagePanels();
            UpgradePanel();
            foreach (var port in Archive.Ports.Values)
                if (!SlotLayout.IsFilter(port.Key))
                    windowPanels.Add(port.Key, port.Panel);
            windowPanels.Add("core", upgradePanel);
            windowPanels.Add("controls", statusPanel);
            instruction = new FaucetInstruction();
            var notePanel = instruction.Attach();
            if (notePanel != null)
                windowPanels.Add("note", notePanel);
            Window = MachineHelper.CreateMachineryWindow(true);
            ArrangePanels();
            Window.SetTitle(TextTable.Get(TextKeys.WindowTitle));
            Window.openCallback = () => FaucetRuntime.Guard("opening faucet", OpenWindow);
            Window.AddInventoryStateChangeAction(() => FaucetRuntime.Guard("refreshing faucet", Refresh));
            Faucet.uniqueId = FaucetUniqueId;
            Faucet.SetContentWindow(Window);
            FaucetRuntime.Remember(this);
            if (Record.Ready)
                Archive.Restore(Record.State);
            RestorePrefilterCarry();
            SyncFetch();
            Refresh();
            RedrawSlots();
        }

        private void OpenWindow()
        {
            Refresh();
            RedrawSlots();
        }

        private void RedrawSlots()
        {
            foreach (var port in Archive.Ports.Values.Where(port => port.Drawn && !port.Panel.isHidden))
                FaucetRuntime.Guard("redrawing faucet slot " + port.Key, () => RedrawSlot(port));
        }

        private void ArrangePanels()
        {
            var visible = WindowLayout.Order.Where(key => windowPanels.TryGetValue(key, out var panel)
                && !panel.isHidden).ToArray();
            string signature = string.Join("|", visible);
            if (visiblePanels == signature)
                return;
            EnsureRows();
            foreach (var row in new[] { firstRow, secondRow })
                foreach (var panel in row.elements.ToArray())
                    if (!row.Detach(panel))
                        throw new InvalidOperationException("The faucet panel could not leave its old row.");
            var layout = WindowLayout.Rows(visible, drawnFilters);
            for (int i = 0; i < layout.Length; i++)
                foreach (string key in layout[i])
                    (i == 0 ? firstRow : secondRow).Add(windowPanels[key]);
            bool hasSecond = rowStack.elements.Contains(secondRow);
            if (layout.Length > 1 && !hasSecond)
                rowStack.Add(secondRow);
            else if (layout.Length <= 1 && hasSecond && !rowStack.Detach(secondRow))
                throw new InvalidOperationException("The faucet's empty second row could not be removed.");
            Window.RelinkStorage();
            Window.Validate();
            RedrawSlots();
            visiblePanels = signature;
        }

        private void EnsureRows()
        {
            if (panelRow != null)
                return;
            firstRow = MachineryStack.Horizontal();
            secondRow = MachineryStack.Horizontal();
            rowStack = MachineryStack.Vertical(firstRow);
            var body = new MachineryPanel("", rowStack, "rows");
            // One reusable root preserves the game's storage walk without accumulating old rows.
            panelRow = new MachineryPanelRow(body);
            if (!Window.Attach(panelRow))
                throw new InvalidOperationException("The faucet window could not attach its compact rows.");
        }

        private MachineryButton Button(string key, Action action, int width) =>
            new MachineryButton(TextTable.Get(key), () =>
            {
                // This is the outer game callback: report every failed game invocation of Fill.
                if (key == TextKeys.ButtonFill)
                {
                    try
                    {
                        action();
                    }
                    catch (Exception error)
                    {
                        FaucetMod.GameFault("filling faucet container", error);
                    }
                }
                else
                {
                    string where = key == TextKeys.ButtonToDrain ? "draining sludge"
                        : key == TextKeys.ButtonToContainer ? "moving sludge to container" : "taking faucet items out";
                    FaucetRuntime.Guard(where, action);
                }
            }, width).SetDescription(TextTable.Get(ButtonDescription(key)));

        internal static string ButtonDescription(string key) => key == TextKeys.ButtonFill ? TextKeys.FillTip
            : key == TextKeys.ButtonToDrain ? TextKeys.DrainTip
            : key == TextKeys.ButtonToContainer ? TextKeys.TransferTip : TextKeys.MessageTanksSeparate;

        internal void Hide()
        {
            foreach (var port in Archive.Ports.Values)
                FaucetRuntime.Guard("hiding faucet container window", port, p => p.Read()?.contentWindow?.Hide());
            if (Window != null)
                Window.Hide();
        }

        internal void Detach()
        {
            if (SceneGone)
            {
                ForgetScene();
                return;
            }
            FaucetRuntime.Guard("destroying faucet instruction", () => instruction?.Destroy());
            instruction = null;
            FaucetRuntime.Guard("destroying faucet core", () => core?.Destroy());
            core = null;
            FaucetRuntime.Guard("detaching faucet pictures", pictures.Detach);
            // Unhook first, even if hiding the old window fails.
            if (Window != null && ReferenceEquals(Faucet.contentWindow, Window))
                Faucet.SetContentWindow(null);
            Hide();
        }

        internal void ForgetScene()
        {
            // GameItem is managed, but Destroy, redraw and window calls reach its destroyed Unity parts.
            Broken = true;
            instruction?.Forget();
            instruction = null;
            core?.Forget();
            core = null;
            pictures.Forget();
            Window = null;
        }
    }
}
