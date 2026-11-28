using System.Collections.Generic;
using System.Linq;

namespace ShopkeepingSuite
{
    internal static partial class WindowRules
    {
        internal static List<string> Lines(int tab, LedgerState ledger, CustomerView customer,
        IEnumerable<StandingView> standing)
        {
            return PlainPages(ledger, customer, standing, Settings.On("standing_tally")).Where(p
            => p.Tab == tab).SelectMany(p => p.Rows).Select(PlainLine).ToList();
        }

        internal static string PlainLine(WindowRow row) => row.Label + (row.Value.Length == 0 ? "" : ": " + row.Value);
    }
}
