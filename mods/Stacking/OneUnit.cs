using System;

namespace Stacking
{
    internal sealed class Use
    {
        internal GameItem Stack;
        internal int Count;
        internal bool Consumed;
        internal GameInventory Home;
        internal Use Outer;
        internal UnitState Before;
        internal bool Changed;
        internal Use TargetUse;
        internal GameItem Rest;
        internal bool TargetOnly;

        internal bool StopsTarget => Changed || (TargetUse != null && (TargetUse.Changed || TargetUse.Consumed));
        // The caller identifies whether this is a drop or a slot activation.
        internal bool OnTarget;
        internal bool OnActivation;
    }

    internal static class OneUnit
    {
        internal static Use Current;
        [ThreadStatic] private static GameItem separating;
        [ThreadStatic] private static GameItem completing;
        internal static Func<GameItem, int, GameItem> Split = (item, count) => item.GetSplitItem(count);
        internal static Action<GameInventory, GameItem> Accept =
            (inventory, item) => GraphUtils.TryAcceptAll(inventory, item);
        internal static Action<GameItem> Destroy = ItemAccess.Destroy;

        internal static Use Begin(GameItem source)
        {
            if (PackedMaterials.IsPack(source) || InUse(source) || !EngineRules.IsStack(source))
                return null;
            Use use = new Use
            {
                Stack = source,
                Count = source.unitCount,
                Home = source.parentInventory,
                Outer = Current,
                Before = new UnitState(source, true)
            };
            source.unitCount = 1;
            Current = use;
            return use;
        }

        internal static bool InUse(GameItem item)
            => FindUse(item) != null;

        internal static bool Separating(GameItem item) => item != null && ReferenceEquals(item, separating);

        internal static bool Completing(GameItem item) => item != null && ReferenceEquals(item, completing);

        private static void CompleteDestruction(GameItem item)
        {
            GameItem outer = completing;
            completing = item;
            try
            {
                // This is the destruction already requested by the handler. It must
                // not pay a confirmation or drop debt, or be held as another use.
                Destroy(item);
            }
            catch (Exception error)
            {
                string left = item.unitCount == 0 ? "an emptied item" : "an item with unplaced units";
                EngineRules.Fault("destroying " + item.identifier + " after use (" + left + " was left behind)", error);
            }
            finally
            {
                completing = outer;
            }
        }

        internal static Use FindUse(GameItem item)
        {
            for (Use use = Current; use != null; use = use.Outer)
                if (ReferenceEquals(use.Stack, item))
                    return use;
            return null;
        }

        // Repeated destruction within one use still consumes only one unit, just as
        // destroying the same ordinary item twice consumes only that item.
        internal static bool Intercept(GameItem item)
        {
            for (Use use = Current; use != null; use = use.Outer)
                if (ReferenceEquals(use.Stack, item))
                {
                    use.Consumed = true;
                    return true;
                }
            return false;
        }

        internal static void End(Use use)
        {
            if (use == null)
                return;
            bool open = false;
            for (Use other = Current; other != null; other = other.Outer)
                if (ReferenceEquals(other, use))
                    open = true;
            if (!open)
                return; // An outer use already closed it.
            while (!ReferenceEquals(Current, use))
            {
                Use inner = Current;
                Current = inner.Outer;
                Close(inner);
            }
            Current = use.Outer;
            Close(use);
        }

        private static void Close(Use use)
        {
            GameItem stack = use.Stack;
            // Handlers saw one unit. A lower count consumes it; a higher count adds
            // units. Preserve those additions when restoring the original stack.
            int left = stack.unitCount < 1
                ? use.Count - 1
                : use.Count + (stack.unitCount - 1) - (use.Consumed ? 1 : 0);
            use.Consumed |= stack.unitCount < 1;
            stack.unitCount = left;
            GameItem outer = separating;
            separating = stack;
            try
            {
                Settle(use, left);
            }
            catch (Exception error)
            {
                // Count is restored before any comparison or state copy can fail.
                // Stop whole-stack repetition when this use could not be settled.
                use.Changed = true;
                EngineRules.Fault("settling a stack after use", error);
            }
            finally
            {
                try
                {
                    if (!RestGuard.Gone(stack))
                        Runtime.Redraw(stack);
                }
                catch (Exception error)
                {
                    EngineRules.Fault("redrawing a stack after use", error);
                }
                finally
                {
                    separating = outer;
                }
            }
        }

        private static void Settle(Use use, int left)
        {
            GameItem stack = use.Stack;
            bool moved = use.Home != null && !ReferenceEquals(stack.parentInventory, use.Home);
            bool changed = EngineRules.On
                && UnitState.Difference(use.Before, new UnitState(stack, false)) != null;
            use.Changed = moved || (!use.Consumed && changed);
            if (use.Consumed && !moved)
            {
                if (changed)
                    use.Before.Apply(stack);
            }
            else if (use.Changed && left > 0)
            {
                UseRest.Separate(use, use.Consumed ? left : Math.Max(0, use.Count - 1));
                if (use.Consumed && (stack.unitCount == 0 || stack.parentInventory == null))
                    CompleteDestruction(stack);
            }
            if (use.OnTarget && !use.Consumed && !use.Changed)
                Later.Note(stack);
        }
    }
}
