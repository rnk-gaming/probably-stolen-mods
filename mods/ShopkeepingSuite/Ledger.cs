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
        // Older readers discard the whole ledger on an unknown total. Keep new lines in dated records.
        internal const string MainKey = "ledger_v1";
        internal const string PaymentsKey = "ledger_payments_v1";
        internal const string CashKey = "ledger_cash_v1";
        internal const string StationKey = "ledger_station_economy_v1";
        private static bool clearedDisabledTally;

        private static string RecordKey(string name) => name switch
        {
            "PayMoney" or LedgerRules.OtherPayments => PaymentsKey,
            "OnPermitBribe" or LedgerRules.PermitGoods or LedgerRules.AppraisalFees or LedgerRules.StorePurchase
                => CashKey,
            LedgerRules.StationPayments or LedgerRules.StationIncome => StationKey,
            _ => MainKey
        };

        // Keep the old reader's capped view. Only a record at a limit needs a wider companion.
        // Ignore a stale companion if a previous Suite has since changed the old record.
        private static bool AtLimit(string key, string text) => key is MainKey or PaymentsKey
            && (text.Contains(":2147483647") || text.Contains(":-2147483648"));

        private static LedgerState Restore(string key, string text)
        {
            if (!string.IsNullOrEmpty(text) && AtLimit(key, text))
            {
                var full = LedgerRules.ReadRecord(Read(key + "_wide", ""), true);
                if (LedgerRules.Serialise(full) == text)
                    return full;
            }
            return LedgerRules.Parse(text);
        }

        private static void Save(string key, LedgerState state)
        {
            string text = LedgerRules.Serialise(state);
            if (AtLimit(key, text))
                Write(key + "_wide", LedgerRules.Full(state));
            Write(key, text);
        }

        internal static LedgerState Snapshot()
        {
            FlushConverter();
            var state = Restore(MainKey, Read(MainKey, ""));
            LedgerRules.ParseStanding(state, Read(StandingKey, ""));
            state = LedgerRules.Roll(state, Day());
            IncludePayments(state, PaymentsKey);
            IncludePayments(state, CashKey);
            // Both layouts and all three results take their optional lines only from this snapshot.
            if (StationReserve.Running)
                IncludePayments(state, StationKey);
            return state;
        }

        private static void IncludePayments(LedgerState state, string key)
        {
            string text = Read(key, "");
            if (string.IsNullOrEmpty(text))
                return;
            var payments = LedgerRules.Roll(Restore(key, text), state.Day);
            void Copy(Totals into, Totals from)
            {
                foreach (var pair in from.Sums)
                    if (pair.Value > 0 && RecordKey(pair.Key) == key)
                        into.Add(pair.Key, pair.Value);
            }

            Copy(state.Today, payments.Today);
            Copy(state.Run, payments.Run);
            // The last day with a direct payment may be older than the last day in the ledger.
            if (payments.YesterdayDay == state.YesterdayDay)
                Copy(state.Yesterday, payments.Yesterday);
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

        internal static void Loaded()
        {
            CashBalance.Reset();
            clearedDisabledTally = false;
            StationReserve.ClearCache();
            Shapes.StationWalletPayments();
            Shapes.WaterPayments();
        }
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

        internal static long ConverterDue;
        // A different PlayerStore has its own mod data. Never write the previous shop's bill into it.
        private static bool HasDraws => ConverterDue != 0 && CashBalance.SameStore;
        internal static void FlushConverter()
        {
            if (HasDraws)
                Store(MainKey, new Totals());
        }

        private static bool Enabled => !CashBalance.Suspended && Settings.On("enabled") && Settings.On("ledger");

        internal static void Record(string name, long amount, int boughtFor = 0, string service = null)
        {
            if (Enabled)
                Store(RecordKey(name), LedgerRules.Event(name, amount, boughtFor, service));
        }

        internal static void Purchases(long amount, int count)
        {
            if (!Enabled)
                return;
            Totals entry = LedgerRules.Event("OnItemBought", amount, 0, null);
            entry.Add("items_bought", count - 1);
            Store(MainKey, entry);
        }

        private static void Store(string key, Totals entry)
        {
            int day = Day();
            if (day < 0)
                return;
            if (key != MainKey)
                AdvanceDay(day); // A day with only direct payments still counts as a day recorded.
            else if (HasDraws)
                LedgerRules.Service(entry, StoreService.CURRENT_CONVERTER_SERVICE, ConverterDue);
            LedgerState state = LedgerRules.Roll(Restore(key, Read(key, "")), day);
            foreach (var pair in entry.Sums)
                if (LedgerRules.CanAdd(state.Today, pair.Key))
                    state.Today.Add(pair.Key, pair.Value);
            Save(key, state);
            if (key == MainKey)
                ConverterDue = 0;
            CashBalance.Recorded(entry);
            SuiteWindow.Dirty = true;
        }

        internal static void Touch()
        {
            if (Enabled)
                AdvanceDay(Day());
        }

        private static void AdvanceDay(int day)
        {
            if (day < 0)
                return;
            var state = Restore(MainKey, Read(MainKey, ""));
            if (state.Day < day)
                Save(MainKey, LedgerRules.Roll(state, day));
        }
    }
}
