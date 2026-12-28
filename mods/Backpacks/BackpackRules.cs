using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace Backpacks
{
    // Values only. Page counts are extra pages; row levels are extra rows.
    internal static class BackpackRules
    {
        internal static readonly Dictionary<string, int[]> Bags = new Dictionary<string, int[]>
        {
            { "fanny_pack", new[] { 3, 3, 5 } },
            { "satchel", new[] { 6, 3, 5 } },
            { "kids_backpack", new[] { 5, 5, 7 } },
            { "kids_backpack_large", new[] { 5, 6, 8 } },
            { "backpack_small", new[] { 6, 6, 9 } },
            { "backpack_medium", new[] { 6, 9, 9 } },
            { "backpack_large", new[] { 8, 9, 9 } },
            { OwnPacks.Medium, new[] { 6, 9, 9 } },
            { OwnPacks.Large, new[] { 7, 11, 11 } },
        };
        internal static readonly Dictionary<string, int> Widths = new Dictionary<string, int>
        {
            { "fanny_pack", 5 }, { "satchel", 8 }, { "kids_backpack", 7 }, { "kids_backpack_large", 8 },
            { "backpack_small", 9 }, { "backpack_medium", 12 }, { "backpack_large", 15 },
            { OwnPacks.Medium, 16 }, { OwnPacks.Large, 17 }
        };
        private static readonly Dictionary<string, string[]> Tabs = new Dictionary<string, string[]>
        {
            { "kids_backpack", new[] { "fanny_pack" } },
            { "kids_backpack_large", new[] { "fanny_pack" } },
            { "backpack_small", new[] { "fanny_pack" } },
            { "backpack_medium", new[] { "satchel", "backpack_small" } },
            { "backpack_large", new[] { "backpack_small", "backpack_medium", "module_bay_expansion_kit",
                "storage_bay_expansion_kit" } },
            { OwnPacks.Medium, new[] { "satchel", "backpack_small" } },
            { OwnPacks.Large, new[] { "backpack_small", "backpack_medium", "module_bay_expansion_kit",
                "storage_bay_expansion_kit" } },
        };
        internal static readonly string[] Materials = { "wire", "nuts_metal", "metal_ingot" };
        private static readonly int[][] Recipes = { new[] { 2, 0, 0 }, new[] { 2, 1, 0 }, new[] { 3, 2, 0 }, new[] { 0,
            2, 1 } };

        internal static int NextRow(string id, int extra, int current)
        {
            if (id == null || !Bags.TryGetValue(id, out int[] bag))
                return 0;
            long height = Math.Max((long)bag[1] + Math.Max(0, extra), current);
            return height >= bag[2] ? 0 : (int)height + 1;
        }

        internal static int NextColumn(string id, int extra, int current)
        {
            if (id == null || !Bags.TryGetValue(id, out int[] bag))
                return 0;
            long width = Math.Max((long)bag[0] + Math.Max(0, extra), current);
            return width >= Widths[id] ? 0 : (int)width + 1;
        }

        // Step is the saved extra-column count plus one, independent of live size.
        // The four larger bags spend their former row costs on width first.
        internal static (string Material, int Units) ColumnCost(string id, int step)
        {
            if (id == null || !Bags.TryGetValue(id, out int[] bag) || step < 1 || step > Widths[id] - bag[0])
                return (null, 0);
            int fabricSteps = id == OwnPacks.Medium ? 3
                : id == "backpack_medium" || id == "backpack_large" || id == OwnPacks.Large ? 2 : 0;
            return step <= fabricSteps ? ("kotton_fabric", step)
                : ("printer_plastic", fabricSteps == 0 ? step : Math.Min(5, step - fabricSteps));
        }

        internal static int MaxTabs(string id) => id != null && Tabs.TryGetValue(id,
            out string[] pages) ? pages.Length : 0;
        internal static string NextTab(string id, int extra) => extra >= 0
            && extra < MaxTabs(id) ? Tabs[id][extra] : null;

        internal static bool TabMaterial(string material) =>
            Tabs.Values.Any(pages => Array.IndexOf(pages, material) >= 0);
        internal static int Choose(bool rows, bool width, bool tabs,
            bool stacking) => rows ? 1 : width ? 4 : tabs ? 2 : stacking ? 3 : 0;

        internal static bool ShowStackSize(int level, bool stackingEnabled) => stackingEnabled || level > 0;

        internal const int StackSteps = 4, DefaultStackSize = 5, MaximumStackSize = 99;

        internal static int StackSize(int level, int fullSize)
        {
            int step = StorageRules.Clamp(level, 0, StackSteps);
            int increase = StorageRules.Clamp(fullSize, DefaultStackSize, MaximumStackSize) - 1;
            // Round to the nearest whole item, with halves rounded up.
            return 1 + (step * increase + StackSteps / 2) / StackSteps;
        }

        // Every caller gets an independent recipe, including the mod and its tests.
        internal static int[] Ingredients(int level) =>
            level >= 0 && level < Recipes.Length ? (int[])Recipes[level].Clone() : null;

        internal static int[] Drop(int level, int[] progress, string material)
        {
            int[] recipe = Ingredients(level);
            if (recipe == null || progress == null || progress.Length != Materials.Length)
                return null;
            return UpgradeProgress.Advance(recipe, progress, Materials, material);
        }

        internal static bool Complete(int level, int[] progress) => UpgradeProgress.Complete(Ingredients(level),
            progress);

        internal static int StackLimit(int result, int limit, int already)
        {
            if (result <= 0)
                return result;
            int room = limit - Math.Max(0, already);
            return Math.Max(0, Math.Min(result, room));
        }
    }
}
