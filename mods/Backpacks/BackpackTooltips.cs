using System;

using LocalMods;

namespace Backpacks
{
    internal static partial class Backpacks
    {
        private static string Name(string id) => UpgradeViewRules.Name(id);

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            try
            {
                if (item == null || !Supported(item.identifier))
                    return;
                int[] current = Current(item);
                if (current == null)
                    return;
                string id = item.identifier;
                int[] bag = BackpackRules.Bags[id];
                int rows = Storage.Read(item, Storage.RowsTag), tabs = Math.Max(Storage.Read(item, TabsTag),
                    current[2] - 1);
                int level = StorageRules.Clamp(Storage.Read(item, StackTag), 0, BackpackRules.StackSteps);
                int next = BackpackRules.NextRow(id, rows, current[1]);
                int columns = Storage.Read(item, Storage.ColumnsTag);
                int nextColumn = BackpackRules.NextColumn(id, columns, current[0]);
                var columnCost = BackpackRules.ColumnCost(id, StorageRules.Clamp(columns, 0, StorageRules.Sane) + 1);
                int columnProgress = StorageRules.Clamp(Storage.Read(item, ColumnProgressTag), 0, Math.Max(0,
                    columnCost.Units - 1));
                string material = BackpackRules.NextTab(id, tabs);
                string RowState() => next == 0 ? TextTable.Get(TextKeys.TooltipLimit)
                    : TextTable.Get(TextKeys.TooltipNextProgress, UpgradeViewRules.Name("kotton_fabric"),
                        Storage.Read(item, RowProgressTag), next - bag[1]);
                string ColumnState() => nextColumn == 0 ? TextTable.Get(TextKeys.TooltipLimit)
                    : TextTable.Get(TextKeys.TooltipNextProgress, UpgradeViewRules.Name(columnCost.Material),
                        columnProgress, columnCost.Units);
                Storage.Line(builder, Disabled("backpack_rows_enabled", TextTable.Get(TextKeys.TooltipRows,
                    Math.Max(current[1], bag[1] + StorageRules.Clamp(rows, 0, StorageRules.Sane)), Math.Max(bag[2],
                    Math.Max(current[1], bag[1] + StorageRules.Clamp(rows, 0, StorageRules.Sane))), RowState())));
                Storage.Line(builder, Disabled("backpack_width_enabled", TextTable.Get(TextKeys.TooltipColumns,
                    Math.Max(current[0], bag[0] + StorageRules.Clamp(columns, 0, StorageRules.Sane - bag[0])),
                    BackpackRules.Widths[id], ColumnState())));
                Storage.Line(builder, Disabled("backpack_tabs_enabled", TextTable.Get(TextKeys.TooltipCompartments,
                    tabs + 1, BackpackRules.MaxTabs(id) + 1,
                    material == null ? TextTable.Get(TextKeys.TooltipLimit)
                    : TextTable.Get(TextKeys.TooltipNextProgress, Name(material), 0, 1))));
                bool stacking = Switch("backpack_stacking_enabled");
                if (!BackpackRules.ShowStackSize(level, stacking))
                    return;
                if (!stacking)
                {
                    Storage.Line(builder, TextTable.Get(TextKeys.TooltipDisabled,
                        TextTable.Get(TextKeys.StackLimitDisabled)));
                    return;
                }
                int[] recipe = BackpackRules.Ingredients(level), progress = Progress(item);
                string needs = UpgradeProgress.Describe(BackpackRules.Materials, recipe, progress);
                int maximum = FullStackSize;
                Storage.Line(builder, Disabled("backpack_stacking_enabled", TextTable.Get(TextKeys.TooltipStack,
                    BackpackRules.StackSize(level, maximum), maximum,
                    recipe == null ? TextTable.Get(TextKeys.TooltipLimit) : TextTable.Get(TextKeys.TooltipNext,
                    needs))));
            }
            catch (Exception error)
            {
                Storage.Fault("backpack tooltip", error);
            }
        }

        internal static string Disabled(string key, string text) => Switch("backpacks_enabled")
            && Switch(key) ? text : TextTable.Get(TextKeys.TooltipDisabled, text);
    }
}
