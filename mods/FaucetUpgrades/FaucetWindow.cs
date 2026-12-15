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
        private bool detached;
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
            toContainer = Button(TextKeys.ButtonToContainer, ToContainer, 72);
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
                status, warningPanel, Button(TextKeys.ButtonTakeEverythingOut, TakeOut, 84),
                MachineryStack.Vertical(FetchSwitch())), "controls");
            BuildStagePanels();
            UpgradePanel();
            foreach (var port in Archive.Ports.Values)
                if (!SlotLayout.IsFilter(port.Key))
                    windowPanels.Add(port.Key, port.Panel);
            windowPanels.Add("core", upgradePanel);
            windowPanels.Add("controls", statusPanel);
            AddInstruction();
            Window = MachineHelper.CreateMachineryWindow(true);
            ArrangePanels();
            Window.SetTitle(TextTable.Get(TextKeys.WindowTitle));
            Window.openCallback = OpenWindow;
            Window.AddInventoryStateChangeAction(RefreshWindow);
            if (Faucet.contentWindow == null)
                LinkOwnWindow();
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
            FaucetRuntime.LookAtSessionWindow(this);
            FaucetRuntime.Guard("opening faucet", this, static session =>
            {
                session.Refresh();
                session.RedrawSlots();
            });
            if (foreignWindow != null && !ForeignWindowGone)
                foreignWindow.openCallback?.Invoke();
        }

        private void RefreshWindow()
        {
            FaucetRuntime.LookAtSessionWindow(this);
            FaucetRuntime.Guard("refreshing faucet", this, static session => session.Refresh());
        }

        private void AddInstruction()
        {
            instruction = new FaucetInstruction();
            var panel = instruction.Attach();
            if (panel != null)
                windowPanels["note"] = panel;
        }

        private void RestoreFixtures()
        {
            if (!detached)
                return;
            if (UpgradeIntake != null && core == null)
                AttachCore();
            if (instruction == null)
            {
                RemoveInstructionPanel();
                AddInstruction();
            }
            visiblePanels = null;
            ArrangePanels();
            detached = false;
        }

        private void RemoveInstructionPanel()
        {
            if (!windowPanels.TryGetValue("note", out var panel))
                return;
            if (firstRow.elements.Contains(panel))
                RequireDetach(firstRow.Detach(panel));
            if (secondRow.elements.Contains(panel))
                RequireDetach(secondRow.Detach(panel));
            windowPanels.Remove("note");
            if (FaucetShapes.PanelDestroyFits())
                FaucetRuntime.Guard("destroying old faucet instruction panel", panel, DestroyPanel);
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
            while (true)
            {
                var guests = VisibleGuestPanels().ToArray();
                var guestKeys = guests.Select(guest => guest.Key);
                string signature = string.Join("|", visible.Concat(guestKeys));
                if (visiblePanels == signature && !guests.Any(guest => guest.Detached))
                    return;
                EnsureRows();
                var layout = WindowLayout.Rows(visible, drawnFilters, guestKeys);
                var guestPanels = guests.ToDictionary(guest => guest.Key, guest => guest.Panel);
                int rejected = rejectedGuests.Count;
                ApplyRows(layout.Select(row => row.Select(key => guestPanels.TryGetValue(key, out var guest)
                    ? (PixelElement)guest : windowPanels[key]).ToArray()).ToArray());
                if (rejectedGuests.Count == rejected)
                {
                    visiblePanels = signature;
                    return;
                }
            }
        }

        private void ApplyRows(PixelElement[][] layout)
        {
            visiblePanels = null;
            var first = layout.Length > 0 ? layout[0] : Array.Empty<PixelElement>();
            var second = layout.Length > 1 ? layout[1] : Array.Empty<PixelElement>();
            bool changeFirst = RowNeedsLayout(firstRow, first);
            bool changeSecond = RowNeedsLayout(secondRow, second);
            if (changeFirst)
                ClearRow(firstRow);
            if (changeSecond)
                ClearRow(secondRow);
            if (changeFirst)
                AddRowPanels(firstRow, first);
            if (changeSecond)
                AddRowPanels(secondRow, second);
            bool hasSecond = rowStack.elements.Contains(secondRow);
            if (layout.Length > 1 && !hasSecond)
                rowStack.Add(secondRow);
            else if (layout.Length <= 1 && hasSecond && !rowStack.Detach(secondRow))
                throw new InvalidOperationException("The faucet's empty second row could not be removed.");
            RefreshLayout(Window);
            RedrawSlots();
        }

        private bool RowNeedsLayout(MachineryStack row, PixelElement[] layout) =>
            !row.elements.SequenceEqual(layout)
            || layout.Any(element => element is MachineryPanel panel && IsGuestPanel(panel)
                && !rejectedGuests.Contains(panel) && TryGetPanelParent(panel, out var parent) && parent == null);

        private void ClearRow(MachineryStack row)
        {
            foreach (var element in row.elements.ToArray())
            {
                if (!(element is MachineryPanel panel) || !IsGuestPanel(panel))
                {
                    RequireDetach(row.Detach(element));
                    continue;
                }
                if (rejectedGuests.Contains(panel))
                    continue;
                try
                {
                    DetachGuestPanel(row, panel);
                }
                catch (Exception error)
                {
                    RejectGuestPanel(panel, error);
                }
            }
        }

        private void AddRowPanels(MachineryStack row, PixelElement[] elements)
        {
            foreach (var element in elements)
            {
                if (!(element is MachineryPanel panel) || !IsGuestPanel(panel))
                {
                    row.Add(element);
                    continue;
                }
                if (rejectedGuests.Contains(panel))
                    continue;
                try
                {
                    if (TryGetPanelParent(panel, out var parent) && parent == null)
                        row.Add(panel);
                }
                catch (Exception error)
                {
                    RejectGuestPanel(panel, error);
                }
            }
        }

        private void EnsureRows()
        {
            if (panelRow != null)
                return;
            firstRow = MachineryStack.Horizontal();
            secondRow = MachineryStack.Horizontal();
            rowStack = MachineryStack.Vertical(firstRow);
            var body = new MachineryPanel((string)null, rowStack, "rows");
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
            detached = true;
            FaucetRuntime.Guard("destroying faucet instruction", () => instruction?.Destroy());
            instruction = null;
            FaucetRuntime.Guard("destroying faucet core", () => core?.Destroy());
            core = null;
            FaucetRuntime.Guard("detaching faucet pictures", pictures.Detach);
            // Restore the link before hiding our window, even if hiding fails.
            FaucetRuntime.GuardWindowHandover("returning faucet window", DetachWindow);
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
            ForgetForeignWindow();
            rejectedGuests.Clear();
            Window = null;
        }
    }
}
