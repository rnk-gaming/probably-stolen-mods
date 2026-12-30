using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Backpacks
{
    [HarmonyPatch]
    internal static class BackpackJacksonPatch
    {
        internal static MethodBase TargetMethod() => AccessTools.Method(typeof(StoreClientList),
            "PlaceInventorInventory", new[] { typeof(bool) });
        internal static bool Prepare() => ReportNotes.Fits(TargetMethod() is MethodInfo method && method.IsStatic
            && method.ReturnType == typeof(void), "StoreClientList.PlaceInventorInventory has changed.");
        internal static void Prefix(bool isVisitingPlayerStore, out bool[] __state)
        {
            __state = null;
            try
            {
                __state = new[] { BackpackSources.Placing, BackpackSources.Visiting };
                if (!BackpackSources.Enabled())
                    return;
                BackpackSources.Placing = true;
                BackpackSources.Visiting = isVisitingPlayerStore;
            }
            catch (Exception error)
            {
                BackpackSources.Placing = false;
                Storage.Fault("backpack Jackson visit", error);
            }
        }
        internal static void Finalizer(bool[] __state)
        {
            if (__state == null || __state.Length != 2)
                return;
            BackpackSources.Placing = __state[0];
            BackpackSources.Visiting = __state[1];
        }
    }

    [HarmonyPatch]
    internal static class BackpackDumpPatch
    {
        internal static MethodBase TargetMethod() => AccessTools.Method(typeof(ScavHelper), "GetRandomScavengedItem",
            new[] { typeof(GameItem).MakeByRefType() });
        internal static bool Prepare() => ReportNotes.Fits(TargetMethod() is MethodInfo method && method.IsStatic
            && method.ReturnType == typeof(List<GameItem>)
            && method.GetParameters()[0].IsOut, "ScavHelper.GetRandomScavengedItem has changed.");
        internal static void Postfix(List<GameItem> __result) => BackpackSources.Dump(__result);
    }
}
