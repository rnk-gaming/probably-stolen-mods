using System;

namespace Stacking
{
    // Fitting, equipping and disassembly need a reserved place before the action.
    // Ordinary uses place the unused units afterwards.
    internal static class UseRest
    {
        [ThreadStatic] internal static GameItem PourSupply;

        // Keep the split object visible to the caller's recovery even if copying the state fails.
        internal static void Split(Use use, int count, out GameItem part)
        {
            GameItem item = use.Stack;
            int total = item.unitCount;
            part = OneUnit.Split(item, count);
            if (part == null || ReferenceEquals(part, item) || part.parentInventory != null
                || part.unitCount != count || item.unitCount != total - count || part.identifier != item.identifier)
                throw new InvalidOperationException("The use split did not preserve the count.");
            // Economy has already divided the purchase price. Keep its share across the state copy.
            int? share = PaidPrice.Read(part);
            use.Before.Apply(part);
            PaidPrice.Set(part, share);
        }

        internal static void Separate(Use use, int count)
        {
            if (count < 1)
                return;
            GameItem item = use.Stack, rest = null;
            int total = item.unitCount, placed = 0;
            bool placing = false;
            try
            {
                Split(use, count, out rest);
                placing = true;
                int left = Place(use, rest, count, ref placed);
                if (left == 0 && rest.parentInventory != null
                    && (rest.unitCount == count || TargetFrames.Current?.PourSplits != null))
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

        // Keep a reusable supply identifiable for the next pour. If the only room was in a neighbour,
        // honour that offer and stop before taking units from the neighbour.
        private static int Place(Use use, GameItem rest, int count, ref int placed)
        {
            if (TargetFrames.Current is not { Pour: true } frame || frame.Source != use.Stack
                || (frame.PlayerUnits < 2 && !TargetStackRepeat.Repeating) || !TargetStackRepeat.CanPourAgain(frame))
                return RestGuard.PlaceRest(use.Home, rest, count, out placed);

            GameItem outer = PourSupply;
            try
            {
                PourSupply = rest;
                count = RestGuard.PlaceRest(use.Home, rest, count, out placed);
            }
            finally { PourSupply = outer; }
            if (count == 0)
                return 0;
            int extra = 0;
            try
            { return RestGuard.PlaceRest(use.Home, rest, count, out extra); }
            finally { placed += extra; }
        }

        // Recheck the exact offer. A fresh search could merge back into the weapon being fitted
        // or put its remainder in the space needed for the new barrel.
        internal static bool PlaceReserved(GameItem rest, int count, SlotMarker reserved)
        {
            SlotMarker slot = reserved.targetItem != null ? reserved.targetItem.GetStackSlot(rest)
                : reserved.inventory.TryInventorySlot(rest, count, reserved.itemGridShape, rest.modifiedState);
            return slot != null && slot.targetItem == reserved.targetItem && slot.numTransfer >= count
                && rest.MaxNumRemove() >= count && slot.TryAcceptOnce(count) == count
                && (rest.unitCount == 0 || rest.parentInventory != null);
        }
    }
}
