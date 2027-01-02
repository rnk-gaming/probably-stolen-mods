using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    [HarmonyPatch(typeof(StartingPerkContent), nameof(StartingPerkContent.ConsumeUpgradeMaterial),
        new[] { typeof(GameItem) })]
    internal static class BottlePrinterPaymentPatch
    {
        private static bool Prepare() => NativeUpgradePayment.Ready;

        internal static bool CanPay(GameItem source, GameItem printer) =>
            printer.identifier == Upgrades.BottlePrinter && source.identifier == "common_electronic"
            && NativeUpgradePayment.Ready && Upgrades.IsUpgradeable(printer)
            && BottlePrinterCreatedPatch.GameCanUpgrade?.Invoke(printer) == true;

        private static bool Prefix(GameItem __0) => NativeUpgradePayment.Consume(__0);
    }
}
