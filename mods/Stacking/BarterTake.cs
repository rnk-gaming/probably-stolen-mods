using System;
using System.Collections.Generic;

namespace Stacking
{
    internal static partial class BarterGuard
    {
        // A value frame keeps staged goods and recovery flags together without an
        // extra allocation for each take. The lists belong to this transaction.
        private struct Transaction
        {
            internal Snapshot Snapshot;
            internal List<GameItem> Goods;
            internal List<Detached> Splits;
            internal bool Changed, Handed, Completed, CounterChanged, Failed;
            internal int Counter;
            internal Exception Fault;
        }

        internal static bool Take(object barter, bool exchange)
        {
            if (taking)
                return false;
            var transaction = new Transaction { Goods = new List<GameItem>(), Splits = new List<Detached>() };
            int depth = checking;
            try
            {
                if (barter == null)
                    return true;
                if (stopped.TryGetValue(barter, out _))
                    return false;
                if (!(exchange ? ExchangeOn : OfferOn))
                    return true;
                if (!exchange && (Free(barter) || Conditions(barter, false).Count == 0))
                    return true;
                taking = true;
                checking++;
                transaction.Snapshot = Plan(barter, exchange);
                if (transaction.Snapshot.Plan.LeaveOriginal)
                    return true;
                if (!transaction.Snapshot.Plan.CanFill)
                    return false;
                Handover(barter, exchange, ref transaction);
            }
            catch (Exception error)
            {
                transaction.Failed = true;
                transaction.Fault = error;
                // A game or mod callback's own exception must still reach its caller.
                if (transaction.Handed)
                    throw;
            }
            finally
            {
                Finish(barter, exchange, ref transaction);
                checking = depth;
                taking = false;
            }
            return false;
        }

        private static void Handover(object barter, bool exchange, ref Transaction transaction)
        {
            Snapshot s = transaction.Snapshot;
            Action<List<GameItem>> callback = exchange ? Callback(barter) : Sold;
            if (exchange)
                transaction.Counter = Counter(barter);
            Validate(s, barter, exchange);
            StageGoods(ref transaction);
            VerifyGoods(s, transaction.Goods, barter, exchange);
            foreach (GameItem item in s.Items)
                Redraw(item);
            VerifyGoods(s, transaction.Goods, barter, exchange);
            if (exchange)
            {
                transaction.CounterChanged = true;
                SetCounter(barter, transaction.Counter - 1);
                if (Counter(barter) != transaction.Counter - 1)
                    throw new InvalidOperationException("Counter was not lowered.");
            }
            VerifyGoods(s, transaction.Goods, barter, exchange);
            // Callbacks may alter their list; retain a separate destruction list.
            var handoverGoods = new List<GameItem>(transaction.Goods);
            transaction.Handed = true;
            callback?.Invoke(handoverGoods);
            transaction.Completed = true;
        }

        private static void StageGoods(ref Transaction transaction)
        {
            Snapshot s = transaction.Snapshot;
            foreach (int index in s.Plan.Takes)
            {
                GameItem source = s.Items[index], unit = source;
                int before = Count(source);
                if (before > 1)
                {
                    transaction.Changed = true;
                    unit = OneUnit.Split(source, 1);
                    bool recorded = false;
                    if (!ReferenceEquals(unit, null))
                        foreach (Detached split in transaction.Splits)
                            recorded |= ReferenceEquals(split.Item, unit);
                    if (!ReferenceEquals(unit, null) && !recorded)
                        transaction.Splits.Add(new Detached { Item = unit, Source = index });
                    if (ReferenceEquals(unit, null) || Array.IndexOf(s.Items, unit) >= 0
                        || transaction.Goods.Contains(unit) || unit.parentInventory != null
                        || Count(source) != before - 1 || Count(unit) != 1
                        || unit.identifier != s.Ids[index] || Difference(source, unit) != null || Gone(unit))
                        throw new InvalidOperationException("Split did not preserve units, identity or state.");
                }
                if (Count(unit) != 1 || Gone(unit))
                    throw new InvalidOperationException("Not a single unit.");
                transaction.Goods.Add(unit);
            }
        }

        private static void Finish(object barter, bool exchange, ref Transaction transaction)
        {
            if (transaction.Completed && exchange)
                for (int i = transaction.Goods.Count - 1; i >= 0; i--)
                    if (!DestroySafely(transaction.Goods[i]))
                        transaction.Failed = true;
            if (!transaction.Failed)
                return;
            bool restored = true;
            Snapshot s = transaction.Snapshot;
            if (transaction.Handed && !transaction.Completed && s != null)
                foreach (Detached split in transaction.Splits)
                    Rescue(s, split);
            if (!transaction.Handed)
            {
                if (transaction.CounterChanged)
                    restored = RestoreCounter(barter, transaction.Counter);
                if (transaction.Changed && s != null)
                    restored &= RollBack(s, transaction.Splits);
            }
            if (transaction.Handed || !restored)
                try
                {
                    stopped.GetValue(barter, _ => new object());
                }
                catch (Exception) { }
            Report(exchange, transaction.Handed ? "handover" : "take", "taking failed; "
                + (transaction.Changed || transaction.Handed
                    ? Taken(s, transaction.Splits, transaction.Completed) : "0")
                + " units taken; original skipped; " + (transaction.Handed ? "will not retry this barter."
                    : restored ? "units restored." : "rollback incomplete; will not retry.")
                + (transaction.Fault == null ? "" : " " + transaction.Fault.GetType().Name),
                transaction.Fault ?? new InvalidOperationException("Could not destroy the handed-over goods."));
        }

        private static bool RestoreCounter(object barter, int counter)
        {
            for (int retry = 0; retry < 2; retry++)
                try
                {
                    SetCounter(barter, counter);
                    if (Counter(barter) == counter)
                        return true;
                }
                catch (Exception) { }
            return false;
        }
    }
}
