using System;

namespace Perks
{
    internal static partial class Customers
    {
        private static WeakReference<StoreClient> supplier = new WeakReference<StoreClient>(null);
        private static int offered, offeredDay = int.MinValue;

        internal static void Reset()
        {
            supplier = new WeakReference<StoreClient>(null);
            offered = 0;
            offeredDay = int.MinValue;
        }

        internal static bool Withhold(StoreClient client)
        {
            // The game may reuse a customer object on a later day's visit.
            int day = Runtime.Today();
            if (!supplier.TryGetTarget(out StoreClient current)
                || !ReferenceEquals(client, current) || day != offeredDay)
            {
                supplier.SetTarget(client);
                offered = 0;
                offeredDay = day;
            }
            offered = offered == int.MaxValue ? 1 : offered + 1;
            return Rules.Withhold(offered);
        }
    }

    internal static class LeanPatch
    {
        // The game answers true when the item lies in an inventory and was left alone.
        internal static Func<GameItem, string, bool> Destroy = (item, reason) =>
            GraphUtils.DestroyIfUnplaced(item, reason);
        internal static bool Prefix(GameItem __0, bool __1, ref bool __result)
        {
            try
            {
                if (!Runtime.Active("lean_suppliers") || __0 == null || __1)
                    return true;
                StoreClient client = Runtime.Counter();
                if (!Runtime.Supplier(client) || !Customers.Withhold(client))
                    return true;
            }
            catch (Exception error)
            {
                Runtime.Fault("lean suppliers", error);
                return true;
            }
            // Removal may fail after destroying the item; never hand it to the game then.
            try
            {
                if (Destroy(__0, "Lean Suppliers"))
                    return true;
            }
            catch (Exception error) { Runtime.Fault("withholding a supplier's item", error); }
            __result = false;
            return false;
        }
    }
}
