using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal sealed class CustomerView
    {
        internal bool Present, HasBudget;
        internal string Name, Faction, Intent;
        internal int Budget, Wanted, Affordable;
    }

    internal sealed class StandingView
    {
        internal string Id, Faction, Status = "";
        internal double Value;
        internal List<StandingStep> Steps = new List<StandingStep>();
    }
}
