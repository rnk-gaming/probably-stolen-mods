using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static partial class Shapes
    {
        private const string WalletFallback =
            "Station Economy's money may appear under Other payments and Other income. ";
        private static MethodInfo[] walletPatched;
        [ThreadStatic] private static int walletDepth;
        internal static bool StationWalletPaying => walletDepth > 0;

        // The loader can enable the Suite first. Bind during load, before the morning wallet calls.
        internal static void StationWalletPayments()
        {
            try
            {
                Assembly station = StationReserve.DetectedAssembly;
                if (station == null)
                    RemoveCashPatches(ref walletPatched);
                else if (walletPatched == null)
                    InstallStationWallet(station);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("Station Economy wallet", error);
            }
        }

        private static void InstallStationWallet(Assembly station)
        {
            MethodInfo[] methods;
            try
            {
                methods = StationWalletMethods(station);
            }
            catch (Exception error)
            {
                SuiteMod.WarnOnce("cash wallet shape", new InvalidOperationException(
                    "The ledger could not recognise Station Economy's wallet. " + WalletFallback + error.Message));
                return;
            }
            try
            {
                var harmony = new Harmony(Owner);
                var prefix = new HarmonyMethod(typeof(Shapes), nameof(WalletStart));
                var finalizer = new HarmonyMethod(typeof(Shapes), nameof(WalletEnd));
                walletPatched = methods;
                foreach (var method in methods)
                    harmony.Patch(method, prefix: prefix, finalizer: finalizer);
            }
            catch (Exception error)
            {
                RemoveCashPatches(ref walletPatched);
                SuiteMod.WarnOnce("cash wallet patch", new InvalidOperationException(
                    "The ledger could not patch Station Economy's wallet. " + WalletFallback + error.Message));
                return;
            }
            SuiteMod.LogOnce("cash wallet bound",
                "Station Economy's payments and income are shown on their own lines in the ledger.");
        }

        private static MethodInfo[] StationWalletMethods(Assembly station)
        {
            var wallet = station.GetType("StationEconomy.Wallet", false);
            if (wallet == null || !wallet.IsPublic || !wallet.IsClass || !wallet.IsAbstract || !wallet.IsSealed
                || wallet.ContainsGenericParameters)
                throw new InvalidOperationException("The Wallet class has changed.");
            const BindingFlags flags = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.Static;
            var modArgs = new[] { typeof(int), typeof(bool), typeof(string) };
            var modDArgs = new[] { typeof(double), typeof(bool), typeof(string) };
            var mod = wallet.GetMethod("Mod", flags, null, modArgs, null);
            var modD = wallet.GetMethod("ModD", flags, null, modDArgs, null);
            if (!MemberShape.DeclaredMethod(mod, wallet, "Mod", true, typeof(void), modArgs)
                || !MemberShape.DeclaredMethod(modD, wallet, "ModD", true, typeof(void), modDArgs))
                throw new InvalidOperationException("Wallet.Mod or Wallet.ModD has changed.");
            return new[] { mod, modD };
        }

        [HarmonyPriority(Priority.First)]
        private static void WalletStart(out int? __state)
        {
            __state = walletDepth;
            walletDepth++;
        }

        // Restore the enclosing wallet even after a nested call or an exception from the original.
        [HarmonyPriority(Priority.Last)]
        private static void WalletEnd(int? __state)
        {
            if (__state.HasValue)
                walletDepth = __state.Value;
        }
    }
}
