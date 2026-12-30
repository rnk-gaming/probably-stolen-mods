using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    // Only the search view changes: the game still selects, pays and rewards the exchange.
    internal static partial class BarterGuard
    {
        [ThreadStatic] private static PaymentFrame payment;
        private static FastInvokeHandler canPay;

        private sealed class PaymentFrame
        {
            internal Snapshot Snapshot;
            internal readonly List<Detached> Splits = new List<Detached>();
            internal readonly List<GameItem> View = new List<GameItem>();
            internal readonly HashSet<GameItem> Protected = new HashSet<GameItem>();
            internal bool Ready;
        }

        private static void InstallModern(Harmony harmony, MemberInfo[] members,
            List<KeyValuePair<MethodInfo, MethodInfo>> patches)
        {
            MethodInfo prefix = AccessTools.Method(typeof(BarterGuard), nameof(PaymentPrefix));
            MethodInfo final = AccessTools.Method(typeof(BarterGuard), nameof(PaymentFinalizer));
            var query = (MethodInfo)members[0];
            canPay = MethodInvoker.GetHandler(query);
            MethodInfo can = AccessTools.Method(typeof(BarterGuard), nameof(PaymentCan));
            patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(query, can));
            Patch(harmony, query, null, new HarmonyMethod(can), null);
            var target = (MethodInfo)members[1];
            patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(target, prefix));
            patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(target, final));
            Patch(harmony, target, new HarmonyMethod(prefix) { priority = Priority.Last }, null,
                new HarmonyMethod(final));
            InstallPaymentSearch(harmony, members, patches);
        }

        private static void PaymentCan(ExchangeBarter __instance, bool __0, ref bool __result)
        {
            if (__result || !ExchangeOn || payment != null || taking)
                return;
            Can(__instance, true, ref __result);
            if (__result)
                return;
            PaymentFrame frame;
            try
            {
                frame = new PaymentFrame { Snapshot = Plan(__instance, true), Ready = true };
                foreach (GameItem source in frame.Snapshot.Items)
                {
                    int copies = OwnRule(source) ? 1
                        : Math.Max(1, Math.Min(Count(source), MatchingConditions(frame.Snapshot, source)));
                    for (int n = 0; n < copies; n++)
                        frame.View.Add(source);
                }
            }
            catch (Exception error)
            {
                Report(true, "payment-plan", "could not count stack units. " + error.GetType().Name, error);
                return;
            }
            // Repeated references are a read-only search view. The game still decides
            // whether exact or wildcard access charges can pay the remaining conditions.
            int depth = checking;
            try
            {
                payment = frame;
                checking++;
                __result = (bool)canPay(__instance, new object[] { __0 });
            }
            finally
            {
                payment = null;
                checking = depth;
            }
        }

        private static bool PaymentPrefix(ExchangeBarter __instance, out PaymentFrame __state)
        {
            __state = null;
            bool preparing = false;
            try
            {
                if (!ExchangeOn)
                    return true;
                // A nested payment must not replace the outer call's staged goods.
                if (payment != null || taking)
                    return false;
                taking = preparing = true;
                __state = new PaymentFrame { Snapshot = Plan(__instance, true) };
                Validate(__state.Snapshot, __instance, true);
                StagePayment(__state);
                __state.Ready = true;
                payment = __state;
                return true;
            }
            catch (Exception error)
            {
                Report(true, "payment-stage", "could not prepare single units; exchange skipped. "
                    + error.GetType().Name, error);
                return false;
            }
            finally
            {
                if (preparing)
                    taking = false;
            }
        }

        private static void StagePayment(PaymentFrame frame)
        {
            Snapshot s = frame.Snapshot;
            for (int i = 0; i < s.Items.Length; i++)
            {
                GameItem source = s.Items[i];
                if (s.Counts[i] <= 1 || OwnRule(source))
                {
                    frame.View.Add(source);
                    continue;
                }
                int wanted = MatchingConditions(s, source);
                frame.Protected.Add(source);
                for (int n = 0; n < Math.Min(s.Counts[i] - 1, wanted); n++)
                {
                    int before = Count(source);
                    GameItem unit = OneUnit.Split(source, 1);
                    if (!ReferenceEquals(unit, null) && Array.IndexOf(s.Items, unit) < 0)
                        frame.Splits.Add(new Detached { Item = unit, Source = i });
                    if (ReferenceEquals(unit, null) || ReferenceEquals(unit, source)
                        || Count(source) != before - 1 || Count(unit) != 1 || Gone(unit)
                        || unit.parentInventory != null || unit.identifier != s.Ids[i]
                        || Difference(source, unit) != null || frame.View.Contains(unit))
                        throw new InvalidOperationException("Split did not preserve a single unit.");
                    frame.View.Add(unit);
                }
                // Keep the source available for access charges; item payments refuse whole stacks.
                frame.View.Add(source);
            }
        }

        internal static bool PaymentRefuses(GameItem item) => payment != null && item != null
            && item.unitCount > 1 && payment.Protected.Contains(item);

        private static int MatchingConditions(Snapshot s, GameItem source)
        {
            int count = 0, depth = checking;
            try
            {
                checking++;
                foreach (BarterCondition condition in s.Conditions)
                    if (Accepts(condition, source))
                        count++;
                return count;
            }
            finally { checking = depth; }
        }

        private static List<GameItem> PaymentSearch(GraphNodeStorage node,
            Func<GameItem, bool> filter, Func<GameItem, bool> passthrough)
        {
            // Let faults in the game's own search propagate unchanged.
            List<GameItem> original = GraphUtils.FindAllChildrenType<GameItem>(node, filter, passthrough);
            try
            {
                PaymentFrame frame = payment;
                if (frame == null || !frame.Ready || original == null
                    || original.Count != frame.Snapshot.Items.Length)
                    return original;
                for (int i = 0; i < original.Count; i++)
                    if (!ReferenceEquals(original[i], frame.Snapshot.Items[i]))
                        return original;
                return new List<GameItem>(frame.View);
            }
            catch (Exception error)
            {
                Report(true, "payment-search", "single-unit search failed. " + error.GetType().Name, error);
            }
            return original;
        }

        // Void finalizers leave exceptions from the game or another mod unchanged.
        private static void PaymentFinalizer(PaymentFrame __state)
        {
            if (__state == null)
                return;
            payment = null;
            try
            {
                if (!__state.Ready)
                {
                    RollBack(__state.Snapshot, __state.Splits);
                    return;
                }
                ReturnPayment(__state);
            }
            catch (Exception error)
            {
                Report(true, "payment-return", "could not return unused single units. " + error.GetType().Name, error);
            }
        }

        private static void ReturnPayment(PaymentFrame frame)
        {
            Snapshot s = frame.Snapshot;
            var targets = new int[s.Items.Length];
            var restored = new bool[s.Items.Length];
            var unused = new List<Detached>();
            foreach (Detached split in frame.Splits)
                if (!Gone(split.Item) && split.Item.parentInventory == null)
                    unused.Add(split);
            for (int i = 0; i < s.Items.Length; i++)
            {
                if (Gone(s.Items[i]))
                    continue;
                targets[i] = Count(s.Items[i]);
                foreach (Detached split in unused)
                    if (split.Source == i)
                        targets[i] += Count(split.Item);
                restored[i] = SetSafely(s.Items[i], targets[i]);
            }
            foreach (Detached split in unused)
                UndoSplit(s, split, targets, restored);
            foreach (GameItem source in s.Items)
                if (!Gone(source))
                    Redraw(source);
        }
    }
}
