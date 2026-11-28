using System;
using System.Collections.Generic;

namespace Backpacks
{
    // Rules accept only captured values and replaceable boundaries.
    internal static class DropRules
    {
        internal static IEnumerable<T> PageItems<T>(T root, Func<T, IEnumerable<T>> children, Func<T, bool> item,
            Func<T, bool> grid) where T : class
        {
            foreach (T page in PocketRules.Pages(root, children, item, grid))
            {
                IEnumerable<T> direct = children(page);
                if (direct != null)
                    foreach (T child in direct)
                        if (child != null && item(child))
                            yield return child;
            }
        }

        internal static bool Run(GameItem[] items, string[] ids,
            Func<string, IEnumerable<GameItem>> contents, Func<GameItem, bool> usable,
            Func<GameItem, int> needed, Func<GameItem, bool> apply, Func<bool> more,
            Func<string, bool> donor)
        {
            bool any = false;
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (id == null || !seenIds.Add(id))
                    continue;
                var payers = new List<GameItem>();
                var seen = new HashSet<GameItem>();
                for (int j = 0; j < items.Length; j++)
                    if (ids[j] == id && items[j] != null && seen.Add(items[j]))
                        payers.Add(items[j]);
                // A Compartment donor must be the bag actually dropped.
                if (!donor(id))
                    foreach (GameItem item in contents(id))
                        if (item != null && seen.Add(item))
                            payers.Add(item);
                GameItem first = FirstUsable(payers, usable);
                if (first == null)
                    continue;
                // Kept Tinkerer units pay too. Bound payments by the pending
                // ingredient, not by changes in the payer's count.
                int cap = needed(first);
                for (int n = 0; n < cap; n++)
                {
                    GameItem payer = FirstUsable(payers, usable);
                    if (payer == null || !apply(payer))
                        break;
                    any = true;
                    if (!more())
                        break;
                }
            }
            return any;
        }
        private static GameItem FirstUsable(List<GameItem> payers, Func<GameItem, bool> usable)
        {
            foreach (GameItem payer in payers)
                if (usable(payer))
                    return payer;
            return null;
        }
    }
}
