using System;
using System.Collections.Generic;
using System.Linq;

namespace FaucetUpgrades
{
    // Separate horizontal stacks keep each panel's natural width, including on the second row.
    internal static class WindowLayout
    {
        internal const int PanelsPerRow = 9;
        internal static readonly string[] Order =
        {
            "prefilter", "filters", "uv", "container", "scanner",
            "sludge_container", "mineral_container", "core", "controls", "note"
        };

        internal static string[][] Rows(int level) => Rows(Order.Where(key =>
            key == "core" || key == "controls" || key == "note"
            || (key == "filters" ? level >= 2 : SlotLayout.Open(key, level))), Rules.FilterSlots(level));

        internal static string[][] Rows(IEnumerable<string> visible, int filters = 2)
        {
            var keys = new HashSet<string>(visible);
            var ordered = Order.Where(keys.Contains).ToArray();
            // Each filter cell counts as a panel width. Wrap only beyond nine equivalent widths.
            bool oneRow = ordered.Length + (keys.Contains("filters") ? Math.Max(0, filters - 1) : 0) <= PanelsPerRow;
            int width = oneRow ? ordered.Length : ordered.Length / 2;
            return ordered.Length == 0 ? new string[0][] : oneRow
                ? new[] { ordered } : new[] { ordered.Take(width).ToArray(), ordered.Skip(width).ToArray() };
        }
    }
}
