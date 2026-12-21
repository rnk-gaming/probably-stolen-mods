using System;
using LocalMods;

namespace MachineUpgrades
{
    internal sealed class BottlePrint
    {
        internal static readonly BottlePrint[] Recipes =
        {
            new("wine_bottle", 4, 14),
            new("water_jug", 6, 18),
            new("blank_keycard", 8, 18, TextKeys.PrintKeycardButton),
            new("water_tank", 16, 420)
        };

        internal static Func<GameItem, GameItem> Battery =
            printer => (MachineHelper.GetBodyStorage(printer, 0) as GameSlotInventory)?.childItem;
        internal static Func<GameItem, int, bool> CanDraw = (cell, cost) => PowerHelper.CanDrawPowerSource(cell, cost);
        internal static Func<string, GameItem> Make = id => DirectoryMaster.Item(id);
        internal static Func<GameGridInventory, GameItem, bool> Fits = (grid, item) => GraphUtils.CanAccept(grid, item);
        internal static Func<GameGridInventory, GameItem, int> Place =
            (grid, item) => GraphUtils.TryAcceptAll(grid, item);
        internal static Action<GameItem, int> Draw = (cell, cost) => PowerHelper.DrawPowerSource(cell, cost);

        private readonly string id;
        internal readonly int Step;
        internal readonly int Cost;
        private readonly string nameKey;
        private readonly string buttonKey;
        private ConfigEntry<bool> setting;
        internal bool Enabled => setting?.Value ?? true;
        internal string Name => Upgrades.MaterialName(nameKey);
        internal string Label => buttonKey == null
            ? TextTable.Get(TextKeys.PrintButton, Name) : TextTable.Get(buttonKey);
        internal string Description => TextTable.Get(TextKeys.PrintCost, Step, Cost);

        private BottlePrint(string id, int step, int cost, string buttonKey = null)
        {
            this.id = id;
            nameKey = "item_" + id + "_name";
            this.buttonKey = buttonKey;
            Step = step;
            Cost = cost;
        }

        internal void Configure(string modId) =>
            setting = ModConfig.For(modId).Define("print_" + id, true, TextTable.Early(TextKeys.Section),
                () => TextTable.Get(TextKeys.PrintOption, Upgrades.MaterialName("item_bottle_printer_name"), Name),
                () => TextTable.Get(TextKeys.PrintOptionTip, Name, Step, Cost));

        internal static bool Accepts(GameItem item)
        {
            if (item == null || !BottlePrinterCreatedPatch.Active)
                return false;
            foreach (BottlePrint recipe in Recipes)
                if (recipe.id == item.identifier)
                    return Storage.Owned(item);
            return false;
        }

        private bool Allowed(GameItem printer)
        {
            try
            {
                return Enabled && printer?.identifier == Upgrades.BottlePrinter && Upgrades.IsUpgradeable(printer)
                    && Upgrades.PrinterStep(printer) >= Step;
            }
            catch (Exception error)
            {
                Storage.Fault("checking Bottle Printer", error);
                return false;
            }
        }

        internal void Print(GameItem printer, GameGridInventory output)
        {
            if (PrinterOutput.IsCurrent(printer, output) && Allowed(printer))
                PrintItem(printer, output, id, Cost);
        }

        internal static void PrintItem(GameItem printer, GameGridInventory output, string id, int cost)
        {
            GameItem cell = Battery(printer);
            if (cell == null || !CanDraw(cell, cost))
                return;
            GameItem item = Make(id);
            if (item == null)
                return;

            // Until placement we own the temporary item. From the call onwards it
            // may already be in a stack. Never retry, charge twice or destroy a placed item.
            bool placementStarted = false;
            try
            {
                if (!Fits(output, item))
                    return;
                placementStarted = true;
                if (Place(output, item) != 0)
                {
                    Material.Destroy(item);
                    return;
                }
                Draw(cell, cost);
            }
            finally
            {
                if (!placementStarted)
                    PatchGuard.Run("discarding an unplaced print", item, Material.Destroy);
            }
        }
    }
}
