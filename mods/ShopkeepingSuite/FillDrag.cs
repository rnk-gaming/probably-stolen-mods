using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    // Mirrors Stacking/WholeStack's reader; move to Shared when Stacking is next changed.
    internal static class FillDrag
    {
        internal static Func<ItemMouseDragHandler> Current = () => ItemMouseDragHandler.current;
        internal static Func<ItemMouseDragHandler, bool> Dragging = drag => drag.IsDraggingItem;
        internal static Func<string, FieldInfo> Lookup = name => AccessTools.Field(typeof(ItemMouseDragHandler), name);
        private static Func<ItemMouseDragHandler, GameItem> readItem;
        private static Func<ItemMouseDragHandler, int> readAmount;
        private static bool looked;

        internal static int Held(GameItem stack)
        {
            try
            {
                ItemMouseDragHandler drag = Current();
                if (drag == null || !Dragging(drag))
                    return 0;
                LookForDrag();
                if (readItem == null || readAmount == null)
                    return -1;
                if (!ReferenceEquals(readItem(drag), stack))
                    return 0;
                int amount = readAmount(drag);
                if (amount > 0)
                    return amount;
                throw new InvalidOperationException("The dragged bottle count is unreadable.");
            }
            catch (Exception error)
            {
                SuiteMod.Fault("reading held bottles; using one bottle per drop", error);
                return -1;
            }
        }

        private static void LookForDrag()
        {
            if (looked)
                return;
            looked = true;
            if (!MemberShape.Member(AccessTools.Field(typeof(ItemMouseDragHandler), "current"),
                typeof(ItemMouseDragHandler), true)
                || !MemberShape.Property(AccessTools.Property(typeof(ItemMouseDragHandler), "IsDraggingItem"),
                    typeof(bool), false, true, true))
                throw new InvalidOperationException("The game's drag accessors have changed.");
            FieldInfo item = Lookup("currentItem"), amount = Lookup("currentRemove");
            if (item == null || amount == null || item.IsStatic || amount.IsStatic
                || amount.FieldType != typeof(int) || !typeof(GameItem).IsAssignableFrom(item.FieldType))
                throw new InvalidOperationException("The game's drag fields have changed.");
            var itemReader = CachedFieldReader.Instance<ItemMouseDragHandler, GameItem>(item);
            var amountReader = CachedFieldReader.Instance<ItemMouseDragHandler, int>(amount);
            readItem = itemReader;
            readAmount = amountReader;
        }
    }
}
