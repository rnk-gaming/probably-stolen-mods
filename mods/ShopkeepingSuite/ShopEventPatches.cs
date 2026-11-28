using System;
using System.Reflection;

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
            try
            {
                if (!Settings.On("enabled"))
                    return;
                string name = __originalMethod.Name;
                place = "ledger event " + name;
                if (!Settings.On("event." + name))
                    return;
                int index = name == "OnItemSold" || name == "OnItemBought" || name == "OnServicePaid"
                    || name == "OnInspection" ? 1 : 0;
                int amount = (int)__args[index];
                int bought = name == "OnItemSold" ? (int)__args[2] : 0;
                string service = name == "OnServicePaid" ? (string)__args[0] : null;
                Ledger.Record(name, amount, bought, service);
                SuiteWindow.Dirty = true;
                if (name == "OnItemSold" || name == "OnItemBought")
                    Marks.RequestAll();
            }
            catch (Exception error)
            {
                SuiteMod.Fault(place, error);
            }
        }

        private static readonly Action onDragStart = Marks.BeginDrag;
        private static readonly Action onDragEnd = Marks.EndDrag;
        private static readonly Action onArrived = SuiteRuntime.Arrived;
        private static readonly Action onSale = SuiteRuntime.Sale;
    }
}
