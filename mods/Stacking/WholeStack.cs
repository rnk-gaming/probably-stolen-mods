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
        internal static Func<Type> FindSelectType = () => typeof(ItemSelectHandler);
        internal static Func<FieldInfo[]> FindSelectFields = () => new[]
        {
            AccessTools.Field(typeof(ItemSelectHandler), "current"),
            AccessTools.Field(typeof(ItemSelectHandler), "currentItem")
        };
        private static bool selectLooked;
        private static AccessTools.FieldRef<object> readSelection;
        private static Func<object, GameItem> readSelectedItem;
        internal const int NotDragged = 0, Unknown = -1;
        // The game can need nine attempts. A mod may make success impossible.
        internal const int MaxRefurbishAttempts = 12;

        internal static int Offered(GameItem item, int count)
        {
            int held = Held(item);
            return held == NotDragged ? count : Math.Max(1, Math.Min(held, count));
        }

        internal static bool IsRefurbishing(GameItem source, GameItem target) =>
            source?.identifier == "gun_part" && WeaponStacks.IsWeapon(target);

        internal static bool Pourable(GameItem source, GameItem target) =>
            source != null && (source.unitCount > 1 || TargetStackRepeat.Repeating)
            && source.identifier == target.identifier && source != target
            && GameShape.PourReady && Rules.HasUseCount(source) && Rules.HasUseCount(target)
            && Rules.StoredTag(source.modifiedState, UseCountHelper.USE_COUNT_TRANSFERABLE_BOOL)?.GetBool() == true;

        internal static void CaptureRefurbish(Use use, GameItem target)
        {
            if (running || use == null || use.TargetOnly)
                return;
            // A failed read allows only the first use. Target can clear the drag before the finalizer runs.
            use.Held = Unknown;
            use.Refurbish = IsRefurbishing(use.Stack, target);
            use.Held = use.Refurbish ? Held(use.Stack) : null;
        }

        internal static bool Selected(GameItem source)
        {
            try
            {
                LookForSelection();
                object selection = readSelection?.Invoke();
                return selection != null && ReferenceEquals(readSelectedItem(selection), source);
            }
            catch (Exception error)
            {
                readSelection = null;
                readSelectedItem = null;
                EngineRules.Fault("reading the selected item", error);
                return false;
            }
        }

        internal static bool SelectionFits(Type type, FieldInfo current, FieldInfo item) =>
            type != null && type.IsClass && !type.ContainsGenericParameters
                && current != null && current.DeclaringType == type && current.IsPublic && current.IsStatic
                && current.FieldType == type && item != null && item.DeclaringType == type
                && item.IsPrivate && !item.IsStatic && item.FieldType == typeof(GameItem);

        private static void LookForSelection()
        {
            if (selectLooked)
                return;
            selectLooked = true;
            readSelection = null;
            readSelectedItem = null;
            Type type = FindSelectType();
            FieldInfo[] fields = FindSelectFields();
            FieldInfo current = fields?[0], item = fields?[1];
            if (!SelectionFits(type, current, item))
            {
                EngineRules.Reject("select fields", "the game's select handler is laid out differently; "
                    + "a selected item is used once on a target stack.");
                return;
            }
            readSelectedItem = LocalMods.CachedFieldReader.Instance<object, GameItem>(item);
            readSelection = LocalMods.CachedFieldReader.Static<object>(current);
        }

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
                    EngineRules.Reject("drag fields", "the game's drag handler is laid out differently; "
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

        internal static Exception Run(GameItem stack, GameItem target, Use use)
        {
            if (!Runtime.Own || EngineRules.IsCard(stack) || running || !EngineRules.On
                || stack == null || target == null || use.Count < 2)
                return null;
            // Hypertech stores each charge. An idle machine would just waste the next booster.
            if (stack.identifier == "turbo_booster" && !MachineTurboBoosterAdv.CanFeedHypertech(target))
                return null;
            if (OneUnit.Current != null)
                return null; // An outer use decides which units follow.
            running = true;
            stopped = false;
            try
            {
                int held = use.Held ?? Held(stack);
                if (held < 0)
                    return null;
                int count = held > 0 ? Math.Min(held, use.Count) : use.Count;
                int attempts = (use.Refurbish ? Math.Min(count, MaxRefurbishAttempts) : count) - 1;
                for (int i = 0; i < attempts; i++)
                {
                    if (Stop(stack, target, use.Home))
                        break;
                    try
                    {
                        if (!RunBehaviours(stack, target))
                            break;
                    }
                    catch (Exception error) { return error; }
                    if (Stop(stack, target, use.Home))
                        break;
                    try
                    {
                        if (Allowed(stack, target))
                            Drop(stack, target);
                        else if (use.Refurbish)
                            break;
                    }
                    catch (Exception error) { return error; }
                }
            }
            finally
            {
                running = false;
            }
            return null;
        }

        internal static bool RunBehaviours(GameItem stack, GameItem target)
        {
            if (!Allowed(stack, target))
                return false;
            Behaviours(stack, target);
            return true;
        }

        private static bool Stop(GameItem stack, GameItem target, GameInventory home) =>
            stopped || Gone(stack) || Gone(target) || stack.unitCount < 1
                || (home != null && !ReferenceEquals(stack.parentInventory, home));
    }
}
