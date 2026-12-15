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

        internal static string[][] Rows(IEnumerable<string> visible, int filters = 2,
            IEnumerable<string> guests = null)
        {
            var keys = new HashSet<string>(visible);
            var guestKeys = guests?.ToArray() ?? Array.Empty<string>();
            var ordered = Order.Where(keys.Contains).ToList();
            int status = ordered.IndexOf("controls");
            int firstGuest = status < 0 ? ordered.Count : status;
            ordered.InsertRange(firstGuest, guestKeys);
            // Each filter cell counts as a panel width. Wrap only beyond nine equivalent widths.
            int equivalentWidths = ordered.Count + (keys.Contains("filters") ? Math.Max(0, filters - 1) : 0);
            int width = equivalentWidths <= PanelsPerRow ? ordered.Count : ordered.Count / 2;
            // Keep the guest panels and Status together even when the balanced split falls inside the group.
            int groupEnd = firstGuest + guestKeys.Length + (status < 0 ? 0 : 1);
            if (guestKeys.Length != 0 && width > firstGuest && width < groupEnd)
                width = firstGuest > 0 ? firstGuest : groupEnd;
            return ordered.Count == 0 ? Array.Empty<string[]>() : width == ordered.Count
                ? new[] { ordered.ToArray() } : new[] { ordered.Take(width).ToArray(), ordered.Skip(width).ToArray() };
        }
    }
}
