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
        // Target drops can be consumed later; activation has separate rules.
        internal bool OnTarget;
    }

    internal static class OneUnit
    {
        internal static Use Current;
        internal static Func<GameItem, int, GameItem> Split = (item, count) => item.GetSplitItem(count);
        internal static Action<GameInventory, GameItem> Accept =
            (inventory, item) => GraphUtils.TryAcceptAll(inventory, item);
        internal static Action<GameItem> Destroy = ItemAccess.Destroy;

        internal static Use Begin(GameItem source)
        {
            if (!EngineRules.IsStack(source))
                return null;
            Use use = new Use
            {
                Stack = source,
                Count = source.unitCount,
                Home = source.parentInventory,
                Outer = Current
            };
            source.unitCount = 1;
            Current = use;
            return use;
        }

        internal static bool InUse(GameItem item)
        {
            for (Use use = Current; use != null; use = use.Outer)
                if (ReferenceEquals(use.Stack, item))
                    return true;
            return false;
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
            bool consumed = left < use.Count;
            stack.unitCount = left;
            bool moved = use.Home != null && !ReferenceEquals(stack.parentInventory, use.Home);
            if (use.OnTarget && !consumed && !moved)
            {
                try
                {
                    Later.Note(stack);
                }
                catch (Exception error)
                {
                    EngineRules.Fault("noting a drop that used nothing", error);
                }
            }
            if (!consumed && left > 1 && moved)
                ReturnRest(use, left - 1);
            try
            {
                Runtime.Redraw(stack);
            }
            catch (Exception error)
            {
                EngineRules.Fault("redrawing a stack after use", error);
            }
        }

        // A target may take ownership instead of destroying its input. Return the
        // remaining units individually so each move either succeeds or changes nothing.
        private static void ReturnRest(Use use, int rest)
        {
            GameItem stack = use.Stack;
            for (int i = 0; i < rest; i++)
            {
                int before = stack.unitCount;
                GameItem one;
                try
                {
                    one = Split(stack, 1);
                }
                catch (Exception error)
                {
                    stack.unitCount = before; // A split can lower the count before failing.
                    EngineRules.Fault("returning the rest of a moved stack", error);
                    return;
                }
                if (one == null)
                {
                    stack.unitCount = before;
                    return;
                }
                try
                {
                    Accept(use.Home, one);
                }
                catch (Exception error)
                {
                    EngineRules.Fault("returning the rest of a moved stack", error);
                }
                if (one.parentInventory != null)
                    continue;
                // No room: leave this unit and the rest on the moved item.
                stack.unitCount = before;
                one.unitCount = 0;
                EngineRules.Report("no room",
                    "the rest of a moved stack did not fit where it was and stayed with the moved item.");
                try
                {
                    Destroy(one);
                }
                catch (Exception error)
                {
                    EngineRules.Fault("removing an emptied item", error);
                }
                return;
            }
        }
    }
}
