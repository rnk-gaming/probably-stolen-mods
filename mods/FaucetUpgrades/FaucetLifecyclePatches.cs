using System;
using HarmonyLib;

namespace FaucetUpgrades
{
    [HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.ApplyFaucetState), new[] { typeof(bool) })]
    internal static class FaucetAttachPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();
        internal static void Postfix() => FaucetRuntime.Guard("attaching faucet", FaucetRuntime.Attach);
    }

    [HarmonyPatch(typeof(PlayerStore), nameof(PlayerStore.SaveGame), new Type[0])]
    internal static class FaucetSavePatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits();
        internal static void Prefix() => FaucetRuntime.BeforeSave();
    }
}
