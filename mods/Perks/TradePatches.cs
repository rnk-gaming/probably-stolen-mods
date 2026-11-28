using System;

namespace Perks
{
    // Keep ref results inside their catch boundary without allocating a capturing delegate.
    internal static class PricePatch
    {
        internal static void Postfix(GameItem __instance, ref long __result)
        {
            try
            {
                long result = Trade.Price(__instance, __result);
                __result = result;
            }
            catch (Exception error) { Runtime.Fault("prices", error); }
        }
    }

    internal static class SalePatch
    {
        internal static void Prefix(GameItem __0, out SaleFrame __state) =>
            Trade.Start("starting a sale", true, out __state);
        internal static Exception Finalizer(SaleFrame __state, Exception __exception) =>
            Trade.Finish("settling a sale", __state, __exception);
    }

    internal static class BulkSalePatch
    {
        internal static void Prefix(out SaleFrame __state) =>
            Trade.Start("starting a bulk sale", false, out __state);
        internal static Exception Finalizer(SaleFrame __state, Exception __exception) =>
            Trade.Finish("settling a bulk sale", __state, __exception);
    }

    internal static class BuyPatch
    {
        internal static void Prefix(out bool __state)
        {
            __state = false;
            try
            {
                Trade.PurchaseDepth++;
                __state = true;
            }
            catch (Exception error) { Runtime.Fault("starting a purchase", error); }
        }

        internal static Exception Finalizer(bool __state, Exception __exception)
        {
            try
            {
                if (__state)
                    Trade.PurchaseDepth = Math.Max(0, Trade.PurchaseDepth - 1);
            }
            catch (Exception error) { Runtime.Fault("ending a purchase", error); }
            return __exception;
        }
    }
}
