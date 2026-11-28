using System;
using HarmonyLib;

namespace Stacking
{
    // Unpacking can destroy the item after a confirmation dialog. Such a stack needs
    // to be split first because an open one-unit use cannot span that dialog.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayActivateSlotItem))]
    internal static class MayActivatePatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static void Postfix(GameItem __instance, ref bool __result) =>
            RefuseStack(__instance, ref __result);

        internal static void RefuseStack(GameItem item, ref bool result)
        {
            if (!Runtime.Own)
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
            MayActivatePatch.RefuseStack(__instance, ref __result);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.ActivateSlotItem))]
    [HarmonyPriority(Priority.First)]
    internal static class ActivatePatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static bool Prefix(GameItem __instance, out Use __state)
        {
            __state = null;
            if (!Runtime.Own)
                return true;
            try
            {
                if (EngineRules.BlocksActivation(__instance))
                    return false;
                if (EngineRules.ActivatesAsOne(__instance))
                    __state = OneUnit.Begin(__instance);
                else
                    EngineRules.NoteActivation(__instance);
            }
            catch (Exception error)
            {
                EngineRules.Fault("the check before an item is activated", error);
            }
            return true;
        }

        private static void Finalizer(Use __state) =>
            BehaviourTargetPatch.FinishUse(__state, "ending the activation of a stack");
    }
}
