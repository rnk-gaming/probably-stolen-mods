using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    // Refresh detection on each load. A broken reserve stays off for the session, even across saves.
    internal sealed class StationReserve
    {
        private static bool? running;
        private static Assembly station;
        private static StationReserve reserve;
        private static bool unavailable;
        internal static Func<Assembly> ReserveAssembly = () => station;

        internal static void ClearCache()
        {
            running = null;
            station = null;
            unavailable = false;
        }

        internal static bool Running => running ??= Detect();
        internal static Assembly DetectedAssembly => Running ? station : null;
        internal static bool From(Assembly assembly) => Running && assembly == station;
        internal static long? Reserve => Running ? (reserve ??= new StationReserve()).Read()
            : unavailable ? null : 0;

        private const string Warning = "The ledger counts only the payments it is told about this session, "
            + "so Net can differ from your cash. ";

        private static bool Detect()
        {
            try
            {
                if (!PriceMarket.Running())
                    return false;
                station = SuiteMod.LoadedAssembly("StationEconomy");
                if (station != null)
                    return true;
                SuiteMod.WarnOnce("cash ledger assembly", new InvalidOperationException(Warning
                    + "Station Economy is running, but the ledger could not find StationEconomy.dll."));
            }
            catch (Exception error)
            {
                SuiteMod.Fault("cash ledger detection", error);
            }
            unavailable = true;
            return false;
        }

        private Func<double> balance;
        private readonly AccessTools.FieldRef<object> economy;
        private const BindingFlags PublicStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly;

        private StationReserve()
        {
            try
            {
                Assembly assembly = ReserveAssembly();
                var cash = assembly.GetType("StationEconomy.BigCash", false);
                var mod = assembly.GetType("StationEconomy.StationEconomyMod", false);
                if (cash == null || !cash.IsClass || !cash.IsAbstract || !cash.IsSealed
                    || cash.ContainsGenericParameters || !(cash.IsPublic || cash.IsNestedPublic)
                    || mod == null || !mod.IsClass || mod.ContainsGenericParameters)
                    throw new InvalidOperationException("BigCash.Res or StationEconomyMod differs.");
                var property = cash.GetProperty("Res", PublicStatic);
                if (!MemberShape.Property(property, typeof(double), true, true, true))
                    throw new InvalidOperationException("BigCash.Res differs.");
                var field = mod.GetField("Eco", PublicStatic);
                if (field == null || field.FieldType.IsValueType)
                    throw new InvalidOperationException("StationEconomyMod.Eco differs.");
                economy = CachedFieldReader.Static<object>(field);
                balance = (Func<double>)property.GetMethod.CreateDelegate(typeof(Func<double>));
            }
            catch (Exception error)
            {
                Disable(error);
            }
        }

        private void Disable(Exception error)
        {
            balance = null;
            SuiteMod.WarnOnce("cash reserve", new InvalidOperationException(Warning
                + "The ledger could not read Station Economy's reserve (" + error.Message.TrimEnd('.') + ")."));
        }

        private long? Read()
        {
            try
            {
                // Rounding halves to even would turn some whole-credit transfers into income.
                return balance == null || economy() == null ? null : checked((long)Math.Floor(balance()));
            }
            catch (Exception error)
            {
                Disable(error);
                return null;
            }
        }
    }
}
