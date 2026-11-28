using System;

namespace Perks
{
    internal sealed class SaleFrame { internal bool Price, Counted, Outer; }

    // A bulk sale owns the settlement; nested single sales only set the pricing scope.
    internal static class Trade
    {
        internal static int SaleDepth, PurchaseDepth;
        private static int batchDepth;
        private static int before;
        private static StoreClient buyer;
        private static bool failed;
        internal static Func<bool> Preview = () => NegociationUIManager.Instance != null
            && NegociationUIManager.Instance.uiObject != null
            && NegociationUIManager.Instance.uiObject.activeInHierarchy;
        internal static Func<GameItem, bool> Owned = item => GeneralHelper.IsItemOwned(item);
        internal static Func<bool> Blackout = () => StoreStation.Instance.storeEventManager.IsBlackoutEventActive();
        internal static Func<GameItem, bool> Contents = item => HasContents(item);

        internal static void Reset()
        {
            SaleDepth = PurchaseDepth = batchDepth = 0;
            buyer = null;
            failed = false;
        }

        internal static bool HasContents(GameItem item) => ContentWalk.ContainsItem(item);
        internal static long Price(GameItem item, long original)
        {
            if (!Runtime.Master() || item == null || !Runtime.InShop())
                return original;
            StoreClient client = Runtime.Counter();
            if (client == null)
                return original;
            bool sale = SaleDepth > 0, purchase = PurchaseDepth > 0;
            if (!sale && !purchase && Preview())
            {
                sale = client.clientIntent == StoreClient.ClientIntent.BUY && Owned(item);
                purchase = client.clientIntent == StoreClient.ClientIntent.SELL && !Owned(item);
            }
            if (sale)
                return SalePrice(item, original, client);
            return purchase ? Rules.Purchase(original, Runtime.Supplier(client), Runtime.Active("trusted_wholesaler"),
                Runtime.Active("greedy_wholesaler"), Runtime.Active("premium_retailer")) : original;
        }

        private static long SalePrice(GameItem item, long original, StoreClient client)
        {
            bool ordinary = Runtime.Buyer(client);
            bool luxury = client.identifier == Customers.LuxuryId
                && !Runtime.Unavailable.ContainsKey("private_viewing");
            if (!ordinary && !luxury)
                return original;
            bool tech = Runtime.Active("tech_dealer");
            bool bargain = Runtime.Active("bargain_bin");
            bool bulky = Runtime.Active("bulky_goods");
            int spec = tech ? 1 : bargain ? 2 : bulky ? 3 : 0;
            bool contents = spec != 0 && Contents(item);
            bool technology = tech && !contents && (item.IsGameItemType("MACHINE")
                || item.IsGameItemType("MODULE") || item.IsGameItemType("NODE"));
            long area = bulky && !contents ? (long)item.shape.width * item.shape.height : 0;
            return Rules.Sale(original, ordinary, luxury, Runtime.Active("premium_retailer"),
                spec, technology, item.unitValue, area, contents,
                ordinary && Runtime.Active("lights_out_premium") && Blackout());
        }

        internal static void Start(string where, bool single, out SaleFrame frame)
        {
            frame = null;
            try
            {
                // Assign before Begin: the finalizer must unwind even a partially opened scope.
                frame = new SaleFrame();
                Begin(frame, single);
            }
            catch (Exception error) { Runtime.Fault(where, error); }
        }

        internal static Exception Finish(string where, SaleFrame frame, Exception exception)
        {
            try
            { End(frame, exception); }
            catch (Exception error) { Runtime.Fault(where, error); }
            return exception;
        }

        internal static void Begin(SaleFrame frame, bool single)
        {
            if (single)
            {
                SaleDepth++;
                frame.Price = true;
            }
            if (!Runtime.Active("brisk_trade") && !Runtime.Active("skimmed_till"))
                return;
            if (batchDepth == 0)
            {
                // Read before opening the aggregation scope so a failed read spends no count.
                int cash = Runtime.Cash();
                StoreClient client = Runtime.Counter();
                before = cash;
                buyer = client;
                failed = false;
                frame.Outer = true;
            }
            batchDepth++;
            frame.Counted = true;
        }

        internal static void End(SaleFrame frame, Exception exception)
        {
            if (frame == null)
                return;
            if (frame.Price)
                SaleDepth = Math.Max(0, SaleDepth - 1);
            if (!frame.Counted)
                return;
            failed |= exception != null;
            batchDepth = Math.Max(0, batchDepth - 1);
            if (!frame.Outer || batchDepth != 0)
                return;
            try
            {
                if (failed || !Runtime.Buyer(buyer) || !Runtime.InShop())
                    return;
                bool brisk = Runtime.Active("brisk_trade"), skim = Runtime.Active("skimmed_till");
                if (!brisk && !skim)
                    return;
                int cash = Runtime.Cash();
                long paid = (long)cash - before;
                if (paid <= 0)
                    return;
                int day = Runtime.Today();
                var result = Rules.Settle(DailyState.Parse(Runtime.Read("trade"), day), paid, brisk, skim);
                int nextCash = checked(cash + result.Delta);
                // The cash first: if it cannot be set, the day's count is not spent.
                Runtime.SetCash(nextCash);
                Runtime.Write("trade", result.State.Text());
                Runtime.Say("sale: opening +" + result.Opening + ", fee -" + result.Fee + ".");
            }
            finally { buyer = null; }
        }
    }
}
