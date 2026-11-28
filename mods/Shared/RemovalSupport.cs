using System;
using System.Collections.Generic;

namespace LocalMods
{
    internal static class RemovalTextKeys
    {
        // Each linking mod includes these in its TextKeys and its own English table.
        internal const string RemovalOption = "removal_option";
        internal const string RemovalOptionDesc = "removal_option_desc";
        internal const string RemovalNoRun = "removal_no_run";
        internal const string RemovalReturn = "removal_return";
        internal const string RemovalEmptyWalk = "removal_empty_walk";
        internal const string RemovalSafe = "removal_safe";
        internal const string RemovalFailed = "removal_failed";
        internal const string RemovalContainer = "removal_container";
        internal const string RemovalLocationUnknown = "removal_location_unknown";
        internal const string RemovalParentContainer = "removal_parent_container";
        internal const string RemovalInventory = "removal_inventory";
        internal const string RemovalInspectFailed = "removal_inspect_failed";
        internal const string RemovalPackUnknown = "removal_pack_unknown";
        internal const string RemovalPackContents = "removal_pack_contents";
        internal const string RemovalPackEmpty = "removal_pack_empty";
        internal const string RemovalContainerUnknown = "removal_container_unknown";
        internal const string RemovalContainerCount = "removal_container_count";
        internal const string RemovalTotalUnknown = "removal_total_unknown";
        internal const string RemovalTotal = "removal_total";
        internal const string RemovalTitle = "removal_title";
    }

    internal sealed class RemovalPage
    {
        internal int BaseWidth, BaseHeight, Width, Height;
        internal bool Added;
        // Position, extent and object count include the contents of a nested bag.
        internal int[][] Items = Array.Empty<int[]>();
    }

    internal sealed class RemovalContainer
    {
        internal string Name, Location;
        internal bool All;
        internal int SlotItems;
        internal RemovalPage[] Pages = Array.Empty<RemovalPage>();
        internal int[] AffectedIds;
    }

    internal static class RemovalRules
    {
        internal static bool Affected(bool all, RemovalPage page, int[] item) =>
            all || page.Added || item[0] < 0 || item[1] < 0
            || (long)item[0] + item[2] > page.BaseWidth || (long)item[1] + item[3] > page.BaseHeight;

        internal static long Total(IEnumerable<RemovalContainer> containers)
        {
            var ids = new HashSet<int>();
            long unnumbered = 0;
            foreach (RemovalContainer container in containers)
            {
                long count = Count(container);
                if (count < 0)
                    continue;
                if (container.AffectedIds == null)
                    unnumbered += count + (container.All ? 1 : 0);
                else
                    foreach (int id in container.AffectedIds)
                        ids.Add(id);
            }
            return unnumbered + ids.Count;
        }

        // -1 means cannot tell. Widen arithmetic before adding coordinates.
        internal static long Count(RemovalContainer container)
        {
            if (container == null || container.Pages == null || container.Pages.Length == 0 || container.SlotItems < 0)
                return -1;
            long total = container.SlotItems;
            foreach (RemovalPage page in container.Pages)
            {
                if (page == null || page.Items == null || page.Width <= 0 || page.Height <= 0
                    || (!container.All && !page.Added && (page.BaseWidth <= 0 || page.BaseHeight <= 0)))
                    return -1;
                foreach (int[] item in page.Items)
                {
                    if (item == null || item.Length != 5 || item[2] <= 0 || item[3] <= 0 || item[4] <= 0)
                        return -1;
                    if (Affected(container.All, page, item))
                        total += item[4];
                }
            }
            return total;
        }
    }
}
