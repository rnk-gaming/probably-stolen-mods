using System;
using HarmonyLib;

namespace FaucetUpgrades
{
    [HarmonyPatch(typeof(WaterHelper), nameof(WaterHelper.UpdateContainerGoodType), new[] { typeof(GameItem) })]
    internal static class SludgeTypePatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();
        internal static Action<GameItem> RemoveWater = item => item.RemoveGameItemType("WATER");
        internal static void Postfix(GameItem __0) => FaucetRuntime.Guard("sludge goods type", __0, item =>
        {
            if (FaucetRuntime.Running && FaucetRuntime.Setting() && item != null && GameAccess.IsLiquid(item)
                && Operations.SludgeOnly(GameAccess.Liquids(item)))
                RemoveWater(item);
        });
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayStack), new[] { typeof(GameItem) })]
    internal static class FaucetStackPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();
        [HarmonyPriority(Priority.Last)]
        internal static void Postfix(GameItem __instance, GameItem __0, ref bool __result)
        {
            try
            {
                if (__result && FaucetRuntime.Current != null
                    && (SlotProtection.BlocksStack(__instance) || SlotProtection.BlocksStack(__0))
                    && FaucetRuntime.SlotsRunning)
                    __result = false;
            }
            catch (Exception error)
            {
                FaucetMod.Fault("keeping faucet slots single", error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanTarget), new[] { typeof(GameItem) })]
    internal static class FaucetSlotTargetPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();
        [HarmonyPriority(Priority.Last)]
        internal static void Postfix(GameItem __instance, GameItem __0, ref bool __result)
        {
            try
            {
                if (__result && FaucetRuntime.Current != null
                    && SlotProtection.RefuseTarget(__instance, __0) && FaucetRuntime.Running)
                    __result = false;
                FaucetMayTargetPatch.AllowUpgrade(__instance, __0, ref __result);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("protecting faucet slot use", error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayTarget), new[] { typeof(GameItem) })]
    internal static class FaucetMayTargetPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();

        internal static void Postfix(GameItem __instance, GameItem __0, ref bool __result) =>
            AllowUpgrade(__instance, __0, ref __result);

        internal static void AllowUpgrade(GameItem source, GameItem target, ref bool result)
        {
            try
            {
                if (!result && CanPay(source, target))
                    result = true;
            }
            catch (Exception error)
            {
                FaucetMod.Fault("allowing faucet upgrade use", error);
            }
        }

        internal static bool CanPay(GameItem source, GameItem target) => FaucetRuntime.Running
            && FaucetRuntime.Current != null && ReferenceEquals(FaucetRuntime.Current.Faucet, target)
            && FaucetRuntime.Current.CanPayUpgrade(source);
    }

    [HarmonyPatch(typeof(GameInventoryFunc), "set_mayInventoryAddItemFunc")]
    internal static class FaucetInventoryRulePatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();
        internal static void Prefix(GameInventoryFunc __instance, ref Func<GameItem, GameInventory, bool> __0)
        {
            try
            {
                if (__instance is GameInventory inventory)
                    __0 = SlotProtection.WrapAssignedRule(inventory, __0);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("keeping faucet inventory veto", error);
            }
        }
    }
}
