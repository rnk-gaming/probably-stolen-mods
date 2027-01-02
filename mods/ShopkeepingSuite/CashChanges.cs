using System;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ShopkeepingSuite
{
    // Measure only the part that a nested money event has not already explained.
    internal readonly struct CashChange
    {
        private readonly PlayerStore store;
        private readonly CashBalance.Reading before;
        private readonly int expected;

        internal const string Dealer = "ui_nego_title_info_dealer";
        private CashChange(PlayerStore store, int expected)
        {
            this.store = store;
            this.expected = expected;
            before = new CashBalance.Reading(store, adjusted: true);
            CashBalance.Depth++;
        }

        [HarmonyPriority(Priority.First)]
        internal static void Before(out CashChange __state) => Begin(false, out __state);

        [HarmonyPriority(Priority.First)]
        internal static void Offer(out CashChange __state) => Begin(true, out __state);

        private static void Begin(bool offer, out CashChange state)
        {
            state = default;
            try
            {
                if (!DirectPayments.Enabled || !(DirectPayments.Player() is PlayerStore player))
                    return;
                int price = 0;
                if (offer)
                {
                    if (!Settings.On("customer_data") || !Settings.On("cash.Information"))
                        return;
                    price = DealerPrice(Marks.Current());
                    if (price <= 0)
                        return;
                }
                state = new CashChange(player, price);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("cash measurement start", error);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int DealerPrice(StoreClient client) =>
            client?.clientIntent == StoreClient.ClientIntent.INFORMATION_DEALER ? client.serviceCost : 0;

        internal static void WaterSale(CashChange __state) => __state.Finish("OtherIncome", true);
        internal static void PowerBill(CashChange __state) => __state.Finish("PayMoney");
        internal static void Appraisal(CashChange __state) => __state.Finish(LedgerRules.AppraisalFees, true);
        internal static void Purchase(CashChange __state) => __state.Finish(LedgerRules.StorePurchase);
        internal static void Mortgage(CashChange __state) => __state.Finish("OnMortgagePayment");
        internal static void Join(CashChange __state) => __state.Finish("fees");
        internal static void Fine(CashChange __state) => __state.Finish("fees", exact: 50);
        internal static void Information(CashChange __state) =>
            __state.Finish("OnServicePaid", exact: __state.expected, service: Dealer);
        internal static void Converter(CashChange __state) => __state.Finish(null);

        // Void finalizers preserve exceptions from the original, including faults after the cash write.
        private void Finish(string kind, bool income = false, int exact = 0, string service = null)
        {
            if (store == null)
                return;
            try
            {
                if (!DirectPayments.IsPlayer(store))
                    return;
                long change = new CashBalance.Reading(store, adjusted: true).ChangeSince(before);
                long amount = income ? change : -change;
                if (amount <= 0 || exact != 0 && amount != exact)
                    return;
                if (kind == null)
                    Ledger.ConverterDue += amount;
                else
                    Ledger.Record(kind, amount, service: service);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("cash measurement end", error);
            }
            finally
            {
                CashBalance.Depth--;
            }
        }
    }
}
