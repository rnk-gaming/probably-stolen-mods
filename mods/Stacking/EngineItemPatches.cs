using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    [HarmonyPatch(typeof(DirectoryMaster), nameof(DirectoryMaster.Item), new[] { typeof(string), typeof(bool) })]
    internal static class ItemCreatedPatch
    {
        private static bool Prepare() => GameShape.Ready;
        private static void Postfix(string identifier, GameItem __result)
        {
            try
            {
                TargetFrames.Created(__result);
                if (Runtime.Own)
                    EngineRules.Attach(__result, identifier);
            }
            catch (Exception error)
            {
                EngineRules.Fault("preparing a new item", error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetSplitItem))]
    internal static class SplitPatch
    {
        private static bool Prepare() => GameShape.Ready;
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(GameItem __instance, GameItem __result)
        {
            try
            {
                // A lower limit can split the returned supply across several places in either engine.
                if (TargetFrames.Current is { Pour: true } frame && __instance != frame.Source
                    && __result != null && __instance != __result)
                    (frame.PourSplits ??= new List<(GameItem, GameItem)>()).Add((__instance, __result));
                if (!Runtime.Own || __instance == null || __result == null || ReferenceEquals(__instance, __result)
                    || __result.parentInventory != null || __instance.identifier != __result.identifier
                    || !EngineRules.HasState(__instance))
                    return;
                EngineRules.CopyUnit(__instance, __result);
            }
            catch (Exception error)
            {
                EngineRules.Fault("copying a stack's state to a split-off item", error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetCurrentValue))]
    internal static class CurrentValuePatch
    {
        private static bool Prepare() => GameShape.Ready;

        // A void prefix whose only out argument is its own state also runs after a rival skips the original.
        [HarmonyPriority(Priority.First)]
        private static void Prefix(GameItem __instance, out bool __state) =>
            __state = ValueCalls.Begin(ref ValueCalls.Current, __instance);

        private static void Postfix(GameItem __instance, ref long __result, MethodBase __originalMethod)
        {
            if (ValueCalls.IsOnly(ValueCalls.Current, __instance))
                StackValue(__instance, ref __result, __originalMethod);
        }

        private static void Finalizer(GameItem __instance, bool __state)
        {
            if (__state)
                ValueCalls.End(ref ValueCalls.Current, __instance);
        }

        internal static void StackValue(GameItem item, ref long result, MethodBase method)
        {
            if (!Runtime.Own)
                return;
            try
            {
                if (TooltipValue.ReadingUnit(item))
                    return;
                if (EngineRules.IsStack(item) && !ForeignStackValue.Handles(item, method))
                    result = EngineRules.Times(result, item.unitCount);
            }
            catch (Exception error)
            {
                EngineRules.Fault("valuing a stack", error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetNegociatedValue), new Type[0])]
    internal static class NegotiatedValuePatch
    {
        private static bool Prepare() => GameShape.Ready;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(GameItem __instance, out bool __state) =>
            __state = ValueCalls.Begin(ref ValueCalls.Negotiated, __instance);

        private static void Postfix(GameItem __instance, ref long __result, MethodBase __originalMethod)
        {
            if (ValueCalls.IsOnly(ValueCalls.Negotiated, __instance))
                CurrentValuePatch.StackValue(__instance, ref __result, __originalMethod);
        }

        private static void Finalizer(GameItem __instance, bool __state)
        {
            if (__state)
                ValueCalls.End(ref ValueCalls.Negotiated, __instance);
        }
    }
}
