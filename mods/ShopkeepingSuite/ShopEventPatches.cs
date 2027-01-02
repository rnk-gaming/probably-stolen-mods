using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace ShopkeepingSuite
{
    internal static class ShopEventPatches
    {
        internal static void DragStart() => SuiteMod.Guard("drag start patch", onDragStart);
        internal static void DragEnd() => SuiteMod.Guard("drag end patch", onDragEnd);
        internal static void Arrived() => SuiteMod.Guard("arrival patch", onArrived);
        internal static void Sale() => SuiteMod.Guard("sale patch", onSale);
        internal static void Money(MethodBase __originalMethod, object[] __args)
        {
            string place = "ledger event";
            CashBalance.Depth++;
            try
            {
                if (CashBalance.Suspended || !Settings.On("enabled"))
                    return;
                string name = __originalMethod.Name;
                place = "ledger event " + name;
                if (!Settings.On("event." + name))
                    return;
                if (name == "OnItemSold" || name == "OnItemBought")
                    Marks.RequestAll();
                // The official reports the goods' value separately. The goods still left the shop.
                if (name == "OnItemSold" && PermitGoods(__args[3] as StoreClient))
                    return;
                int index = name == "OnItemSold" || name == "OnItemBought" || name == "OnServicePaid"
                    || name == "OnInspection" ? 1 : 0;
                int amount = (int)__args[index];
                int bought = name == "OnItemSold" ? (int)__args[2] : 0;
                string service = name == "OnServicePaid" ? (string)__args[0] : null;
                if (name != "OnItemBought" || !DirectPayments.Wholesale(amount))
                {
                    Ledger.Record(name, amount, bought, service);
                    DirectPayments.Recorded(name, amount);
                }
                SuiteWindow.Dirty = true;
            }
            catch (Exception error)
            {
                SuiteMod.Fault(place, error);
            }
            finally
            {
                CashBalance.Depth--;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PermitGoods(StoreClient client) => client?.identifier == "businessPermitOfficial";

        private static readonly Action onDragStart = Marks.BeginDrag;
        private static readonly Action onDragEnd = Marks.EndDrag;
        private static readonly Action onArrived = SuiteRuntime.Arrived;
        private static readonly Action onSale = SuiteRuntime.Sale;
    }
}
