using System;

namespace Stacking
{
    internal sealed class Use
    {
        internal GameItem Stack;
        internal int Count;
        internal int? Held;
        internal bool Refurbish;
        internal bool Consumed;
        internal GameInventory Home;
        internal Use Outer;
        internal UnitState Before;
        internal bool Changed;
        internal Use TargetUse;
        internal GameItem Rest;
        internal bool TargetOnly;

        internal bool StopsTarget => Changed || (TargetUse != null && (TargetUse.Changed || TargetUse.Consumed));
        // Only own-engine drops can owe destruction in a later frame.
        internal bool OnTarget;
        // Economy can own a nested activation without opening a one-unit use.
        internal Use OuterActivation;
    }

    internal static class OneUnit
    {
        internal static bool Active => Runtime.Own || Bridge.InEconomy;
        internal static Use Current;
        [ThreadStatic] private static GameItem separating;
        [ThreadStatic] private static GameItem completing;
        internal static Func<GameItem, int, GameItem> Split = (item, count) => item.GetSplitItem(count);
        internal static Action<GameInventory, GameItem> Accept =
            (inventory, item) => GraphUtils.TryAcceptAll(inventory, item);
        internal static Action<GameItem> Destroy = ItemAccess.Destroy;

        // A call site that has finished with one item needs no detached copy. Only the last
        // unit goes through the game's destruction path, outside our fault boundary.
        internal static bool Take(GameItem item, int amount, bool destroyIfUnchanged = true)
        {
            int before = 0;
            try
            {
                before = item?.unitCount ?? 0;
                if (before > amount && UnitSites.Enabled)
                {
                    try
                    { RestGuard.SetCount(item, before - amount); }
                    finally { PaidPrice.KeepShare(item, before); }
                    Runtime.Redraw(item);
                    return true;
                }
            }
            catch (Exception error)
            {
                Bridge.Fault("taking one item from a stack", error);
                // A setter or its postfix can throw after storing the new count.
                if (before > amount && item.unitCount != before)
                    return true;
            }
            // A quest can retry its own single-item lookup. A replaced Destroy call cannot.
            if (!destroyIfUnchanged)
                return false;
            item.Destroy();
            return true;
        }

        // Price readers (including another mod's postfix) see the same quantity as the order.
        internal static int ShowOne(GameItem item)
        {
            int before = 0;
            try
            {
                if (UnitCandidate.IsStack(item) && UnitSites.Enabled)
                {
                    before = item.unitCount;
                    item.unitCount = 1;
                }
            }
            catch (Exception error) { Bridge.Fault("reading a unit price", error); }
            return before;
        }

        internal static void RestorePriceCount(GameItem item, int before)
        {
            if (before > 1)
                RestGuard.RestoreCount(item, before);
        }

        // Never refund a unit already moved or destroyed by the butcher, even if its callback threw.
        internal static bool ReturnUnused(GameItem source, GameItem unit)
        {
            try
            {
                if (unit.parentInventory != null || unit.unitCount <= 0 || RestGuard.Gone(unit))
                    return true;
                if (RestGuard.Gone(source))
                {
                    Bridge.Report("lost unused unit", "the original stack is gone. One unused "
                        + unit.identifier + " was lost.");
                    return false;
                }
                int left = unit.unitCount;
                int total = checked(source.unitCount + left);
                try
                { RestGuard.ReturnToStack(source, unit, left); }
                catch
                {
                    RestGuard.RestoreCount(unit, 0);
                    if (unit.unitCount == 0)
                        RestGuard.RestoreCount(source, total);
                    if (source.unitCount != total)
                    {
                        RestGuard.RestoreCount(unit, left);
                        if (unit.unitCount != left
                            || RestGuard.PlaceRest(source.parentInventory, unit, left, out _) > 0)
                            throw;
                        return true;
                    }
                }
                Destroy(unit);
                Runtime.Redraw(source);
                return true;
            }
            catch (Exception error)
            {
                Bridge.Fault("returning an unused item", error, true);
                return false;
            }
        }

        internal static bool CanBegin(GameItem item) =>
            !PackedMaterials.IsPack(item) && !InUse(item) && EngineRules.IsStack(item);

        internal static Use Observe(GameItem source) =>
            new Use { Stack = source, Count = source.unitCount, Home = source.parentInventory };

        internal static Use Begin(GameItem source)
        {
            if (!CanBegin(source))
                return null;
            Use use = Observe(source);
            use.Outer = Current;
            use.Before = new UnitState(source, true);
            source.unitCount = 1;
            Current = use;
            return use;
        }

        internal static bool InUse(GameItem item)
            => FindUse(item, out _) != null;

        internal static bool Spent(GameItem item) => FindUse(item, out _)?.Consumed == true;

        internal static bool Separating(GameItem item) => item != null
            && (ReferenceEquals(item, separating) || ReferenceEquals(item, UseRest.PourSupply));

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

        private static Use FindUse(GameItem item, out Use inner)
        {
            inner = null;
            for (Use use = Current; use != null; use = use.Outer)
            {
                if (ReferenceEquals(use.Stack, item))
                    return use;
                inner = use;
            }
            return null;
        }

        // GunHelper must destroy the actual weapon. Hand its whole count to the placement guard,
        // leaving other open uses (including a nested tool) to their own finalisers.
        internal static bool ReleaseWeapon(GameItem stack)
        {
            Use use = FindUse(stack, out Use inner);
            if (use == null)
                return true;
            if (use.Consumed || stack.unitCount != 1)
                return false;
            stack.unitCount = use.Count;
            use.Changed = true;
            if (inner == null)
                Current = use.Outer;
            else
                inner.Outer = use.Outer;
            return true;
        }

        // Repeated destruction within one use still consumes only one unit, just as
        // destroying the same ordinary item twice consumes only that item.
        internal static bool Intercept(GameItem item)
        {
            Use use = FindUse(item, out _);
            if (use == null || !Active)
                return false;
            // From here on, even a throwing handler has spent this unit.
            use.Consumed = true;
            return true;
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
            // The merge comparison ignores the pin and purchase price. Restore both
            // before dividing the total, even if the spent unit cleared only these tags.
            bool restorePrice = use.Consumed && Bridge.InEconomy;
            bool changed = !restorePrice && (Bridge.InEconomy || EngineRules.On)
                && UnitState.Difference(use.Before, new UnitState(stack, false)) != null;
            use.Changed = moved || (!use.Consumed && changed);
            if (restorePrice || (use.Consumed && !moved && changed))
                use.Before.Apply(stack);
            if (restorePrice)
                PaidPrice.KeepShare(stack, use.Count);
            if (use.Changed && left > 0)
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
