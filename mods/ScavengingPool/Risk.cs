using System;
using HarmonyLib;

namespace ScavengingPool
{
    // Both wound chances rise with attempts used. Show only the current trip's use
    // during calculation and restore the total afterwards, including exceptional exits.
    internal static class Risk
    {
        internal const int Untouched = -1;
        private static bool asking;

        internal static int Lower()
        {
            try
            {
                if (asking || !Pool.On || !Pool.PerRound || !Pool.HasStore())
                    return Untouched;
                asking = true;
                try
                {
                    // Events and perks can change the allowance mid-night. Asking runs
                    // other patches; the flag prevents a recursive wound question looping.
                    Pool.AskMost();
                }
                finally
                {
                    asking = false;
                }
                int used = Pool.Count();
                int shown = Night.InRound(used, Pool.PerTrip);
                if (shown == used)
                    return Untouched;
                Pool.SetCount(shown);
                return used;
            }
            catch (Exception error)
            {
                Pool.Fault("lowering the count for a wound chance", error);
                return Untouched;
            }
        }

        internal static void PutBack(int used)
        {
            if (used == Untouched)
                return;
            try
            {
                if (Pool.HasStore())
                    Pool.SetCount(used);
            }
            catch (Exception error)
            {
                Pool.Fault("putting the count back after a wound chance", error);
            }
        }
    }

    [HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.GetMinorWoundChance))]
    [HarmonyPriority(Priority.First)]
    internal static class MinorWoundPerTripPatch
    {
        private static void Prefix(out int __state) => __state = Risk.Lower();
        private static void Finalizer(int __state) => Risk.PutBack(__state);
    }

    [HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.GetMajorWoundChance))]
    [HarmonyPriority(Priority.First)]
    internal static class MajorWoundPerTripPatch
    {
        private static void Prefix(out int __state) => __state = Risk.Lower();
        private static void Finalizer(int __state) => Risk.PutBack(__state);
    }
}
