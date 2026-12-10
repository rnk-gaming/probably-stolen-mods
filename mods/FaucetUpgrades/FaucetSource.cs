using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace FaucetUpgrades
{
    // Optional water selection API: older games retain the network-upgrade rule.
    internal static class FaucetSource
    {
        private sealed class SourceShape
        {
            internal Func<bool> Gutterflow;
            internal MethodInfo Toggle;
        }

        private static readonly SourceShape shape = FindShape();
        internal static MethodInfo Toggle => shape.Toggle;
        internal static Func<bool> RustUpgrade = () => NetworkUpgrade.IsUnlocked("RUSTWATER_TAP");
        internal static Func<int> RustPurity = () => StoreStation.Instance.todayRustwaterPurity;
        internal static Func<int> GutterPurity = () => StoreStation.Instance.todayGutterflowPurity;

        internal static Func<bool> Bind(MethodInfo method) =>
            MemberShape.Method(method, typeof(bool), true, true, Type.EmptyTypes)
                ? (Func<bool>)method.CreateDelegate(typeof(Func<bool>)) : null;

        internal static MethodInfo ToggleMethod(MethodInfo method) =>
            MemberShape.Method(method, typeof(void), true, true, Type.EmptyTypes) ? method : null;

        private static SourceShape FindShape()
        {
            try
            {
                return new SourceShape
                {
                    Gutterflow = Bind(typeof(WaterHelper).GetMethod("IsFaucetOnGutterflow", Type.EmptyTypes)),
                    Toggle = ToggleMethod(typeof(WaterHelper).GetMethod("ToggleFaucetWater", Type.EmptyTypes))
                };
            }
            catch (Exception error)
            {
                FaucetMod.Fault("checking faucet water choice", error);
                return new SourceShape();
            }
        }

        internal static bool IsRust(Func<bool> query, Func<bool> upgrade) =>
            (query == null || !query()) && upgrade();
        internal static bool Rust => IsRust(shape.Gutterflow, RustUpgrade);
        internal static int Today() => Rust ? RustPurity() : GutterPurity();
        internal static bool CanToggle => shape.Gutterflow != null && Toggle != null;
    }

    [HarmonyPatch]
    internal static class FaucetWaterSwitchPatch
    {
        [HarmonyPrepare] private static bool Prepare() => FaucetSource.CanToggle;
        [HarmonyTargetMethod] private static MethodBase TargetMethod() => FaucetSource.Toggle;
        internal static void Postfix() => FaucetRuntime.WaterChanged();
    }
}
