using System;
using HarmonyLib;
using LocalMods;
namespace Backpacks
{
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayTarget))]
    internal static class BackpackMayTargetUpgradePatch
    {
        internal static bool Suppress;
        private static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            if (Suppress)
                return;
            if (Backpacks.Pair(__instance, targetItem))
                __result = Backpacks.Verdict(__instance, targetItem, __result)
                    || CompactedMaterial.CanTarget(__instance, targetItem);
        }
    }
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanTarget))]
    internal static class BackpackCanTargetUpgradePatch
    {
        private static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            if (BackpackMayTargetUpgradePatch.Suppress)
                return;
            if (Backpacks.Pair(__instance, targetItem))
                __result = Backpacks.Verdict(__instance, targetItem, __result)
                    || CompactedMaterial.CanTarget(__instance, targetItem);
        }
    }
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target))]
    internal static class BackpackTargetUpgradePatch
    {
        internal static Func<GameItem, GameItem, bool> GameAllows = (source, target) =>
        {
            bool before = BackpackMayTargetUpgradePatch.Suppress;
            BackpackMayTargetUpgradePatch.Suppress = true;
            // An error thrown by the game or another mod here is theirs and is not hidden.
            try
            {
                return source.MayTarget(target) && source.CanTarget(target);
            }
            finally
            {
                BackpackMayTargetUpgradePatch.Suppress = before;
            }
        };

        private static bool Prefix(GameItem __instance, GameItem targetItem)
        {
            if (CompactedMaterial.NeedsTargetUse(__instance, targetItem))
            {
                if (GameAllows(__instance, targetItem))
                    return true;
                CompactedMaterial.UseOn(__instance, targetItem);
                DropEnding.Used(__instance, targetItem);
                return false;
            }
            // A compacted source with its own use delegate keeps that route, even
            // when only our contained-material check allowed the hover.
            if (CompactedMaterial.Kind(__instance) != null && __instance.onThisTargetItemFunc != null)
                return true;
            if (!Backpacks.Pair(__instance, targetItem))
                return true;
            if (Drops.Handles(targetItem) && !CompactedMaterial.UsingOn(targetItem))
            {
                Drops.GroupTargeted(__instance, targetItem);
                return GameAllows(__instance, targetItem);
            }
            if (Material.Held(__instance, () => Backpacks.Dropped(__instance, targetItem)))
            {
                DropEnding.Used(__instance, targetItem);
                return false;
            }
            return GameAllows(__instance, targetItem);
        }

        // The frame is opened before any other prefix and closed after every postfix.
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        private static void Enter(out Material.Frame __state) => __state = Material.Enter();

        private static void Postfix(GameItem __instance, GameItem targetItem, bool __runOriginal)
        {
            if (__runOriginal)
                DropEnding.Used(__instance, targetItem);
        }

        private static void Finalizer(Material.Frame __state) => Material.Leave(__state);
    }
}
