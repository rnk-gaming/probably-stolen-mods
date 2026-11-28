using System;

namespace Perks
{
    internal static class BudgetPatch
    {
        internal static void Prefix(StoreClient __0)
        {
            try
            {
                if (__0 == null)
                    return;
                bool wealthy = Runtime.Active("wealthy_visitors") && !__0.IsTag(Customers.WealthTag);
                bool tight = Runtime.Active("tight_regulars") && Runtime.Ordinary(__0)
                    && !__0.IsTag(Customers.TightTag) && Runtime.VisitCount(__0.identifier) > 0;
                if (!wealthy && !tight)
                    return;
                int budget = __0.GetBudget();
                if (budget <= 0)
                    return;
                if (wealthy)
                    budget = Rules.Wealth(budget);
                if (tight)
                    budget = Rules.Tight(budget);
                // TrackClient may see a client more than once; tags prevent compounding.
                if (wealthy)
                    __0.AddTag(Customers.WealthTag);
                if (tight)
                    __0.AddTag(Customers.TightTag);
                __0.OverrideBudget(budget);
            }
            catch (Exception error) { Runtime.Fault("visitor budgets", error); }
        }
    }
}
