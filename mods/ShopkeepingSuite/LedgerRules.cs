using System;
using System.Linq;

namespace ShopkeepingSuite
{
    internal static partial class LedgerRules
    {
        internal const string OtherPayments = "other_payments";
        internal const string AppraisalFees = "appraisal_fees";
        internal const string StorePurchase = "store_purchase";
        internal const string PermitGoods = "permit_goods";
        internal const string StationPayments = "station_economy_payments";
        internal const string StationIncome = "station_economy_income";
        internal static int MaxEntries => Keys.Length + 32;
        internal static readonly string[] Keys =
        {
            "sales",
            "items_sold",
            "purchases",
            "items_bought",
            "services",
            "rent",
            "mortgage",
            "fees",
            AppraisalFees,
            StorePurchase,
            PermitGoods,
            OtherPayments,
            StationPayments,
            StationIncome,
            "seized",
            "burgled",
            "other",
            "upgrades",
            "margin"
        };
        internal static int Cap(long value) => (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, value));
        internal static void Service(Totals entry, string id, long amount)
        {
            entry.Add("services", amount);
            if (!string.IsNullOrEmpty(id) && id.Length <= 96)
                entry.Add(ServiceKey(id), amount);
        }

        internal static Totals Event(string name, long amount, int boughtFor, string service)
        {
            var result = new Totals();
            amount = Math.Max(0, amount);
            switch (name)
            {
                case "OnItemSold":
                    result.Add("sales", amount);
                    result.Add("items_sold", 1);
                    if (boughtFor > 0)
                        result.Add("margin", amount - boughtFor);
                    break;
                case "OnItemBought":
                    result.Add("purchases", amount);
                    result.Add("items_bought", 1);
                    break;
                case "PayMoney":
                    result.Add(OtherPayments, amount);
                    break;
                case StationPayments:
                case StationIncome:
                case AppraisalFees:
                case StorePurchase:
                    result.Add(name, amount);
                    break;
                case "OnServicePaid":
                    Service(result, service, amount);
                    break;
                case "OnRentPaid":
                    result.Add("rent", amount);
                    break;
                case "OnMortgagePayment":
                    result.Add("mortgage", amount);
                    break;
                case "OnPermitBribe":
                    result.Add(PermitGoods, amount);
                    break;
                case "OnPermitBought":
                case "OnInspectorBribe":
                case "fees":
                    result.Add("fees", amount);
                    break;
                case "OnInspection":
                    result.Add("seized", amount);
                    break;
                case "OnBurglary":
                    result.Add("burgled", amount);
                    break;
                case "OtherIncome":
                    result.Add("other", amount);
                    break;
                case "OnWildUpgradeBought":
                    result.Add("upgrades", amount);
                    break;
            }

            return result;
        }

        internal static LedgerState Roll(LedgerState state, int day)
        {
            var next = new LedgerState
            {
                Day = state.Day,
                YesterdayDay = state.YesterdayDay,
                Days = state.Days,
                Today = state.Today.Copy(),
                Run = state.Run.Copy(),
                Yesterday = state.Yesterday.Copy()
            };
            next.StandingDay = state.StandingDay;
            if (day >= 0 && state.StandingDay >= 0 && day != state.StandingDay)
                next.StandingDay = day;
            else
                foreach (var pair in state.Standing)
                    next.Standing.Add(pair.Key, pair.Value.Copy());
            if (day < 0 || day <= state.Day)
                return next;
            if (state.Day >= 0)
            {
                Merge(next.Run, next.Today);
                next.Yesterday = next.Today;
                next.YesterdayDay = state.Day;
                next.Today = new Totals();
                next.Days = Cap((long)next.Days + 1);
            }

            next.Day = day;
            return next;
        }

        private static void Merge(Totals into, Totals from)
        {
            foreach (var p in from.Sums)
                if (CanAdd(into, p.Key))
                    into.Add(p.Key, p.Value);
        }

        internal static bool CanAdd(Totals totals, string key) => !key.StartsWith("service_",
            StringComparison.Ordinal) || totals.Sums.ContainsKey(key) || totals.Sums.Keys.Count(k
            => k.StartsWith("service_", StringComparison.Ordinal)) < 32;
        internal static Totals Combined(LedgerState state)
        {
            var total = state.Run.Copy();
            Merge(total, state.Today);
            return total;
        }

        // Both parts are non-negative. Even a damaged record must not turn a receipt into a debit.
        internal static long AddCash(long a, long b) => a + Math.Min(long.MaxValue - a, b);
        // The display and reconciliation use the same signs. Counts, margin, service detail and goods
        // seized, burgled or given for a permit are outside both sums.
        private static readonly string[] Income = { "sales", "other", AppraisalFees, StationIncome };
        private static readonly string[] Costs =
        {
            "purchases", "services", "rent", "mortgage", "fees", "upgrades", OtherPayments, StorePurchase,
            StationPayments
        };
        private static long Sum(Totals totals, string[] keys)
        {
            long sum = 0;
            foreach (string key in keys)
                sum = AddCash(sum, totals.Get(key));
            return sum;
        }
        internal static long MoneyIn(Totals totals) => Sum(totals, Income);
        internal static long MoneyOut(Totals totals) => Sum(totals, Costs);
        internal static long Net(Totals totals) => MoneyIn(totals) - MoneyOut(totals);
    }
}
