using System;
using HarmonyLib;

namespace ShopkeepingSuite
{
    // Samples close intervals of synchronous transactions. Only the ledger entries belong in the save.
    internal static class CashBalance
    {
        private enum Phase { Active, Suspended, Early }
        private static Phase phase;
        private static PlayerStore owner;
        private static Reading last;
        private static long explained;
        [ThreadStatic] internal static int Depth;

        internal static bool Suspended => phase == Phase.Suspended;
        internal static bool SameStore => owner == null || DirectPayments.IsPlayer(owner);
        private static long Explained => explained - Ledger.ConverterDue;
        internal static void Recorded(Totals entry) => explained += LedgerRules.Net(entry);

        // During loading a prefix may route part of ModCash through the new reserve. The named entry
        // keeps the full amount, but only its cash part can explain a change since Early.
        internal static bool WaitingForReserve => owner != null && !last.Reserve.HasValue && StationReserve.Running;
        internal static long Accounted => Explained - DirectPayments.Pending();
        internal static void AccountForCash(long before, long change) => explained += change - (Accounted - before);

        internal readonly struct Reading
        {
            private readonly long cash;
            internal readonly long? Reserve;

            internal Reading(PlayerStore store, bool adjusted = false)
            {
                cash = DirectPayments.Cash(store) - (adjusted ? Accounted : 0);
                Reserve = phase == Phase.Active ? StationReserve.Reserve : null;
            }

            // An absent balance at either end is not zero. Only compare like with like.
            internal long ChangeSince(Reading before) => cash - before.cash + (Reserve - before.Reserve ?? 0);
        }

        internal static void Reset()
        {
            owner = null;
            last = default;
            explained = Ledger.ConverterDue = 0;
        }

        internal static void Loading()
        {
            Reset();
            phase = Phase.Suspended;
        }

        internal static void NewRun() => Loading();

        internal static void Loaded()
        {
            // Cash, day and saved records are ready at Early. Eco can still belong to the previous save.
            Ledger.Loaded();
            phase = Phase.Early;
            Collect();
            if (WaitingForReserve)
            {
                // ModHook reads the Late list when it fires. Follow Station Economy before its first Update.
                ModHook.OnGameLoadedLate -= Late;
                ModHook.OnGameLoadedLate += Late;
            }
        }

        internal static void Late()
        {
            if (phase == Phase.Early)
                Frame();
        }

        // A load can stop before either hook. The next frame or save ends the wait.
        internal static void Frame()
        {
            phase = Phase.Active;
            Collect();
        }

        internal static void Saving()
        {
            // InitialSave follows the scenario, its mod hook and the starting perks.
            phase = Phase.Active;
            Sample();
        }

        internal static void SettingsChanged()
        {
            try
            {
                Ledger.FlushConverter();
                if (!DirectPayments.Enabled)
                    Reset();
                else if (owner == null)
                    Collect();
            }
            catch (Exception error)
            {
                Failed(error);
            }
        }

        private static void Failed(Exception error)
        {
            Reset();
            SuiteMod.Fault("cash balance", error);
        }

        // StoreStation.StartDay runs before the day number changes.
        [HarmonyPriority(Priority.Last)]
        internal static void Sample() => Collect(flush: true);

        private static void Collect(bool flush = false)
        {
            if (Suspended || Depth != 0 || DirectPayments.Open)
                return;
            Depth++;
            try
            {
                // SettingsChanged sets owner to null when switched off. Never touch unavailable game fields.
                if (owner == null && !DirectPayments.Enabled)
                    return;
                var store = DirectPayments.Player();
                if (owner != null && store != owner)
                    Reset();
                if (store == null)
                    return;
                if (flush)
                    Ledger.FlushConverter();
                bool opening = owner == null;
                if (opening && !StationReserve.Running)
                    phase = Phase.Active;
                var now = new Reading(store);
                if (!opening && !now.Reserve.HasValue)
                    return;
                if (store == owner)
                {
                    // The first live reserve is its own baseline. Keep cash changes since Early or InitialSave.
                    long change = now.ChangeSince(last);
                    long remainder = change - Explained;
                    if (remainder == 0 && change == 0 && last.Reserve.HasValue)
                        return;
                    if (remainder != 0 && DirectPayments.Enabled)
                        Ledger.Record(remainder > 0 ? "OtherIncome" : "PayMoney", Math.Abs(remainder));
                }
                owner = store;
                last = now;
                // A later flush moves this amount into the stored entries without changing Explained.
                explained = Ledger.ConverterDue;
            }
            catch (Exception error)
            {
                Failed(error);
            }
            finally
            {
                Depth--;
            }
        }
    }
}
