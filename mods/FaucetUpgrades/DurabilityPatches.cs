using HarmonyLib;

namespace FaucetUpgrades
{
    [HarmonyPatch(typeof(DurabilityHelper), nameof(DurabilityHelper.SetDurability), new[]
    {
        typeof(GameItem), typeof(int), typeof(int), typeof(int)
    })]
    internal static class MendDurabilityPatch
    {
        [HarmonyPrepare] private static bool Prepare() => DurabilityMending.Fits();
        internal static void Prefix(GameItem __0) => DurabilityMending.BeforeUse(__0, "mending durability setter");
    }

    [HarmonyPatch(typeof(DurabilityHelper), nameof(DurabilityHelper.SetDurability), new[]
    {
        typeof(GameItem), typeof(int), typeof(int), typeof(int), typeof(int)
    })]
    internal static class MendStatedDurabilityPatch
    {
        [HarmonyPrepare] private static bool Prepare() => DurabilityMending.Fits();
        internal static void Prefix(GameItem __0) =>
            DurabilityMending.BeforeUse(__0, "mending stated durability setter");
    }

    [HarmonyPatch(typeof(DurabilityHelper), nameof(DurabilityHelper.CreateIngotTooltip), new[]
    {
        typeof(RichTextBuilder), typeof(GameItem)
    })]
    internal static class MendDurabilityTooltipPatch
    {
        [HarmonyPrepare] private static bool Prepare() => DurabilityMending.Fits();
        internal static void Prefix(GameItem __1) => DurabilityMending.BeforeUse(__1, "mending durability tooltip");
    }
}
