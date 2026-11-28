using System;

namespace FarmStoryTweaks
{
    internal static class StockRules
    {
        internal const int DefaultUnownedChance = 25;
        internal const int DefaultOwnedChance = 5;

        internal static bool Offered(bool owns, int unownedChance, int ownedChance, Func<int, bool> roll)
        {
            int chance = owns ? ownedChance : unownedChance;
            if (chance <= 0)
                return false;
            return chance >= 100 || roll(chance);
        }
    }
}
