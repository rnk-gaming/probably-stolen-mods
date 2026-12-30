using System;
using System.Globalization;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class MachineStorage
    {
        private static string Describe(MachineSizes current, int[][] basis, StorageSize extra, bool complete)
        {
            StorageSize first = complete ? TargetSize(basis[0], current[0], extra) : current[0];
            string text = first.Width + "x" + first.Height;
            for (int i = 1; i < current.Length; i++)
            {
                StorageSize size = complete ? TargetSize(basis[i], current[i], extra) : current[i];
                text = TextTable.Get(TextKeys.TooltipGrids, text, size.Width, size.Height);
            }
            return text;
        }

        private static string DescribeLimit(int[][] basis)
        {
            string text = basis[0][2] + "x" + basis[0][3];
            for (int i = 1; i < basis.Length; i++)
                text = TextTable.Get(TextKeys.TooltipGrids, text, basis[i][2], basis[i][3]);
            return text;
        }

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            try
            {
                if (item == null || !Supported(item.identifier))
                    return;
                if (CompactorStoragePatch.Tool(item.identifier)
                    && (!CompactorStoragePatch.Ready || !On(item.identifier)))
                    return;
                if (Water(item.identifier))
                {
                    AddWaterTooltip(builder, item);
                    return;
                }
                int[][] basis = Machines[item.identifier];
                MachineSizes current = Current(item, basis);
                if (current.Length == 0)
                    return;
                bool complete = Complete(item);
                StorageSize extra = complete ? Adopt(item, basis, current) : default;
                StorageSize first = complete ? TargetSize(basis[0], current[0], extra)
                    : current[0];
                string detail = !complete ? TextTable.Get(TextKeys.TooltipMachineFirst)
                    : !StorageRules.NextBayDimensions(basis[0][0], basis[0][1], basis[0][2], basis[0][3], first).Exists
                        ? TextTable.Get(TextKeys.TooltipLimit) : TextTable.Get(TextKeys.TooltipNextIngot);
                detail = WhenOff(item.identifier, detail);
                // Incomplete machines show their real smaller grid, without adoption.
                string size = Describe(current, basis, extra, complete);
                Storage.Line(builder, TextTable.Get(TextKeys.TooltipMachine, size, DescribeLimit(basis), detail));
            }
            catch (Exception error) { Storage.Fault("machine storage tooltip", error); }
        }

        private static void AddWaterTooltip(RichTextBuilder builder, GameItem item)
        {
            int capacity = WaterCapacity(item), level = AdoptWater(item, capacity);
            string detail = level >= WaterLimit ? TextTable.Get(TextKeys.TooltipLimit)
                : TextTable.Get(TextKeys.TooltipNextIngot);
            Storage.Line(builder, TextTable.Get(TextKeys.TooltipWater,
                (capacity / 1000000m).ToString("0.######", CultureInfo.InvariantCulture),
                WhenOff(item.identifier, detail)));
        }

        // A switched-off machine keeps its size and refuses the next step, as bays and crates say.
        private static string WhenOff(string id, string detail)
            => On(id) ? detail : TextTable.Get(TextKeys.TooltipDisabled, detail);
    }
}
