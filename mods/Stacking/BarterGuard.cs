using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Stacking
{
    // Live barter readers and ordered unit planning, shared by both barter kinds.
    internal static partial class BarterGuard
    {
        internal static bool ExchangeInstalled, OfferInstalled;
        internal static Func<object, bool, List<BarterCondition>> Conditions =
            (b, a) => a ? ((ExchangeBarter)b).conditions : ((BarterOffer)b).conditions;
        internal static Func<bool, List<GameItem>> Owned = a => a
            ? GraphUtils.FindAllChildrenType<GameItem>(EmporiumEntry.Instance.trashcan)
            : EmporiumEntry.Instance.GetOwnedItemsBack();
        internal static Func<BarterCondition, GameItem, bool> Accepts = (c, i) => c.IsItemValid(i);
        internal static Func<GameItem, int> Count = ItemAccess.Count;
        internal static Func<GameItem, bool> OwnRule = i => RequestGuard.OwnRule(i);
        internal static Func<GameItem, bool> Gone = ItemAccess.Gone;
        internal static Func<GameItem, GameItem, string> Difference = EngineRules.Difference;
        internal static Action<GameItem, int> SetCount = ItemAccess.SetCount;
        internal static Action<GameItem> Redraw = ItemAccess.RedrawCurrent;
        internal static Func<object, int> Counter = b => ((ExchangeBarter)b).currentBarterCounter;
        internal static Action<object, int> SetCounter = (b, n) => ((ExchangeBarter)b).currentBarterCounter = n;
        internal static Func<object, Action<List<GameItem>>> Callback = b => ((ExchangeBarter)b).onAccept;
        internal static Func<object, bool> Free = b => ((BarterOffer)b).isFreeReward;
        internal static Action<List<GameItem>> Sold = items => PlayerStore.Instance.OnItemsSold(items);
        private static bool exchangeFailed, offerFailed;
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static ConditionalWeakTable<object, object> stopped = new ConditionalWeakTable<object, object>();
        [ThreadStatic] private static int checking;
        [ThreadStatic] private static bool taking;
        private static bool Enabled => Bridge.Active
            && (Runtime.Own || (Runtime.Mode == StackMode.Economy && Bridge.On()))
            && Bridge.Switch("barters_take_units");
        internal static bool ExchangeOn => ExchangeInstalled && Enabled;
        internal static bool OfferOn => OfferInstalled && Enabled;
        // Only our planner may inspect stacks without the ordinary stack refusal.
        internal static bool Bypass => checking > 0;

        private static void ExchangeCan(ExchangeBarter __instance, ref bool __result) =>
            Can(__instance, true, ref __result);
        private static void OfferCan(BarterOffer __instance, ref bool __result) => Can(__instance, false, ref __result);
        private static bool ExchangeTake(ExchangeBarter __instance) => Take(__instance, true);
        private static bool OfferTake(BarterOffer __instance) => Take(__instance, false);

        internal static void Reset()
        {
            ExchangeInstalled = OfferInstalled = exchangeFailed = offerFailed = taking = false;
            checking = 0;
            payment = null;
            canPay = null;
            paymentSearch = null;
            paymentWired = false;
            stopped = new ConditionalWeakTable<object, object>();
            reported.Clear();
        }

        private static string Prefix(bool exchange) =>
            exchange ? "[Stacking] exchange barter: " : "[Stacking] counter barter: ";

        private static void Reject(bool exchange, string key, string message, Exception error = null)
        {
            LocalMods.ReportNotes.Refused(Prefix(exchange) + message);
            Report(exchange, key, message, error);
        }

        private static void Report(bool exchange, string key, string message, Exception error = null)
        {
            string kind = (exchange ? "exchange:" : "offer:") + key;
            if (error != null)
                LocalMods.FaultGuard.Count(kind, error);
            PatchSupport.Report(reported, kind, message, Bridge.Log, Prefix(exchange));
        }

        private sealed class Snapshot
        {
            internal GameItem[] Items;
            internal int[] Counts;
            internal string[] Ids;
            internal GameInventory[] Parents;
            internal BarterCondition[] Conditions;
            internal BarterRules.Plan Plan;
        }

        private static Snapshot Plan(object barter, bool exchange)
        {
            var s = new Snapshot
            {
                Items = (Owned(exchange) ?? throw new InvalidOperationException("No item list.")).ToArray(),
                Conditions = (Conditions(barter, exchange)
                    ?? throw new InvalidOperationException("No conditions.")).ToArray()
            };
            s.Counts = new int[s.Items.Length];
            s.Ids = new string[s.Items.Length];
            s.Parents = new GameInventory[s.Items.Length];
            var values = new List<RequestRules.Item>();
            var seen = new HashSet<GameItem>();
            for (int i = 0; i < s.Items.Length; i++)
            {
                GameItem item = s.Items[i];
                if (ReferenceEquals(item, null) || !seen.Add(item))
                    throw new InvalidOperationException("Null or repeated item.");
                s.Counts[i] = Math.Max(1, Count(item));
                s.Ids[i] = item.identifier;
                s.Parents[i] = item.parentInventory;
                bool own = s.Counts[i] > 1 && OwnRule(item);
                values.Add(new RequestRules.Item(s.Counts[i], s.Counts[i] > 1 && !own, own));
            }
            var accepts = new bool[s.Conditions.Length][];
            int depth = checking;
            try
            {
                checking++;
                for (int c = 0; c < s.Conditions.Length; c++)
                {
                    if (s.Conditions[c] == null)
                        throw new InvalidOperationException("Null condition.");
                    accepts[c] = new bool[s.Items.Length];
                    for (int i = 0; i < s.Items.Length; i++)
                        accepts[c][i] = Accepts(s.Conditions[c], s.Items[i]);
                }
            }
            finally
            {
                checking = depth;
            }
            s.Plan = BarterRules.Build(values, accepts);
            return s;
        }

        internal static void Can(object barter, bool exchange, ref bool result)
        {
            if (result)
                return;
            try
            {
                if (barter == null || !(exchange ? ExchangeOn : OfferOn))
                    return;
                BarterRules.Plan plan = Plan(barter, exchange).Plan;
                if (!plan.LeaveOriginal && plan.CanFill)
                    result = true;
            }
            catch (Exception error)
            {
                Report(exchange, "count", "counting failed; original answer retained; 0 units taken. "
                    + error.GetType().Name, error);
            }
        }

        private static void Validate(Snapshot s, object barter, bool exchange)
        {
            List<BarterCondition> conditions = Conditions(barter, exchange);
            if (conditions == null || conditions.Count != s.Conditions.Length)
                throw new InvalidOperationException("Conditions changed.");
            for (int c = 0; c < conditions.Count; c++)
                if (!ReferenceEquals(conditions[c], s.Conditions[c]))
                    throw new InvalidOperationException("Condition changed.");
            for (int i = 0; i < s.Items.Length; i++)
                if (Math.Max(1, Count(s.Items[i])) != s.Counts[i]
                    || Gone(s.Items[i]) || s.Items[i].identifier != s.Ids[i]
                    || !ReferenceEquals(s.Items[i].parentInventory, s.Parents[i]))
                    throw new InvalidOperationException("Item changed during planning.");
        }

        private static void VerifyGoods(Snapshot s, List<GameItem> goods, object barter, bool exchange)
        {
            List<BarterCondition> conditions = Conditions(barter, exchange);
            if (conditions == null || conditions.Count != s.Conditions.Length)
                throw new InvalidOperationException("Conditions changed while splitting.");
            for (int c = 0; c < conditions.Count; c++)
                if (!ReferenceEquals(conditions[c], s.Conditions[c]))
                    throw new InvalidOperationException("Condition changed while splitting.");
            int[] left = (int[])s.Counts.Clone();
            foreach (int index in s.Plan.Takes)
                left[index]--;
            for (int i = 0; i < s.Items.Length; i++)
                if (Count(s.Items[i]) != Math.Max(1, left[i]) || Gone(s.Items[i]) || s.Items[i].identifier != s.Ids[i]
                    || !ReferenceEquals(s.Items[i].parentInventory, s.Parents[i]))
                    throw new InvalidOperationException("Source changed during splitting.");
            for (int c = 0; c < goods.Count; c++)
                if (Count(goods[c]) != 1 || Gone(goods[c]) || goods[c].identifier != s.Ids[s.Plan.Takes[c]]
                    || (!ReferenceEquals(s.Items[s.Plan.Takes[c]], goods[c])
                        && (goods[c].parentInventory != null
                            || Difference(s.Items[s.Plan.Takes[c]], goods[c]) != null)))
                    throw new InvalidOperationException("Staged unit changed.");
        }
    }
}
