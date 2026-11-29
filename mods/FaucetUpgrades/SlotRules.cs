namespace FaucetUpgrades
{
    internal static class SlotRules
    {
        internal static bool Filter(int stage, int level, Filter filter,
            bool owned = true, bool flagged = false, bool holdsItems = false)
        {
            if (filter == null || !owned || flagged || holdsItems
                || level < 1 || filter.Id == "portable_water_purifier")
                return false;
            if (stage == 1)
                return filter.Id == "kotton_fabric";
            if (stage == 2)
                return level >= 2 && filter.WaterFilter && filter.Id != "uv_filter";
            return stage == 4 && level >= 3 && filter.Id == "uv_filter";
        }

        internal static bool WaterContainer(Container container) =>
            container != null && container.Owned && container.LiquidContainer
            && !container.Flagged && (!container.HoldsItems || container.SafeScanner) && container.Capacity > 0
            && TankRules.Total(container.Contents, out long held) && held <= container.Capacity;
    }
}
