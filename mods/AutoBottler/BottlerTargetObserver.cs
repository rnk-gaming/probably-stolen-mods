using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace AutoBottler
{
    [HarmonyPatch]
    internal static class BottlerTargetObserver
    {
        private static MethodInfo TargetMethod() => AccessTools.DeclaredMethod(typeof(GameItem),
            nameof(GameItem.Target), new[] { typeof(GameItem) });

        private static bool Prepare() => DropEnding.Prepare(() =>
            MemberShape.DeclaredMethod(TargetMethod(), typeof(GameItem), nameof(GameItem.Target), false,
                typeof(void), typeof(GameItem)), "GameItem.Target");

        // A game action can succeed without a move or payment and can close its own gate.
        private static void Postfix(GameItem __instance, GameItem __0, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Used(__instance, __0);
        }
    }
}
