using System;
using System.Collections.Generic;

namespace Stacking
{
    // Share reservations across destinations and both sides of a use without moving goods.
    internal static class RestSpace
    {
        // TryAcceptAll stops after forty placement attempts at a destination.
        private const int MaxPlacements = 40;

        internal static int Count(GameInventory inventory, GameItem item, int needed, GameItem other,
            List<SlotMarker> reserved) => Reserve(inventory, item, needed, other, reserved, Runtime.Own);

        internal static int Reserve(GameInventory inventory, GameItem item, int needed, GameItem other,
            List<SlotMarker> reserved, bool merge)
        {
            SlotMarker first = inventory.TryFindOneValidInventorySlot(item);
            if (first == null)
                return 0;
            GridShape used = first.inventory == item.parentInventory ? item.modifiedShape : null;
            int free = FirstOffer(first, item, other, used, reserved, needed, merge);
            if (free == needed || first.inventory != inventory || item.modifiedShape == null)
                return free;

            var (width, height) = inventory switch
            {
                GameGridInventory grid => (grid.inventoryShape.width, grid.inventoryShape.height),
                GameGridScrollableInventory scroll => (scroll.width, scroll.height),
                _ => (0, 0)
            };
            if (width == 0 || height == 0)
                return free;

            // The first search orders the neighbours and offers merges before empty cells.
            // Economy switches merging off for the entire placement of a remainder.
            int placements = free > 0 ? 1 : 0;
            if (merge && first.targetItem != null)
                foreach (GameItem target in inventory.childItems)
                {
                    if (target == item || target == other || target == first.targetItem || !item.MayStack(target))
                        continue;
                    int room = MergeRoom(target, reserved, needed - free);
                    if (room <= 0)
                        continue;
                    free += room;
                    if (++placements == MaxPlacements || free == needed)
                        return free;
                }

            return free + EmptyCells(inventory, item, needed - free, width, height, used, reserved,
                MaxPlacements - placements);
        }

        private static int FirstOffer(SlotMarker slot, GameItem item, GameItem other, GridShape used,
            List<SlotMarker> reserved, int needed, bool merge)
        {
            if (slot.targetItem != null)
            {
                if (!merge || slot.targetItem == item || slot.targetItem == other)
                    return 0;
                // The first offer is capped by the donor's count. Earlier reservations
                // come out of the receiver's actual capacity.
                return MergeRoom(slot.targetItem, reserved, Math.Min(slot.numTransfer, needed));
            }
            if (slot.inventory == item.parentInventory && slot.inventory is GameSlotInventory)
                return 0;
            if (slot.itemGridShape == null || Occupied(slot.inventory, slot.itemGridShape, used, reserved))
                return 0;
            reserved.Add(slot);
            return Math.Clamp(slot.numTransfer, 0, needed);
        }

        private static int MergeRoom(GameItem target, List<SlotMarker> reserved, int needed)
        {
            int room = target.MaxNumAdd();
            foreach (SlotMarker slot in reserved)
                if (slot.targetItem == target)
                    room -= slot.numTransfer;
            int take = Math.Clamp(room, 0, needed);
            if (take > 0)
                reserved.Add(new SlotMarker { targetItem = target, numTransfer = take });
            return take;
        }

        private static int EmptyCells(GameInventory inventory, GameItem item, int needed, int width, int height,
            GridShape used, List<SlotMarker> reserved, int attempts)
        {
            int free = 0;
            var shape = new GridShapeBuilder(item.modifiedShape);
            // The game searches from orientation zero in descending order, then repeats with the shape flipped.
            for (int facing = 0; facing < 8; facing++)
            {
                shape.SetFlipped(facing >= 4).SetOrientation(-facing);
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        GridShape position = shape.SetPosition(x, y);
                        if (Occupied(inventory, position, used, reserved))
                            continue;
                        SlotMarker slot = inventory.TryInventorySlot(item, needed - free, position, item.modifiedState);
                        if (slot == null || slot.targetItem != null || slot.numTransfer <= 0)
                            continue;
                        free += Math.Min(needed - free, slot.numTransfer);
                        // The search reuses its builder at the next position.
                        slot.itemGridShape = position.Clone();
                        reserved.Add(slot);
                        if (free == needed || --attempts == 0)
                            return free;
                    }
            }
            return free;
        }

        private static bool Occupied(GameInventory inventory, GridShape position, GridShape used,
            List<SlotMarker> reserved)
        {
            if (used != null && position.Intersects(used))
                return true;
            foreach (SlotMarker slot in reserved)
                if (slot.inventory == inventory && slot.targetItem == null
                    && (inventory is GameSlotInventory || position.Intersects(slot.itemGridShape)))
                    return true;
            return false;
        }
    }
}
