using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal bool Fetching => fetching;

        internal string SlotReasons(GameItem item, SlotPort port)
        {
            var reasons = new List<string>();
            DescribeAvailability(reasons);
            string key = port.Key;
            if (port.AttachmentFailed || port.CanAdd == null)
                reasons.Add("the slot is unavailable");
            if (Window == null || port.Panel == null || port.Panel.isHidden || !port.Drawn)
                reasons.Add("the slot is closed");
            if (!SlotLayout.Open(key, Record.State?.Level ?? 0))
                reasons.Add("this slot needs a higher faucet level");
            if (Archive.Restoring)
                reasons.Add("the slots are being restored");
            if (Archive.Failed.Contains(key)
                || Record.State?.Slots.TryGetValue(key, out var saved) == true && (!saved.Probed || saved.Blocked))
                reasons.Add("the saved item in the slot could not be read");
            if (item.unitCount > 1 && !FaucetShapes.SplitFits())
                reasons.Add("a single unit could not be separated from this stack");
            DescribeSlotItem(key, item.identifier, item.unitCount, GameAccess.Describe(item), reasons);
            return DropRefusals.Join(reasons);
        }

        private static void DescribeSlotItem(string key, string id, int units, Container item, List<string> reasons)
        {
            if (units < 1)
                reasons.Add("the dropped item has no unused units");
            if (!item.Owned)
                reasons.Add("the dropped item is not owned");
            if (item.Flagged)
                reasons.Add("the dropped item can be flagged as contraband");
            bool container = SlotPolicy.IsContainer(key);
            if (item.HoldsItems && (!container || !item.SafeScanner || units > 1))
                reasons.Add("the dropped item still contains items");
            if (units > 1 && item.LiquidContainer && Rules.Total(item.Contents) != 0)
                reasons.Add("a stack must be empty before fitting a single container");
            if (container)
                DescribeContainer(key, item, reasons);
            else if (key == "prefilter" && id != "kotton_fabric")
                reasons.Add("the Kotton pre-filter slot takes Kotton Fabric");
            else if (key == "uv" && id != "uv_filter")
                reasons.Add("the UV light slot takes a UV Filter");
            else if (key == "scanner" && id != "aquascan")
                reasons.Add("the Water scanner slot takes an AquaScan");
            else if (SlotLayout.IsFilter(key) && (!item.WaterFilter || id is "uv_filter" or "portable_water_purifier"))
                reasons.Add("the Filter slot takes an ordinary water filter");
            else if (key is not ("prefilter" or "uv" or "scanner") && !SlotLayout.IsFilter(key))
                reasons.Add("the slot does not take this item");
        }

        private static void DescribeContainer(string key, Container item, List<string> reasons)
        {
            if (!item.LiquidContainer)
            {
                reasons.Add("this slot takes a liquid container");
                return;
            }
            string tank = SlotPolicy.WasteTank(key);
            if (item.Capacity <= 0 || !TankRules.Total(item.Contents, out long held) || held > item.Capacity)
                reasons.Add("the container's capacity or contents could not be read");
            else if (tank != null && TankRules.Full(held, item.Capacity))
                reasons.Add("the waste container is full");
            if (tank == null)
                return;
            if (item.DrawsFromTarget)
                reasons.Add("a dropper cannot collect from this waste slot");
            if (item.Contents.Any(part => part.Value > 0 && !TankRules.Contains(tank, part.Key)))
                reasons.Add("the container already holds a different liquid");
        }
    }
}
