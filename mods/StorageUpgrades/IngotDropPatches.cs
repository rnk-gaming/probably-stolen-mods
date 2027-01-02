using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    [HarmonyPatch(typeof(StartingPerkContent), nameof(StartingPerkContent.ConsumeUpgradeMaterial),
        new[] { typeof(GameItem) })]
    internal static class IngotPaymentPatch
    {
        private static bool Prepare() => IngotDrop.Ready;

        private static bool Prefix(GameItem __0) => NativeUpgradePayment.Consume(__0);
    }
}
