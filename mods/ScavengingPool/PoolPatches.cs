using System;
using HarmonyLib;

namespace ScavengingPool
{
    // Last, so that what other mods add to one trip's attempts is multiplied too.
    [HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.GetMaxScavAttempts))]
    [HarmonyPriority(Priority.Last)]
    internal static class NightlyAttemptsPatch
    {
        private static void Postfix(ref int __result)
        {
            try
            {
                Pool.PerTrip = __result;
                if (Pool.On && __result > 0)
                    __result = Night.Pool(__result, Pool.RoundsNow());
            }
            catch (Exception error)
            {
                Pool.Fault("working out the night's attempts", error);
            }
        }
    }

    // The game sets the count to zero on every arrival at the dumping ground.
    [HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.ResetScavenging))]
    internal static class RestoreNightOnArrivalPatch
    {
        private static readonly Action restore = RestoreUsedAttempts;
        private static void Postfix() => Pool.Guard("putting back the night's used attempts", restore);

        private static void RestoreUsedAttempts()
        {
            if (FindProtection.Fits())
                HeldFinds.Reset();
            if (!Pool.On || !Pool.HasStore())
                return;
            int used = Pool.Remembered();
            if (used > 0)
                Pool.SetCount(used);
        }
    }

    // The finalizer runs however the search ended, also when another mod stopped it.
    [HarmonyPatch(typeof(ScavHelper), nameof(ScavHelper.ScavengeDumpingGrounds))]
    internal static class RememberSearchPatch
    {
        internal const int Unknown = int.MinValue;

        private static void Prefix(out int __state, bool __runOriginal)
        {
            __state = Unknown;
            try
            {
                // Even catch-up would change the displayed counter on a refused press.
                if (!__runOriginal || HeldFinds.BlocksSearch() || !Pool.HasStore())
                    return;
                Pool.CatchUp();
                __state = Pool.Count();
            }
            catch (Exception error)
            {
                Pool.Fault("reading the count before a search", error);
            }
        }

        private static void Finalizer(int __state)
        {
            try
            {
                if (__state == Unknown || !Pool.HasStore())
                    return;
                Pool.AfterSearch(__state, Pool.Count());
            }
            catch (Exception error)
            {
                Pool.Fault("remembering the night's used attempts", error);
            }
        }
    }
}
