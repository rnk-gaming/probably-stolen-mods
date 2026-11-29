using System.Collections.Generic;
using System.Linq;

namespace FaucetUpgrades
{
    // DecodeSaveItem can destroy rejected children, so validate the exact one-item/optional-scanner graph first.
    internal static class BagLayout
    {
        internal static bool Valid(List<SaveItemNode> nodes)
        {
            if (nodes == null || (nodes.Count != 2 && nodes.Count != 3) || nodes.Any(n => n == null)
                || nodes.Count == 3 && nodes.Select(n => n.uuid).Distinct().Count() != nodes.Count)
                return false;
            var bag = nodes[0];
            var item = nodes[1];
            if (!(bag.identifier == "save_bag" && item.identifier != "save_bag"
                && !string.IsNullOrEmpty(item.identifier) && item.unitCount == 1
                && bag.childItems != null && bag.childItems.Count == 1 && bag.childItems[0] == item.uuid
                && bag.childItemInventoryNode != null && bag.childItemInventoryNode.Count == 1
                && bag.childItemInventoryNode[0] == 1))
                return false;
            // Empty legacy items may carry unused inventory numbers. Retain their accepted save format.
            if (nodes.Count == 2)
                return item.childItems == null || item.childItems.Count == 0;
            // The game numbers an item's inventories breadth-first, so the scanner's slot has no fixed number:
            // a tank whose scanner slot is its third inventory saves 2. A number the item lacks loads no scanner.
            var scanner = nodes[2];
            return item.identifier != "kotton_fabric" && item.childItems != null && item.childItems.Count == 1
                && item.childItems[0] == scanner.uuid && item.childItemInventoryNode != null
                && item.childItemInventoryNode.Count == 1 && item.childItemInventoryNode[0] >= 0
                && scanner.identifier == "aquascan" && scanner.unitCount == 1 && Empty(scanner);
        }

        private static bool Empty(SaveItemNode node) => (node.childItems == null || node.childItems.Count == 0)
            && (node.childItemInventoryNode == null || node.childItemInventoryNode.Count == 0);
    }
}
