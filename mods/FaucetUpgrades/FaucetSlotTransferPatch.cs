using System;
using HarmonyLib;

namespace FaucetUpgrades
{
    [HarmonyPatch(typeof(SlotMarker), nameof(SlotMarker.TryAcceptOnce), new[] { typeof(int) })]
    internal static class FaucetSlotTransferPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits() && FaucetShapes.SplitFits();

        internal static bool Prefix(SlotMarker __instance, ref int __result, out SlotTransfer __state)
        {
            __state = null;
            SlotSplit split = null;
            try
            {
                var session = SlotProtection.Session();
                if (session?.UpgradeIntake != null && ReferenceEquals(__instance?.inventory, session.UpgradeIntake))
                {
                    __state = new SlotTransfer { Payment = LocalMods.Material.Enter() };
                    int before = __instance.item?.unitCount ?? 0;
                    int offered = __instance.numTransfer > 0 ? __instance.numTransfer : before;
                    bool paid = session.CanUpgrade(__instance.item) && session.Upgrade(__instance.item, offered);
                    __result = paid ? Math.Max(0, before - __instance.item.unitCount) : 0;
                    if (paid)
                        LocalMods.DropEnding.UsedInventory(__instance.item, __instance.inventory);
                    return false;
                }
                if (__instance?.item == null || __instance.item.unitCount <= 1)
                    return true;
                var port = SlotSplit.Port(__instance.inventory);
                if (port == null)
                    return true;
                // TryAcceptOnce returns units placed, so a refused transfer returns zero.
                // UncheckedAccept callers may already have expelled a stack and must remain untouched.
                __result = 0;
                if (!FaucetRuntime.Running || port.Read() != null
                    || __instance.targetItem != null || port.CanAdd == null)
                    return false;
                split = SlotSplit.Begin(__instance.item, port.CanAdd);
                if (split == null)
                    return false;
                __state = new SlotTransfer
                {
                    Split = split,
                    Original = __instance.item,
                    Amount = __instance.numTransfer
                };
                __instance.item = split.Unit;
                __instance.numTransfer = 1;
                return true;
            }
            catch (Exception error)
            {
                if (__state?.Split != null)
                    __state.Restore(__instance);
                LocalMods.Material.Leave(__state?.Payment);
                split?.Rollback();
                __state = null;
                __result = 0;
                FaucetMod.Fault("preparing faucet slot transfer", error);
                return false;
            }
        }

        internal static Exception Finalizer(SlotMarker __instance, Exception __exception, SlotTransfer __state)
        {
            try
            {
                if (__state?.Split != null)
                {
                    __state.Restore(__instance);
                    if (!ReferenceEquals(__state.Split.Unit.parentInventory, __instance.inventory))
                        __state.Split.Rollback();
                }
            }
            catch (Exception error)
            {
                FaucetMod.Fault("finishing faucet slot transfer", error);
            }
            finally
            {
                LocalMods.Material.Leave(__state?.Payment);
            }
            return __exception;
        }
    }
}
