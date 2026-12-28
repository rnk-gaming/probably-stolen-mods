using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace AutoBottler
{
    internal sealed partial class BottlerInventory : BottlerGame
    {
        internal const string BasePower = "MACHINERY_DRAWN_POWER_BASE", CurrentPower = "machinery_drawn_power";
        internal const string LiquidContainer = "LIQUID_CONTAINER_TAG", WineState = "WINE_CONTAINER_STATE";
        internal const string NoHoppers = "NO_HOPPER_INVENTORY_TAG";
        internal const string PipeInputOnly = "water_expansion.SLOT_INPUT_ONLY_TAG";
        internal const string PrinterId = "bottle_printer";
        // Our Stacking mod reads this tag on the inventory itself.
        private const string StackPlace = "RNK_STACK_PLACE_TAG";
        private readonly GameItem machine;
        private readonly GameSlotInventory battery, water;
        private GameItem outputAdmission, bottleReturn;

        internal GameGridInventory Printer { get; }
        internal IReadOnlyList<(string Key, GameInventory Inventory)> BodyStorages { get; }
        internal override GameItem Tank => water.childItem;
        internal override GameInventory Recipe { get; }
        internal override GameInventory Ingredients { get; }
        internal override GameInventory Yeast { get; }
        internal override GameInventory Bottles { get; }
        internal override GameInventory Output { get; }
        internal override GameInventory Shop => EmporiumEntry.Instance?.invElement;
        internal bool ShowPrinter => BottlerPrinter.Available() || Printer.childItems.Count != 0;
        internal override Stop PrinterStop
        {
            get
            {
                var printer = Printer.childItems.FirstOrDefault(IsPrinter);
                if (printer == null)
                    return Stop.NoBottles;
                return BottlerPrinter.CanPrint(printer) ? Stop.None : Stop.PrinterCannotPrint;
            }
        }
        internal override GameItem PrintSample => BottlerMod.WineBottleProbe();
        internal override GameItem MakeBottle() => BottlerCalls.CreateWineBottle();

        internal BottlerInventory(GameItem machine)
            : this(machine, new GameSlotInventory(), new GameSlotInventory(),
                (width, height) => new GameGridInventory(width, height))
        {
            MachineHelper.SetupBatterySlot(battery, machine);
            BottlerMod.RecipeProbe();
        }

        internal BottlerInventory(GameItem machine, GameSlotInventory battery, GameSlotInventory water,
            Func<int, int, GameGridInventory> createGrid)
        {
            this.machine = machine;
            this.battery = battery;
            this.water = water;
            var (width, height) = BottlerMod.PrinterSize();
            Printer = WithAdmission(createGrid(width, height),
                item => BottlerPrinter.Available() && IsPrinter(item)
                    && Printer.childItems.All(other => other == item));
            Printer.EnableTag(NoHoppers);
            Printer.maxSlotAmountItemFunc = (_, _, _) => 1;
            water.EnableTag(PipeInputOnly);
            water.maxSlotAmountItemFunc = (_, _, _) => 1;
            SetAdmission(water, item => Owned(item) && item.IsTag(LiquidContainer));
            Recipe = WithAdmission(createGrid(6, 2), item => !IsYeast(item) && AcceptedByRecipeProbe(item));
            // No stacks in Recipe: a dropped stack of ten would ask for ten in every bottle.
            Recipe.maxSlotAmountItemFunc = (_, _, _) => 1;
            Recipe.EnableTag(NoHoppers);
            Ingredients = WithAdmission(createGrid(6, 6), AcceptedByRecipeProbe);
            Ingredients.EnableTag(StackPlace);
            Yeast = WithAdmission(createGrid(3, 2),
                item => Owned(item) && IsYeast(item) && !item.IsTag(LiquidContainer));
            Yeast.EnableTag(StackPlace);
            Bottles = WithAdmission(createGrid(6, 8), item => item == bottleReturn || EmptyBottle(item));
            Bottles.maxSlotAmountItemFunc = (_, _, _) => 1;
            Output = WithAdmission(createGrid(12, 8), item => item == outputAdmission);
            Output.maxSlotAmountItemFunc = (_, _, _) => 1;
            // Other mods use the game's module helpers, which treat body storage 1 as a grid.
            BodyStorages = new (string, GameInventory)[]
            {
                (null, battery), (TextKeys.Printer, Printer), (TextKeys.Water, water), (TextKeys.Recipe, Recipe),
                (TextKeys.Ingredients, Ingredients), (TextKeys.Yeast, Yeast), (TextKeys.Bottles, Bottles),
                (TextKeys.Output, Output)
            };
            BottlerMod.Guard("tracking Auto Bottler drop sections", () => DropEnding.Track(this));
        }

        private bool IsPrinter(GameItem item) => Owned(item) && item.identifier == PrinterId && item.unitCount == 1;

        private static GameGridInventory WithAdmission(GameGridInventory grid, Func<GameItem, bool> accepts)
        {
            SetAdmission(grid, accepts);
            return grid;
        }

        private static void SetAdmission(GameInventory inventory, Func<GameItem, bool> accepts)
        {
            inventory.mayInventoryAddItemFunc = (item, _) =>
            {
                try
                {
                    return item != null && accepts(item);
                }
                catch (Exception error)
                {
                    BottlerMod.Fault("checking inventory admission", error);
                    return false;
                }
            };
        }

        private bool AcceptedByRecipeProbe(GameItem item)
        {
            if (!Owned(item) || item.IsTag(LiquidContainer))
                return false;
            return RecipeRefusal(item) == null;
        }

        private static string RecipeRefusal(GameItem item)
        {
            var probe = BottlerCalls.RecipeGrid();
            var admission = probe?.mayInventoryAddItemFunc;
            if (admission == null)
                return "the Wine Bottle recipe could not be read";
            return admission(item, probe) ? null : "the Wine Bottle does not take this ingredient";
        }

        internal override GameInventory BottleGrid(GameItem bottle) => FindBottleGrid(bottle);

        internal static GameGridInventory FindBottleGrid(GameItem bottle) => bottle?.contentWindow == null ? null
            : GraphUtils.FindAllChildrenType<GameGridInventory>(bottle.contentWindow).FirstOrDefault();

        internal override IReadOnlyList<GameItem> Items(GameInventory inventory) => inventory.childItems;
        internal override bool Owned(GameItem item) => item != null && GeneralHelper.IsItemOwned(item);
        internal override bool EmptyBottle(GameItem item) => Owned(item) && item.IsTag("WINE_CONTAINER_TAG")
            && State(item) == 0;
        internal override bool IsYeast(GameItem item) => item.IsTag("WINE_YEAST_TAG");
        internal override (int X, int Y) Position(GameItem item)
        {
            var shape = item.modifiedShape;
            return (shape.minX, shape.minY);
        }

        internal override bool CanFerment(GameItem item) => item.IsTag("WINE_INGREDIENT_TAG")
            || item.IsTag("WINE_YEAST_ILLEGAL_TAG");
        internal override int State(GameItem item) => Read(item, WineState);
        internal override int Condition(GameItem item) => item.IsTag("BERRY_CONDITION_INT")
            ? Read(item, "BERRY_CONDITION_INT") : int.MinValue;
        internal override bool Exists(GameItem item) => item != null
            && (!(item is GameItemElement element) || !element.IsDestroyed());
        internal override GameInventory Home(GameItem item) => item.parentInventory;
        internal override string Id(GameItem item) => item.identifier;
        internal override int Units(GameItem item) => item.unitCount;

        internal override bool HasPower(int energy) => battery.childItem != null
            && PowerHelper.CanDrawPowerSource(battery.childItem, energy);

        internal override void DrawPower(int energy) => PowerHelper.DrawPowerSource(battery.childItem, energy);

        internal override bool Ferment(GameItem bottle) => WineHelper.TryStartFermentation(bottle);
        internal override bool DialogOpen
        {
            get
            {
                var manager = GenericConfirmationUIManager.Instance;
                return manager != null && manager.panel != null && manager.panel.activeSelf;
            }
        }
        internal override void CloseDialog() => GenericConfirmationUIManager.Instance.ClosePanel();
        internal override GameItem Split(GameItem item, int count) => item.GetSplitItem(count);

        internal override void RestoreCount(GameItem item, int count)
        {
            item.unitCount = count;
            item.Validate();
        }

        internal static int Read(GameItem item, string tag) => item.GetTagReadonly(tag).GetInt();
        internal static void Write(GameItem item, string tag, int value) =>
            item.ModifyTag(tag, state => state.Enable().SetInt(value));
    }
}
