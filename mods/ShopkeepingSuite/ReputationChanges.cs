using System;
using System.Collections.Generic;
using System.Globalization;
using LocalMods;

namespace ShopkeepingSuite
{
    // Game-independent readings and changes both carry a faction id and a value.
    internal sealed class ReputationChanges
    {
        private Dictionary<string, double> previous = new Dictionary<string, double>(StringComparer.Ordinal);
        internal List<KeyValuePair<string, double>> Exact = new List<KeyValuePair<string, double>>();
        internal List<KeyValuePair<string, double>> Observe(IEnumerable<KeyValuePair<string, double>> reading)
        {
            var changes = new List<KeyValuePair<string, double>>();
            Exact = new List<KeyValuePair<string, double>>();
            var next = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var faction in reading)
            {
                if (previous.TryGetValue(faction.Key, out double value) && faction.Value != value)
                {
                    var difference = new KeyValuePair<string, double>(faction.Key, faction.Value - value);
                    Exact.Add(difference);
                    if (Math.Abs(difference.Value) >= .005)
                        changes.Add(difference);
                }

                next[faction.Key] = faction.Value;
            }

            previous = next;
            return changes;
        }

        internal void Reset()
        {
            previous.Clear();
            Exact.Clear();
        }

        internal static string Format(IEnumerable<KeyValuePair<string, double>> changes, Func<string, string> name)
        {
            var parts = new List<string>();
            foreach (var change in changes)
            {
                double amount = Math.Round(change.Value, 2, MidpointRounding.AwayFromZero);
                parts.Add(TextTable.Get(TextKeys.ReputationChange, name(change.Key),
                    amount.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture)));
            }

            return string.Join(", ", parts);
        }
    }
}
