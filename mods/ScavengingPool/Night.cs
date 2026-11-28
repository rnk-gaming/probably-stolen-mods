using System;

namespace ScavengingPool
{
    // Pure rules: the game's per-trip allowance and day counter are supplied by the caller.
    internal static class Night
    {
        internal const int MostRounds = 10;

        // Mod data has no presence query; the counters never use int.MinValue.
        internal static int ReadSaved(int fallback, Func<int, int> current, Func<int, int> old)
        {
            return ReadSavedFor(fallback, (current, old),
                static (sources, missing) => sources.current(missing),
                static (sources, missing) => sources.old(missing));
        }

        // A supplied key lets production share this rule without capturing delegates per lookup.
        internal static int ReadSavedFor<T>(
            int fallback, T key, Func<T, int, int> current, Func<T, int, int> old)
        {
            int value = current(key, int.MinValue);
            if (value != int.MinValue)
                return value;
            value = old(key, int.MinValue);
            return value == int.MinValue ? fallback : value;
        }

        internal static int Pool(int perTrip, int rounds)
        {
            if (perTrip <= 0)
                return perTrip;
            if (rounds < 1)
                rounds = 1;
            if (rounds > MostRounds)
                rounds = MostRounds;
            long pool = (long)perTrip * rounds;
            return pool > int.MaxValue ? int.MaxValue : (int)pool;
        }

        // The game's wound chances rise with the attempts used within a trip.
        internal static int InRound(int used, int perTrip)
        {
            if (used <= 0)
                return 0;
            return perTrip <= 0 ? used : used % perTrip;
        }

        internal static int OnArrival(int today, int rememberedDay, int rememberedUsed)
        {
            return today >= 0 && rememberedDay == today && rememberedUsed > 0 ? rememberedUsed : 0;
        }

        // A fixed setting wins; only automatic counting uses the cap.
        internal static int RoundsFor(int setting, int tripsTonight, int cap)
        {
            int rounds = setting > 0 ? setting : tripsTonight;
            if (setting <= 0)
                rounds = Math.Min(rounds, Math.Max(1, Math.Min(MostRounds, cap)));
            if (rounds < 1)
                return 1;
            return rounds > MostRounds ? MostRounds : rounds;
        }
    }
}
