using System;
using HarmonyLib;

namespace FaucetUpgrades
{
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayHaveValidInventorySlot), new[] { typeof(GameItem) })]
    internal static class FaucetFillDropPatch
    {
        internal static Func<bool> Verify = FaucetShapes.FillDropFits;

        [HarmonyPrepare]
        internal static bool Prepare()
        {
            try
            {
                if (Verify())
                    return true;
                throw LocalMods.ReportNotes.Mismatch("Tap fill admission shape differs; the patch is disabled.");
            }
            catch (Exception error)
            {
                FaucetMod.Fault("checking faucet fill drop shape", error);
                return false;
            }
        }

        internal static void Postfix(GameItem __instance, GameItem __0, ref bool __result)
        {
            try
            {
                // A tap drop must reach the game's use rule even when an equipment slot could hold the tank.
                if (__result && FaucetRuntime.Running && FaucetRuntime.Current != null
                    && ReferenceEquals(__instance, FaucetRuntime.Current.Faucet)
                    && __0 != null && GameAccess.IsLiquid(__0)
                    && !FaucetRuntime.Current.AcceptsEquipment(__0))
                    __result = false;
            }
            catch (Exception error)
            {
                FaucetMod.Fault("faucet fill drop", error);
            }
        }
    }

    internal static partial class FaucetShapes
    {
        private static readonly Lazy<bool> fillDrop = new Lazy<bool>(() =>
            Method(typeof(GameItem).GetMethod("MayHaveValidInventorySlot", new[] { typeof(GameItem) }),
                typeof(GameItem), "MayHaveValidInventorySlot", false, typeof(bool), typeof(GameItem)));

        internal static bool FillDropFits() => fillDrop.Value;
    }
}
