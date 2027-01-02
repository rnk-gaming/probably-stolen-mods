using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal sealed class Totals
    {
        internal readonly Dictionary<string, long> Sums = new Dictionary<string, long>(StringComparer.Ordinal);
        internal long Get(string key) => Sums.TryGetValue(key, out long value) ? value : 0;
        internal void Add(string key, long amount) => Sums[key] = key == "margin"
            ? Get(key) + amount : LedgerRules.AddCash(Get(key), amount);
        internal Totals Copy()
        {
            var t = new Totals();
            foreach (var p in Sums)
                t.Sums.Add(p.Key, p.Value);
            return t;
        }
    }

    internal sealed class LedgerState
    {
        internal int Day = -1, YesterdayDay = -1, Days;
        internal Totals Today = new Totals(), Run = new Totals(), Yesterday = new Totals();
        internal int StandingDay = -1;
        internal Dictionary<string, StandingTally> Standing = new Dictionary<string,
            StandingTally>(StringComparer.Ordinal);
    }

    internal sealed class StandingTally
    {
        internal string Name;
        internal double Gained, Lost;
        internal double Start;
        internal bool HasStart;
        internal StandingTally Copy() => new StandingTally
        {
            Name = Name,
            Gained = Gained,
            Lost = Lost,
            Start = Start,
            HasStart = HasStart
        };
    }
}
