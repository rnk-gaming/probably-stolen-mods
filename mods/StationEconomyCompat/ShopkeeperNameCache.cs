using System;

namespace StationEconomyCompat
{
    internal sealed class ShopkeeperNameCache
    {
        private readonly Func<string> sur, giv, full;
        private readonly Func<double> clock;
        private bool attempted;
        private double lastAttempt;
        private ShopkeeperNames names;

        internal ShopkeeperNameCache(Func<string> sur, Func<string> giv, Func<string> full, Func<double> clock)
        {
            this.sur = sur;
            this.giv = giv;
            this.full = full;
            this.clock = clock;
        }

        internal ShopkeeperNames Read()
        {
            double now = clock();
            if (attempted && now >= lastAttempt && now - lastAttempt < 1d)
                return names;
            // Failed reads are throttled too, and never return an older, partial name.
            attempted = true;
            lastAttempt = now;
            ShopkeeperNames previous = names;
            names = null;
            string family = sur(), given = giv(), complete = full();
            var read = previous != null && previous.Matches(family, given, complete)
                ? previous : new ShopkeeperNames(family, given, complete);
            names = read;
            return read;
        }
    }
}
