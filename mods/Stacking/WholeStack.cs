using System;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Like a multiple selection, a stack gets one ordinary target attempt per unit.
    // Stop when the target vanishes, the stack moves or the next attempt is refused.
    internal static class WholeStack
    {
        internal static Func<GameItem, GameItem, bool> Allowed =
            (source, target) => source.MayTarget(target) && source.CanTarget(target);
        internal static Action<GameItem, GameItem> Behaviours =
            (source, target) => ItemBehaviourManager.current?.Target(source, target);
        internal static Action<GameItem, GameItem> Drop = (source, target) => source.Target(target);
        internal static Func<GameItem, bool> Gone = ItemAccess.Gone;
        internal static Func<GameItem, int> Held = HeldByDrag;
        private static bool running;
        private static bool stopped;
        private static bool dragLooked;
        private static Func<ItemMouseDragHandler, GameItem> readItem;
        private static Func<ItemMouseDragHandler, int> readAmount;
        internal const int NotDragged = 0, Unknown = -1;

        internal static void StopAfterUse()
        {
            if (running)
                stopped = true;
        }

        // A partial drag must never use more units than the player is holding. If the
        // handler cannot be read, only the first unit is allowed through.
        private static int HeldByDrag(GameItem stack)
        {
            ItemMouseDragHandler drag = ItemMouseDragHandler.current;
            if (drag == null || !drag.IsDraggingItem)
                return NotDragged;
            LookForDrag();
            if (readItem == null || readAmount == null)
                return Unknown;
            if (!ReferenceEquals(readItem(drag), stack))
                return NotDragged;
            int amount = readAmount(drag);
            return amount > 0 ? amount : Unknown;
        }

        private static void LookForDrag()
        {
            if (dragLooked)
                return;
            try
            {
                FieldInfo dragItem = AccessTools.Field(typeof(ItemMouseDragHandler), "currentItem");
                FieldInfo dragAmount = AccessTools.Field(typeof(ItemMouseDragHandler), "currentRemove");
                if (dragItem == null || dragAmount == null || dragAmount.FieldType != typeof(int)
                    || !typeof(GameItem).IsAssignableFrom(dragItem.FieldType))
                {
                    EngineRules.Report("drag fields", "the game's drag handler is laid out differently; "
                        + "a dragged stack is used one unit per drop.");
                    return;
                }
                var item = LocalMods.CachedFieldReader.Instance<ItemMouseDragHandler, GameItem>(dragItem);
                var amount = LocalMods.CachedFieldReader.Instance<ItemMouseDragHandler, int>(dragAmount);
                readItem = item;
                readAmount = amount;
            }
            catch (Exception error)
            {
                readItem = null;
                readAmount = null;
                EngineRules.Fault("reading the drag fields", error);
            }
            finally
            {
                dragLooked = true;
            }
        }

        // Count and home describe the stack before its first target attempt.
        internal static void Run(GameItem stack, GameItem target, int count, GameInventory home)
        {
            if (!Runtime.Own || EngineRules.IsCard(stack) || running || !EngineRules.On
                || stack == null || target == null || count < 2)
                return;
            if (OneUnit.Current != null)
                return; // An outer use decides which units follow.
            running = true;
            stopped = false;
            try
            {
                int held = Held(stack);
                if (held < 0)
                    return;
                int attempts = (held > 0 ? Math.Min(held, count) : count) - 1;
                for (int i = 0; i < attempts; i++)
                {
                    if (Stop(stack, target, home) || !Allowed(stack, target))
                        break;
                    Behaviours(stack, target);
                    if (Stop(stack, target, home))
                        break;
                    if (Allowed(stack, target))
                        Drop(stack, target);
                }
            }
            finally
            {
                running = false;
            }
        }

        private static bool Stop(GameItem stack, GameItem target, GameInventory home) =>
            stopped || Gone(stack) || Gone(target) || stack.unitCount < 1
                || (home != null && !ReferenceEquals(stack.parentInventory, home));
    }
}
