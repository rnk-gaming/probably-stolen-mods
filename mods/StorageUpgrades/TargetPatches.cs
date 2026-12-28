using System;
using HarmonyLib;
using LocalMods;
namespace StorageUpgrades
{
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayTarget))]
    internal static class MayTargetPatch
    {
        internal static bool Suppress;
        private static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            __result = StorageTargeting.Verdict(__instance, targetItem, __result);
        }
    }
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanTarget))]
    internal static class CanTargetPatch
    {
        private static void Postfix(GameItem __instance, GameItem targetItem, ref bool __result)
        {
            __result = StorageTargeting.Verdict(__instance, targetItem, __result);
        }
    }
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target))]
    internal static class TargetPatch
    {
        private static readonly Func<GameItem, GameItem, bool> ApplyMachine = MachineStorage.Apply;
        private static readonly Func<GameItem, GameItem, bool> ReadyMachine = MachineStorage.CanApply;
        private static readonly Func<GameItem, GameItem, bool> ApplyStorage = Storage.Apply;
        private static readonly Func<GameItem, GameItem, bool> ReadyStorage = Storage.CanApply;

        internal static Func<GameItem, GameItem, bool> GameAllows = (source, target) =>
        {
            bool before = MayTargetPatch.Suppress;
            MayTargetPatch.Suppress = true;
            // An error thrown by the game or another mod here is theirs and is not hidden.
            try
            {
                return source.MayTarget(target) && source.CanTarget(target);
            }
            finally { MayTargetPatch.Suppress = before; }
        };

        private static bool Prefix(GameItem __instance, GameItem targetItem)
        {
            if (MachineStorage.Pair(__instance, targetItem))
                return ApplyOrPass(__instance, targetItem, ApplyMachine, ReadyMachine);
            if (Storage.Pair(__instance, targetItem))
                return ApplyOrPass(__instance, targetItem, ApplyStorage, ReadyStorage);
            return true;
        }

        private static bool ApplyOrPass(GameItem source, GameItem target, Func<GameItem, GameItem, bool> apply,
            Func<GameItem, GameItem, bool> ready)
        {
            if (Apply(source, target, apply, ready))
            {
                DropEnding.Used(source, target);
                return false;
            }
            return GameAllows(source, target);
        }

        private static bool Apply(GameItem source, GameItem target, Func<GameItem, GameItem, bool> apply,
            Func<GameItem, GameItem, bool> ready)
        {
            try
            {
                return Material.Held(source, () => Material.Dropped(source, target, apply, () => false, false,
                    Storage.Switch("stack_steps"), ready, source.identifier == "metal_ingot"));
            }
            catch (Exception error)
            {
                Storage.Fault("storage drop", error);
                return false;
            }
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

    internal static class StorageTargeting
    {
        internal static bool Verdict(GameItem source, GameItem target, bool original)
        {
            if (MayTargetPatch.Suppress)
                return original;
            if (MachineStorage.Pair(source, target))
                return MachineStorage.Verdict(source, target, original);
            if (Storage.Pair(source, target))
                return Storage.Verdict(source, target, original);
            return original;
        }
    }
}
