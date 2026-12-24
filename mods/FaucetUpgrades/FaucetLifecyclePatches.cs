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

    [HarmonyPatch(typeof(AutosaveHelper), nameof(AutosaveHelper.Tick), new Type[0])]
    internal static class FaucetSaveRetryPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetShapes.Fits() && FaucetShapes.SaveRetryFits();
        internal static void Prefix() => FaucetRuntime.TickSave();
    }
}
