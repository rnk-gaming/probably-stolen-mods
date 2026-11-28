using System;

namespace ScavengingPool
{
    // The night's used attempts, independent of how its trips are counted.
    internal static partial class Pool
    {
        internal static Func<int> Today = () => StoreStation.GetDayCounter();
        private static readonly Func<string, int, int> readCurrent =
            (key, missing) => ModHelper.GetModDataInt(PoolMod.Id, key, missing);
        private static readonly Func<string, int, int> readOld =
            (key, missing) => ModHelper.GetModDataInt(PoolMod.OldId, key, missing);
        internal static Func<string, int, int> Read =
            (key, fallback) => Night.ReadSavedFor(fallback, key, readCurrent, readOld);
        internal static Action<string, int> Write = (key, value) => ModHelper.SetModDataInt(PoolMod.Id, key, value);
        internal static Func<bool> HasStore = () => PlayerStore.HasInstance;
        internal static Func<int> Count = () => PlayerStore.Instance.scavengingAttempts;
        internal static Action<int> SetCount = value => PlayerStore.Instance.scavengingAttempts = value;
        // Asking runs all allowance patches, including ours which records the incoming per-trip value.
        internal static Action AskMost = () => ScavHelper.GetMaxScavAttempts();
        internal const string DayKey = "night_day", UsedKey = "night_used";
        internal static int PerTrip;
        internal static bool On => PoolMod.Enabled == null || PoolMod.Enabled.Value;
        internal static bool PerRound => PoolMod.RiskPerRound == null || PoolMod.RiskPerRound.Value;

        // Write the count before the day: a failed second write must never carry an
        // old night's count into this one. An unknown day is not saved.
        internal static void Remember(int used)
        {
            int today = Today();
            if (today < 0)
                return;
            bool newDay = Read(DayKey, -1) != today;
            if (newDay || Read(UsedKey, 0) != used)
                Write(UsedKey, used);
            if (newDay)
                Write(DayKey, today);
        }

        // The game's counter restarts on arrival while pooling is off. Add each
        // search's delta so enabling pooling again retains the whole night's use.
        internal static void AfterSearch(int before, int after)
        {
            long added = (long)after - before;
            if (added <= 0)
                return;
            long total = Remembered() + added;
            if (On && after > total)
                total = after;
            Remember(total > int.MaxValue ? int.MaxValue : (int)total);
        }

        // Enabling pooling without another arrival can leave the game counter behind.
        internal static void CatchUp()
        {
            if (!On)
                return;
            int total = Remembered();
            if (Count() < total)
                SetCount(total);
        }

        internal static int Remembered() => Night.OnArrival(Today(), Read(DayKey, -1), Read(UsedKey, 0));
    }
}
