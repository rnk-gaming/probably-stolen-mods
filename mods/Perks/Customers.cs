using System;

namespace Perks
{
    internal static partial class Customers
    {
        internal const string LuxuryId = "rnk.perks.luxury_buyer", WealthTag = "rnk.perks.wealthy",
            TightTag = "rnk.perks.tight";
        internal static Func<bool> AppraisalReady = () => PlayerStore.Instance.isAppraisalIntroduced
            && AppraisalRankHelper.GetDisplayedCertificate() != null;
        internal static Func<StoreClient> MakeAppraisal = () => StoreClientListAppraisal.CreateAppraisalRandom();
        internal static Func<StoreClient> MakeLuxury = () => StoreClientList.CreateUpperLowerVisitorLuxury();
        internal static Action<StoreClientManager, StoreClient, bool> Add = (manager, client, noDuplicate) =>
            manager.TryAddClient(client, noDuplicate);

        internal static void Generate(StoreClientManager manager)
        {
            Runtime.Guard("appraisal advert", () => Advert(manager));
            Runtime.Guard("private viewing", () => Luxury(manager));
            AugBounty.Generate(manager);
        }

        internal static void Advert(StoreClientManager manager)
        {
            if (!Runtime.Active("appraisal_advert") || manager == null)
                return;
            int day = Runtime.Today();
            if (Runtime.Stored("advert_day", day))
                return;
            Runtime.Remember("advert_day", day);
            if (!AppraisalReady() || !Runtime.Roll(Rules.AdvertChance))
                return;
            StoreClient client = MakeAppraisal();
            if (client == null)
                return;
            client.eventSourceId = "rnk.perks.appraisal_advert";
            Add(manager, client, false);
        }

        internal static void Luxury(StoreClientManager manager)
        {
            if (!Runtime.Active("private_viewing") || manager == null)
                return;
            int day = Runtime.Today();
            if (Runtime.Stored("luxury_day", day))
                return;
            if (Rules.LuxuryDay(Runtime.RunId(), Runtime.Week) != Rules.WeekDay(day, Runtime.StartingDay()))
                return;
            foreach (StoreClient queued in manager.clientStack)
                if (queued != null && queued.identifier == LuxuryId)
                    return;
            StoreClient client = MakeLuxury();
            if (client == null)
                return;
            long total = 0;
            int count = 0;
            foreach (StoreClient queued in manager.clientStack)
                if (Runtime.Ordinary(queued) && queued.GetBudget() > 0)
                {
                    total += queued.GetBudget();
                    count++;
                }
            client.identifier = client.eventSourceId = LuxuryId;
            client.CanReturn = client.CanReturnAsBuyer = false;
            client.OverrideBudget(Rules.LuxuryAverage(total, count, client.GetBudget()));
            client.AddTag(WealthTag);
            client.AddTag(TightTag);
            Add(manager, client, true);
            // A refused buyer leaves the day open; the queued-id check prevents duplicates.
            if (manager.clientStack.Contains(client))
                Runtime.Remember("luxury_day", day);
        }
    }
}
