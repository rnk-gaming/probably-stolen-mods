using System;
using HarmonyLib;

namespace Stacking
{
    // An open use prevents re-entry while the handler sees only one unit.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayActivateSlotItem))]
    internal static class MayActivatePatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static void Postfix(GameItem __instance, ref bool __result) =>
            RefuseWhileInUse(__instance, ref __result);

        internal static void RefuseWhileInUse(GameItem item, ref bool result)
        {
            if (!OneUnit.Active)
                return;
            try
            {
                if (result && EngineRules.BlocksActivation(item))
                    result = false;
            }
            catch (Exception error)
            {
                EngineRules.Fault("checking activation", error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanActivateSlotItem))]
    internal static class CanActivatePatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static void Postfix(GameItem __instance, ref bool __result) =>
            MayActivatePatch.RefuseWhileInUse(__instance, ref __result);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.ActivateSlotItem))]
    [HarmonyPriority(Priority.First)]
    internal static class ActivatePatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static bool Prefix(GameItem __instance, out Use __state)
        {
            __state = null;
            if (!OneUnit.Active)
                return true;
            try
            {
                if (EngineRules.BlocksActivation(__instance))
                    return false;
                ConfirmationGuard.Forget(__instance);
                if (Runtime.Own || Bridge.SkipsUse(__instance))
                    __state = OneUnit.Begin(__instance);
                else if (ConfirmationGuard.Installed && EngineRules.IsStack(__instance))
                {
                    // Economy settles before the player can answer. Observe the activation
                    // without opening a one-unit use or changing the count it snapshots.
                    __state = OneUnit.Observe(__instance);
                }
                if (__state != null)
                {
                    __state.OuterActivation = ConfirmationGuard.Activating;
                    ConfirmationGuard.Activating = __state;
                }
            }
            catch (Exception error)
            {
                EngineRules.Fault("the check before an item is activated", error);
            }
            return true;
        }

        private static void Finalizer(Use __state, Exception __exception)
        {
            if (__state == null || !OneUnit.Active)
                return;
            ConfirmationGuard.Activating = __state.OuterActivation;
            try
            {
                OneUnit.End(__state);
                // A handler can throw after opening a dialog the player can still confirm.
                if (__state.Consumed || __state.Changed || __state.Stack.unitCount < __state.Count)
                    ConfirmationGuard.Forget(__state.Stack);
            }
            catch (Exception error)
            {
                ConfirmationGuard.Forget(__state.Stack);
                EngineRules.Fault("ending the activation of a stack", error);
            }
        }
    }
}
