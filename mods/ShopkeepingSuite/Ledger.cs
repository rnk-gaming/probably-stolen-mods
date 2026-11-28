using System;
using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal static class Ledger
    {
        internal static Func<int> Day = () => StoreStation.GetDayCounter();
        internal static Func<string, string, string> Read = (key, fallback) => ModHelper.GetModData(SuiteMod.Id,
            key, fallback);
        internal static Action<string, string> Write = (key, text) => ModHelper.SetModData(SuiteMod.Id, key, text);
        private static bool tallyFailed;
        internal const string StandingKey = "standing_day_v1";
        private static bool clearedDisabledTally;
        internal static LedgerState Snapshot()
        {
            var state = LedgerRules.Parse(Read("ledger_v1", ""));
            LedgerRules.ParseStanding(state, Read(StandingKey, ""));
            return LedgerRules.Roll(state, Day());
        }

        internal static void CheckTallySwitch()
        {
            if (Settings.On("standing_tally"))
            {
                clearedDisabledTally = false;
                return;
            }

            if (clearedDisabledTally || tallyFailed || !SuiteRuntime.HasRun())
                return;
            try
            {
                if (Read(StandingKey, "").Length > 0)
                    Write(StandingKey, "");
                clearedDisabledTally = true;
                SuiteWindow.Dirty = true;
            }
            catch (Exception error)
            {
                tallyFailed = true;
                SuiteMod.Fault("standing tally", error);
            }
        }

        internal static void Loaded() => clearedDisabledTally = false;
        internal static void ObserveStanding(List<StandingView> reading, List<KeyValuePair<string, double>> delta)
        {
            if (tallyFailed || !Settings.On("enabled") || !Settings.On("standing_tally") || !Settings.On("ledger_data"))
                return;
            try
            {
                int day = Day();
                if (day < 0)
                    return;
                var state = new LedgerState();
                LedgerRules.ParseStanding(state, Read(StandingKey, ""));
                string before = LedgerRules.SerialiseStanding(state);
                LedgerRules.ObserveStanding(state, day, reading, delta);
                string after = LedgerRules.SerialiseStanding(state);
                if (before != after)
                {
                    Write(StandingKey, after);
                    SuiteWindow.Dirty = true;
                }
            }
            catch (Exception error)
            {
                tallyFailed = true;
                SuiteMod.Fault("standing tally", error);
            }
        }

        internal static void Record(string name, int amount, int boughtFor = 0, string service = null)
        {
            if (!Settings.On("enabled") || !Settings.On("ledger"))
                return;
            if (Day() < 0)
                return;
            LedgerState state = LedgerRules.Roll(LedgerRules.Parse(Read("ledger_v1", "")), Day());
            foreach (var pair in LedgerRules.Event(name, amount, boughtFor, service).Sums)
                if (LedgerRules.CanAdd(state.Today, pair.Key))
                    state.Today.Add(pair.Key, pair.Value);
            Write("ledger_v1", LedgerRules.Serialise(state));
            SuiteWindow.Dirty = true;
        }

        internal static void Touch()
        {
            if (!Settings.On("enabled") || !Settings.On("ledger") || Day() < 0)
                return;
            string old = Read("ledger_v1", "");
            string next = LedgerRules.Serialise(LedgerRules.Roll(LedgerRules.Parse(old), Day()));
            if (old != next)
                Write("ledger_v1", next);
        }
    }
}
