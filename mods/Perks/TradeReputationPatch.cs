using System;

namespace Perks
{
    internal sealed class ReputationState
    {
        internal StoreReputation Faction;
        internal double Before;
    }

    internal static class ReputationPatch
    {
        internal static void Prefix(string __0, StoreClient __3, out ReputationState __state)
        {
            __state = null;
            try
            {
                if (!Runtime.Active("good_name") || !Runtime.Ordinary(__3))
                    return;
                var faction = StoreReputation.GetStoreReputation(__0);
                if (faction != null)
                    __state = new ReputationState { Faction = faction, Before = faction.GetReputationExact() };
            }
            catch (Exception error) { Runtime.Fault("reading trade reputation", error); }
        }

        internal static void Postfix(ReputationState __state)
        {
            try
            {
                if (__state == null || !Runtime.Active("good_name"))
                    return;
                double extra = Rules.Reputation(__state.Faction.GetReputationExact() - __state.Before);
                if (extra > 0)
                    __state.Faction.ModReputation(extra);
            }
            catch (Exception error) { Runtime.Fault("trade reputation", error); }
        }
    }
}
