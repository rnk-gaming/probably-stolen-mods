using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace LocalMods
{
    [HarmonyPatch]
    internal static class SingleDropEndingPatch
    {
        private static MethodBase TargetMethod() => DropEnding.SingleMethod();
        private static bool Prepare() => DropEnding.Prepare(DropEnding.SingleFits);

        [HarmonyPriority(Priority.First)]
        private static void Prefix(object __instance, bool __0, GameItemElement ___currentItem,
            GameItem ___lastItem, int ___currentRemove, out DropEnding.Drop __state) =>
            __state = DropEnding.Begin(__0, ___currentItem, ___lastItem, ___currentRemove, __instance);

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(DropEnding.Drop __state, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Report(__state);
        }

        private static void Finalizer(DropEnding.Drop __state) => DropEnding.End(__state);
    }

    [HarmonyPatch]
    internal static class GroupDropEndingPatch
    {
        private static MethodBase TargetMethod() => DropEnding.GroupMethod();
        private static bool Prepare() => DropEnding.Prepare(DropEnding.GroupFits);

        [HarmonyPriority(Priority.First)]
        private static void Prefix(List<GameItemElement> ___selectedItems, out DropEnding.Drop __state) =>
            __state = DropEnding.BeginGroup(___selectedItems);

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(DropEnding.Drop __state, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Report(__state);
        }

        private static void Finalizer(DropEnding.Drop __state) => DropEnding.End(__state);
    }
}
