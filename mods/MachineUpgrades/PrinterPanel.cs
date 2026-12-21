using System;
using System.Runtime.CompilerServices;
using LocalMods;

namespace MachineUpgrades
{
    internal sealed class PrinterPanel
    {
        private static readonly ConditionalWeakTable<GameItem, PrinterPanel> panels = new();
        internal static Func<MachineryStack, string, string, Action, MachineryButton> Add =
            (stack, name, description, click) =>
            {
                var button = new MachineryButton(name, click).SetDescription(description);
                stack.Add(button);
                return button;
            };
        internal static Action<MachineryButton, bool> Toggle = (button, enabled) =>
        {
            if (enabled)
                button.Enable();
            else
                button.Disable();
        };

        internal static Action<MachineryStack, MachineryButton, bool> Show = (stack, button, visible) =>
        {
            if (visible)
                stack.Add(button);
            else if (!stack.Detach(button))
                throw new InvalidOperationException("Could not remove a Bottle Printer button.");
        };

        private readonly MachineryButton[] buttons = new MachineryButton[BottlePrint.Recipes.Length];
        private readonly bool[] shown = new bool[BottlePrint.Recipes.Length];
        private readonly MachineryStack stack;
        private readonly GameGridInventory output;
        private NativeBottleButtons native;

        private PrinterPanel(MachineryStack stack, GameGridInventory output)
        {
            this.stack = stack;
            this.output = output;
        }

        internal static void Attach(GameItem printer)
        {
            if (printer == null || !BottlePrinterCreatedPatch.Active || panels.TryGetValue(printer, out _))
                return;
            Upgrades.AttachPrinter(printer);
            if (!(MachineHelper.GetBodyStorage(printer, 1) is GameGridInventory output))
                throw new InvalidOperationException("Bottle Printer output missing.");

            var window = printer.contentWindow;
            var row = window?.childElement as MachineryPanelRow;
            var stack = row?.GetPanel("control")?.content as MachineryStack;
            var panel = new PrinterPanel(stack, output);
            panels.Add(printer, panel);
            var original = output.mayInventoryAddItemFunc;
            output.mayInventoryAddItemFunc = (item, inventory) =>
            {
                if (original == null || original(item, inventory))
                    return true;
                try
                { return BottlePrint.Accepts(item); }
                catch (Exception error)
                {
                    Storage.Fault("checking printed item", error);
                    return false;
                }
            };
            Storage.Guard(NativeBottleButtons.Check, () =>
            {
                panel.native = new NativeBottleButtons(printer, output, stack);
                panel.native.SetActive(true);
            });
            if (window != null)
                window.openCallback += () => panel.Open(printer);
            panel.Update(printer, 0);
        }

        internal static GridShape LiveShape(GameItem printer) =>
            panels.TryGetValue(printer, out var panel) ? panel.output.inventoryShape : null;

        private void Open(GameItem printer)
        {
            bool active = BottlePrinterCreatedPatch.Active;
            Storage.Guard(NativeBottleButtons.Check, () => native?.SetActive(active));
            if (active)
                Upgrades.OnMachineLoaded(printer);
            else
                Storage.Guard("hiding Bottle Printer buttons", () => Update(printer, 0, false));
        }

        // Reattach the changed part of the list in recipe order. The game's three
        // buttons stay put and a previously hidden button keeps its callback.
        private void Update(GameItem printer, int step, bool active = true)
        {
            if (stack == null)
                return;
            bool rebuild = false;
            for (int i = 0; i < buttons.Length; i++)
            {
                BottlePrint recipe = BottlePrint.Recipes[i];
                bool visible = active && recipe.Enabled;
                rebuild |= shown[i] != visible;
                if (rebuild && shown[i])
                {
                    Show(stack, buttons[i], false);
                    shown[i] = false;
                }
                if (!visible)
                    continue;
                if (buttons[i] == null)
                    buttons[i] = Add(stack, recipe.Label, recipe.Description, () => recipe.Print(printer, output));
                else if (!shown[i])
                    Show(stack, buttons[i], true);
                shown[i] = true;
                Toggle(buttons[i], step >= recipe.Step);
            }
        }

        internal static void Refresh(GameItem printer)
        {
            if (!panels.TryGetValue(printer, out var panel) && printer.contentWindow != null)
            {
                Attach(printer);
                panels.TryGetValue(printer, out panel);
            }
            panel?.Update(printer, Upgrades.PrinterStep(printer));
        }
    }
}
