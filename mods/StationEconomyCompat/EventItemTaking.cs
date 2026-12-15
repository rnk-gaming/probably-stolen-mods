using System;
using System.Collections.Generic;

namespace StationEconomyCompat
{
    internal static partial class EventItemPatches
    {
        private static readonly Random order = new Random();

        private static void Shuffle(List<GameItem> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int other = order.Next(i + 1);
                GameItem item = items[i];
                items[i] = items[other];
                items[other] = item;
            }
        }

        private static int Units(GameItem item) => Math.Max(1, Access.Count(item));

        private static int RemainingUnits(GameItem item) => Math.Max(0, Access.Count(item));

        private static bool TakeInventory(List<GameItem> inventory, int need, List<string> names,
            ref bool started, ref int taken, ref double value)
        {
            Shuffle(inventory);
            foreach (GameItem item in inventory)
            {
                if (taken >= need)
                    break;
                if (!TakeItem(item, need - taken, names, ref started, ref taken, ref value))
                    return false;
            }
            return true;
        }

        private static bool TakeItem(GameItem item, int need, List<string> names,
            ref bool started, ref int taken, ref double value)
        {
            int rawCount;
            string name;
            double total;
            try
            {
                rawCount = Access.Count(item);
                name = names == null ? null : Access.Name(item);
                total = Math.Max(0, Access.Value(item));
            }
            catch (Exception error)
            {
                Bridge.EventFault("reading event goods before taking an item", error);
                return false;
            }

            int count = Math.Max(1, rawCount);
            Exception fault;
            started = true;
            int took = count <= need
                ? TakeWhole(item, rawCount, count, out fault)
                : TakeSplit(item, count, need, out fault);
            taken += took;
            value += TakenValue(item, count, took, total, ref fault);
            if (names != null && name != null)
                for (int i = 0; i < took; i++)
                    names.Add(name);
            if (fault != null)
            {
                Bridge.EventFault("taking event goods", fault);
                return false;
            }
            if (took > need)
                Bridge.Fault("splitting more event goods than asked", new InvalidOperationException(
                    "The split lowered the stack by more than was asked for."));
            return true;
        }

        private static int TakeWhole(GameItem item, int rawCount, int count, out Exception fault)
        {
            fault = null;
            try
            { Access.Destroy(item); }
            catch (Exception error) { fault = error; }

            // Destroy clears the parent without changing the count. A prefix can keep the item in place.
            try
            {
                if (!Access.InInventory(item))
                    return count;
                int remaining = RemainingUnits(item);
                if (remaining == 0 && fault == null)
                    ReportEmptyStack();
                return Math.Max(0, Math.Max(0, rawCount) - remaining);
            }
            catch (Exception error)
            {
                fault = CombineFaults(fault, error);
                return 0;
            }
        }

        private static int TakeSplit(GameItem item, int count, int need, out Exception fault)
        {
            GameItem split = null;
            fault = null;
            try
            { split = Access.Split(item, need); }
            catch (Exception error) { fault = error; }

            // The split can lower the count before throwing. Keep that reading even if cleanup fails.
            int remaining = count;
            try
            { remaining = RemainingUnits(item); }
            catch (Exception error) { fault = CombineFaults(fault, error); }

            try
            {
                // A separate split item otherwise stays outside every inventory.
                if (split != null && !ReferenceEquals(split, item))
                    Access.Destroy(split);
                if (fault == null && remaining == 0 && Access.InInventory(item))
                    RemoveEmptyStack(item);
            }
            catch (Exception error) { fault = CombineFaults(fault, error); }
            return Math.Max(0, count - remaining);
        }

        private static Exception CombineFaults(Exception first, Exception next) =>
            first == null ? next : new AggregateException(first, next);

        private static void RemoveEmptyStack(GameItem item)
        {
            Access.Destroy(item);
            if (Access.InInventory(item) && RemainingUnits(item) == 0)
                ReportEmptyStack();
        }

        private static void ReportEmptyStack() =>
            Bridge.Fault("removing an empty event stack", new InvalidOperationException(
                "The empty stack is still in an inventory after destruction."));

        private static double TakenValue(GameItem item, int count, int took, double total, ref Exception fault)
        {
            if (took == 0 || total == 0)
                return 0;
            if (took == count)
                return total;
            try
            {
                double rest = Math.Max(0, Access.Value(item));
                // Station Economy sometimes values the stack and sometimes one unit.
                return rest < total ? total - rest : total * took;
            }
            catch (Exception error)
            {
                fault = CombineFaults(fault, error);
                return total * took / count;
            }
        }
    }
}
