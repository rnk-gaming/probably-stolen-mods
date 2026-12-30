using System;

namespace ScavengingPool
{
    // The game's outings counter falls during the night, so retain the highest count per day.
    internal static partial class Pool
    {
        internal static Func<int> Trips = OutingsTonight;
        internal static Func<int> Visits = () => PlayerStore.Instance.visitLeftTonight;
        internal static Func<bool> Counting = () => PoolMod.CountTrips == null || PoolMod.CountTrips.Value;
        internal static Func<int> FixedRounds = () => PoolMod.Rounds == null ? 0 : PoolMod.Rounds.Value;
        internal static Func<int> Cap = () => PoolMod.MostTrips == null ? 4 : PoolMod.MostTrips.Value;
        internal static Func<bool> ReadTransitQuota = () =>
            PoolMod.ReadTransitQuota == null || PoolMod.ReadTransitQuota.Value;

        internal const string RoundsDayKey = "rounds_day", RoundsKey = "rounds_most";
        internal const string LeavingDayKey = "leaving_day", LeavingKey = "leaving_most";
        private const string RoundsQuotaKey = "rounds_from_quota", LeavingQuotaKey = "leaving_from_quota";
        private const string RuleKey = "trips_rule", SourceDayKey = "trips_source_day";
        private const string SourceKey = "trips_read_quota", LogDayKey = "trips_logged_day";
        private const int TripRule = 210;

        internal static void SavedRecords(Action<string, int> add) =>
            LocalMods.ReportNotes.Records(PoolMod.Id, add, DayKey, UsedKey, RoundsDayKey, RoundsKey,
                LeavingDayKey, LeavingKey, RoundsQuotaKey, LeavingQuotaKey, RuleKey, SourceDayKey,
                SourceKey, LogDayKey);

        private static int knownDay = int.MinValue, knownMost = -1;
        private static int leavingMost = -1;
        private static bool knownQuota, leavingQuota;
        private static bool retryLeavingQuota;
        private static bool useQuota;
        private static int loggedDay = int.MinValue;
        private static readonly Action leaving = NoteDeparture;

        internal static int RoundsNow()
        {
            if (!Counting())
                return 1;
            int setting = FixedRounds();
            int trips = 1;
            if (setting <= 0)
            {
                try
                {
                    trips = Trips();
                }
                catch (Exception error)
                {
                    Fault("counting the night's outings", error);
                }
            }
            return Night.RoundsFor(setting, trips, setting > 0 ? Night.MostRounds : Cap());
        }

        // Prefer a departure count: travel mods may include the way home while outside.
        // Before the first departure, keep the previous maximum-seen fallback.
        private static int OutingsTonight()
        {
            if (!HasStore())
                return 1;
            int today = Today();
            if (today < 0)
                return Math.Max(1, ReadTrips(ReadTransitQuota(), out _));
            // The open panel asks every frame. Read saved data only on a day change or load.
            if (knownDay != today)
                ReadDay(today);
            if (leavingMost >= 0)
            {
                // Retry a fallback once after each departure or load, not every frame.
                if (retryLeavingQuota)
                {
                    retryLeavingQuota = false;
                    if (useQuota && !leavingQuota && TransitQuotaReader.TryRead(out int total))
                        RememberLeaving(today, total, true);
                }
                return Math.Max(1, leavingMost);
            }
            int now = ReadTrips(useQuota, out bool fromQuota);
            if ((fromQuota && !knownQuota) || (fromQuota == knownQuota && now > knownMost))
            {
                WriteTripCount(RoundsKey, RoundsQuotaKey, RoundsDayKey, today, now, fromQuota);
                knownMost = now;
                knownQuota = fromQuota;
            }
            LogTonight(today, knownMost, knownQuota);
            return Math.Max(1, knownMost);
        }

        private static void ReadDay(int today)
        {
            // Old counting rules could retain a card-inflated count. Invalidate both
            // days before marking migration complete, so a failed write retries safely.
            if (Read(RuleKey, 0) != TripRule)
            {
                Write(RoundsDayKey, -1);
                Write(LeavingDayKey, -1);
                Write(SourceDayKey, -1);
                Write(LogDayKey, -1);
                Write(RuleKey, TripRule);
            }
            int fallback = Read(RoundsDayKey, -1) == today ? Read(RoundsKey, 0) : -1;
            int departure = Read(LeavingDayKey, -1) == today ? Read(LeavingKey, 0) : -1;
            bool source;
            if (Read(SourceDayKey, -1) == today)
                source = Read(SourceKey, 1) != 0;
            else
            {
                source = ReadTransitQuota();
                // Invalidate first: a partial write cannot change another night's source.
                Write(SourceDayKey, -1);
                Write(SourceKey, source ? 1 : 0);
                Write(SourceDayKey, today);
            }
            useQuota = source;
            loggedDay = Read(LogDayKey, -1);
            knownQuota = fallback >= 0 && Read(RoundsQuotaKey, 0) != 0;
            leavingQuota = departure >= 0 && Read(LeavingQuotaKey, 0) != 0;
            knownMost = fallback;
            leavingMost = departure;
            knownDay = today;
            retryLeavingQuota = true;
        }

        private static int ReadTrips(bool quota, out bool fromQuota)
        {
            if (quota && TransitQuotaReader.TryRead(out int total))
            {
                fromQuota = true;
                return total;
            }
            fromQuota = false;
            return Math.Max(0, Visits());
        }

        private static void LogTonight(int today, int raw, bool fromQuota)
        {
            if (loggedDay == today)
                return;
            loggedDay = today;
            try
            {
                Write(LogDayKey, today);
                string source = fromQuota ? "Transit Quota's quota" : "the game's outings";
                int cap = Math.Max(1, Math.Min(Night.MostRounds, Cap()));
                Log("[Scavenging Pool] trips tonight: " + Night.RoundsFor(0, raw, cap)
                    + " (" + source + " " + raw + ", cap " + cap + ").");
            }
            catch (Exception error)
            {
                Fault("logging tonight's trips", error);
            }
        }

        internal static void Leaving() => Guard("noting outings when leaving", leaving);

        private static void NoteDeparture()
        {
            if (!HasStore())
                return;
            if (!Counting() || FixedRounds() > 0)
                return;
            int today = Today();
            if (today < 0)
                return;
            if (knownDay != today)
                ReadDay(today);
            int now = ReadTrips(useQuota, out bool fromQuota);
            if (!fromQuota && knownQuota)
            {
                now = knownMost;
                fromQuota = true;
            }
            RememberLeaving(today, now, fromQuota);
            retryLeavingQuota = true;
            LogTonight(today, leavingMost, leavingQuota);
        }

        private static void RememberLeaving(int today, int now, bool fromQuota)
        {
            if (leavingQuota && !fromQuota)
                return;
            if (fromQuota == leavingQuota && now <= leavingMost)
                return;
            WriteTripCount(LeavingKey, LeavingQuotaKey, LeavingDayKey, today, now, fromQuota);
            leavingMost = now;
            leavingQuota = fromQuota;
        }

        // Commit the number and source before the day, as with the attempts used.
        private static void WriteTripCount(
            string countKey, string quotaKey, string dayKey, int today, int count, bool fromQuota)
        {
            Write(countKey, count);
            Write(quotaKey, fromQuota ? 1 : 0);
            if (Read(dayKey, -1) != today)
                Write(dayKey, today);
        }

        // The cached counters belong to one save; game loads forget them.
        internal static void Forget()
        {
            knownDay = int.MinValue;
            knownMost = -1;
            leavingMost = -1;
            knownQuota = leavingQuota = false;
            loggedDay = int.MinValue;
        }
    }
}
