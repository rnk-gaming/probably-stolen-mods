using System;

namespace Backpacks
{
    internal enum BackpackSource { Jackson, Dump, Sellers }

    // All chances are integers per ten thousand. Only Jackson has day gates.
    internal static class BackpackSourceRules
    {
        internal static readonly string[] Items = { "fanny_pack", "satchel", "kids_backpack", "backpack_small",
            "backpack_medium", "backpack_large", OwnPacks.Medium, OwnPacks.Large };
        // Searches are frequent, so extra bags at the Dumping Grounds and sellers
        // are rare. The game gives only the first Satchel and Kid's Backpack there.
        private static readonly int[,] Chances = { {1500,20,50}, {1000,15,40}, {0,10,20}, {800,5,20},
            {400,0,10}, {200,0,5}, {200,2,3}, {100,1,2} };
        private static readonly int[] Days = { 0, 0, 0, 0, 13, 31, 20, 40 };
        internal static int FromDay(int row) => Days[row];

        // The game offers a toolbox only at Dr. Jackson while none is owned.
        // One scavenger seller in a hundred brings an extra worn one.
        internal const int ToolboxChance = 100;
        internal static bool Toolbox(bool enabled, int roll) => enabled && roll >= 1 && roll <= ToolboxChance;

        internal static int Chance(int row, BackpackSource source, int scale, int day, bool ownPacks)
        {
            if (row < 0 || row >= Items.Length || source < BackpackSource.Jackson || source > BackpackSource.Sellers
                || (row >= 6 && !ownPacks) || (source == BackpackSource.Jackson && day < Days[row]))
                return 0;
            return Chances[row, (int)source] * Math.Max(0, Math.Min(300, scale)) / 100;
        }
    }
}
