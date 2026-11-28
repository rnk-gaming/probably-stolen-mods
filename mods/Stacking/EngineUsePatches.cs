using System;
using HarmonyLib;

namespace Stacking
{
    // First priority presents one unit to every later prefix on a target use.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target))]
    [HarmonyPriority(Priority.First)]
    internal static class TargetPatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static void Prefix(GameItem __instance, out Use __state)
        {
            __state = null;
            if (!Runtime.Own)
                return;
            try
            {
                __state = OneUnit.Begin(__instance);
                if (__state != null)
                    __state.OnTarget = true;
            }
            catch (Exception error)
            {
                EngineRules.Fault("starting the use of a stack", error);
            }
        }

        // Always restore the count; only a successful drop can continue using units.
        private static void Finalizer(GameItem __instance, GameItem targetItem, Use __state, Exception __exception)
        {
            if (!Runtime.Own)
                return;
            try
            {
                OneUnit.End(__state);
            }
            catch (Exception error)
            {
                EngineRules.Fault("ending the use of a stack", error);
                return;
            }
            if (__state == null || __exception != null)
                return;
            try
            {
                WholeStack.Run(__instance, targetItem, __state.Count, __state.Home);
            }
            catch (Exception error)
            {
                EngineRules.Fault("using the rest of a stack", error);
            }
        }
    }

    // Mod-registered behaviours run inside the same target drop.
    [HarmonyPatch(typeof(ItemBehaviourManager), nameof(ItemBehaviourManager.Target))]
    [HarmonyPriority(Priority.First)]
    internal static class BehaviourTargetPatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static void Prefix(GameItem source, out Use __state)
        {
            __state = null;
            if (!Runtime.Own)
                return;
            try
            {
                __state = OneUnit.Begin(source);
            }
            catch (Exception error)
            {
                EngineRules.Fault("starting the use of a stack", error);
            }
        }

        private static void Finalizer(Use __state) => FinishUse(__state, "ending the use of a stack");

        internal static void FinishUse(Use use, string where)
        {
            if (!Runtime.Own)
                return;
            try
            {
                OneUnit.End(use);
            }
            catch (Exception error)
            {
                EngineRules.Fault(where, error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.Destroy))]
    [HarmonyPriority(Priority.First)]
    internal static class DestroyPatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static bool Prefix(GameItemElement __instance)
        {
            if (!Runtime.Own)
                return true;
            try
            {
                // Open uses settle at their end; remembered delayed uses take one now.
                return !OneUnit.Intercept(__instance) && !Later.Take(__instance);
            }
            catch (Exception error)
            {
                EngineRules.Fault("the check before an item is destroyed", error);
                return true;
            }
        }
    }
}
