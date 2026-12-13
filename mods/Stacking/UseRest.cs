using System;

namespace Stacking
{
    // Split only at settlement, keeping the handler's item and the original state
    // of every unused unit. Placement is shared with the other remainder rules.
    internal static class UseRest
    {
        internal static void Separate(Use use, int count)
        {
            if (count < 1)
                return;
            GameItem item = use.Stack, rest = null;
            int total = item.unitCount, placed = 0;
            bool placing = false;
            try
            {
                rest = OneUnit.Split(item, count);
                if (rest == null || ReferenceEquals(rest, item) || rest.parentInventory != null
                    || rest.unitCount != count || item.unitCount != total - count
                    || rest.identifier != item.identifier)
                    throw new InvalidOperationException("The use split did not preserve the count.");
                use.Before.Apply(rest);
                placing = true;
                int left = RestGuard.PlaceRest(use.Home, rest, count, out placed);
                if (left == 0 && rest.parentInventory != null && rest.unitCount == count)
                    use.Rest = rest;
                if (left > 0)
                {
                    RestGuard.ReturnToStack(item, rest, left);
                    EngineRules.Report("use no room:" + item.identifier, item.identifier + ": " + left
                        + (item.parentInventory == null
                            ? " unused units found no room and are lost with the item, "
                                + "which the game took out of its inventory."
                            : " unused units found no room and stayed on the used item; "
                                + "they share its change or move."));
                }
            }
            catch
            {
                RestGuard.RestoreSplit(item, rest, total, placed, placing, "use");
                throw;
            }
        }
    }
}
