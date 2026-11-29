namespace FaucetUpgrades
{
    internal static class SlotPolicy
    {
        internal static bool Restorable(string kind, string id, int units, Container item)
        {
            if (item == null || !item.Owned || item.Flagged || units != 1)
                return false;
            if (kind == "prefilter")
                return id == "kotton_fabric" && !item.HoldsItems;
            if (kind == "uv" || kind == "scanner")
                return !item.HoldsItems && id == (kind == "uv" ? "uv_filter" : "aquascan");
            if (SlotLayout.IsFilter(kind))
                return item.WaterFilter && !item.HoldsItems && id != "uv_filter"
                    && id != "portable_water_purifier";
            if (!SlotRules.WaterContainer(item))
                return false;
            string tank = WasteTank(kind);
            if (kind == "container")
                return true;
            if (tank == null)
                return false;
            foreach (var part in item.Contents)
                if (part.Value > 0 && !TankRules.Contains(tank, part.Key))
                    return false;
            return true;
        }

        internal static bool Accept(string kind, string id, int units, Container item,
            bool ready, bool window, bool panel)
        {
            if (!ready || !window || !panel || !Restorable(kind, id, units, item))
                return false;
            string tank = WasteTank(kind);
            return tank == null || TankRules.Accepts(tank, item);
        }

        internal static bool AcceptDrop(string kind, string id, int units, Container item,
            bool ready, bool window, bool panel) =>
            units >= 1 && (units == 1 || item != null && !item.HoldsItems
                && (!item.LiquidContainer || Rules.Total(item.Contents) == 0))
            && Accept(kind, id, 1, item, ready, window, panel);

        internal static string WasteTank(string slot) => slot == "sludge_container" ? "sludge"
            : slot == "mineral_container" ? "mineral" : null;
        internal static bool IsContainer(string slot) => slot == "container" || WasteTank(slot) != null;
    }
}
