using System;
using System.Collections.Generic;
using System.Linq;

namespace ShopkeepingSuite
{
    internal static partial class LedgerRules
    {
        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        internal static void ObserveStanding(LedgerState state, int day, IEnumerable<StandingView> reading,
            IEnumerable<KeyValuePair<string, double>> delta)
        {
            if (day < 0)
                return;
            if (state.StandingDay != day)
            {
                state.Standing.Clear();
                state.StandingDay = day;
            }

            var existing = new HashSet<string>(state.Standing.Where(p => p.Value.HasStart).Select(p => p.Key),
                StringComparer.Ordinal);
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (StandingView faction in reading)
            {
                if (string.IsNullOrEmpty(faction.Id) || faction.Id.Length > 128 || !Finite(faction.Value))
                    continue;
                names[faction.Id] = faction.Faction;
                if (!state.Standing.TryGetValue(faction.Id, out StandingTally tally))
                {
                    if (state.Standing.Count >= 256)
                        continue;
                    string name = faction.Faction ?? faction.Id;
                    tally = new StandingTally
                    {
                        Name = name.Length <= 128 ? name : name.Substring(0, 128)
                    };
                    state.Standing.Add(faction.Id, tally);
                }

                if (!tally.HasStart)
                {
                    tally.Start = faction.Value;
                    tally.HasStart = true;
                }
            }

            // The first reading on a day is the baseline, including after loading an older save.
            Tally(state, day, delta.Where(p => existing.Contains(p.Key)), id => names.TryGetValue(id,
                out string name) ? name : id);
        }

        internal static void Tally(LedgerState state, int day, IEnumerable<KeyValuePair<string, double>> delta,
            Func<string, string> name)
        {
            if (day < 0)
                return;
            if (state.StandingDay != day)
            {
                state.Standing.Clear();
                state.StandingDay = day;
            }

            foreach (var pair in delta)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Key.Length > 128 || !Finite(pair.Value) || pair.Value == 0)
                    continue;
                if (!state.Standing.TryGetValue(pair.Key, out var tally))
                {
                    if (state.Standing.Count >= 256)
                        continue;
                    string label = name(pair.Key) ?? pair.Key;
                    tally = new StandingTally
                    {
                        Name = label.Length <= 128 ? label : label.Substring(0, 128)
                    };
                    state.Standing.Add(pair.Key, tally);
                }

                if (pair.Value > 0)
                    tally.Gained = Math.Min(double.MaxValue, tally.Gained + pair.Value);
                else
                    tally.Lost = Math.Min(double.MaxValue, tally.Lost - pair.Value);
            }
        }
    }
}
