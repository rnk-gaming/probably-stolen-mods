using System;
using System.Linq;

namespace ShopkeepingSuite
{
    internal static partial class LedgerRules
    {
        internal const int MaxEntries = 45; // Thirteen totals and at most thirty-two service ids.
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
            "seized",
            "burgled",
            "other",
            "upgrades",
            "margin"
        };
        internal static int Cap(long value) => (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, value));
        internal static Totals Event(string name, int amount, int boughtFor, string service)
        {
            var result = new Totals();
            amount = Math.Max(0, amount);
            switch (name)
            {
                case "OnItemSold":
                    result.Add("sales", amount);
                    result.Add("items_sold", 1);
                    if (boughtFor > 0)
                        result.Add("margin", Cap((long)amount - boughtFor));
                    break;
                case "OnItemBought":
                    result.Add("purchases", amount);
                    result.Add("items_bought", 1);
                    break;
                case "OnServicePaid":
                    result.Add("services", amount);
                    if (!string.IsNullOrEmpty(service) && service.Length <= 96)
                        result.Add(ServiceKey(service), amount);
                    break;
                case "OnRentPaid":
                    result.Add("rent", amount);
                    break;
                case "OnMortgagePayment":
                    result.Add("mortgage", amount);
                    break;
                case "OnPermitBought":
                case "OnPermitBribe":
                case "OnInspectorBribe":
                    result.Add("fees", amount);
                    break;
                case "OnInspection":
                    result.Add("seized", amount);
                    break;
                case "OnBurglary":
                    result.Add("burgled", amount);
                    break;
                case "OnVendingSale":
                case "OnFountainSale":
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

        internal static int MoneyIn(Totals totals) => Cap((long)totals.Get("sales") + totals.Get("other"));
        internal static int MoneyOut(Totals totals) => Cap((long)totals.Get("purchases") + totals.Get("services")
            + totals.Get("rent") + totals.Get("mortgage") + totals.Get("fees") + totals.Get("upgrades"));
        internal static int Net(Totals totals) => Cap((long)totals.Get("sales")
            + totals.Get("other") - totals.Get("purchases") - totals.Get("services") - totals.Get("rent") - totals.
            Get("mortgage") - totals.Get("fees") - totals.Get("upgrades"));
    }
}
