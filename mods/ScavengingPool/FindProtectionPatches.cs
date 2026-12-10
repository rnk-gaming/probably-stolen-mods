using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ScavengingPool
{
    [HarmonyPatch]
    internal static class HoldSearchFindsPatch
    {
        private static bool Prepare() => FindProtection.SafeFits();
        private static MethodBase TargetMethod() => FindProtection.Search;
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(out object __state) => HeldFinds.Start(out __state);
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(object __state, bool __runOriginal) => HeldFinds.Finish(__state, __runOriginal);
        // A void finalizer clears exceptional/skipped searches without suppressing their exception.
        private static void Finalizer(object __state) => HeldFinds.End(__state);
    }

    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class CaptureScavengedFindsPatch
    {
        private static bool Prepare() => FindProtection.SafeFits();
        private static MethodBase TargetMethod() => FindProtection.Loot;
        private static void Postfix(List<GameItem> __result) => HeldFinds.Capture(__result);
    }

    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class CaptureFinalScavengedFindsPatch
    {
        private static bool Prepare() => FindProtection.SafeLateCaptureFits();
        private static MethodBase TargetMethod() => FindProtection.LateLoot;
        // The game places this same list next; other mods can add finds after the loot roll.
        private static void Postfix(List<GameItem> __0) => HeldFinds.CaptureFinal(__0);
    }

    [HarmonyPatch]
    internal static class RetryHeldFindsPatch
    {
        private static bool Prepare() => FindProtection.SafeFits();
        private static MethodBase TargetMethod() => FindProtection.Tick;
        private static void Postfix(bool __runOriginal)
        {
            if (__runOriginal)
                HeldFinds.Tick();
        }
    }

    [HarmonyPatch]
    internal static class DiscardHeldFindsPatch
    {
        private static bool Prepare() => FindProtection.SafeFits();
        private static MethodBase TargetMethod() => FindProtection.Depart;
        private static void Postfix() => HeldFinds.Leave();
    }
}
