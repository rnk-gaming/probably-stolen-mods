using System;
using System.Collections.Generic;
using System.Linq;

namespace ShopkeepingSuite
{
    // Both the notice and the window read this list. The optional adapters are independent.
    internal static class AllStanding
    {
        internal static Func<List<StandingView>> Game = ReadGame;
        internal static Func<StandingView> Scavengers = () => WithSteps(OptionalStanding.Scavengers.Read(),
            StandingBonuses.ScavengerSteps);
        internal static Func<StandingView> Dsi = () => WithSteps(OptionalStanding.Dsi.Read(), StandingBonuses.DsiSteps);
        private static readonly Dictionary<string, List<StandingStep>> steps = new Dictionary<string,
            List<StandingStep>>(StringComparer.Ordinal);
        private static List<StandingStep> Steps(string id, Func<List<StandingStep>> read)
        {
            if (!steps.TryGetValue(id, out var value))
                steps[id] = value = read();
            return value;
        }

        private static StandingView WithSteps(StandingView faction, Func<List<StandingStep>> read)
        {
            if (faction != null)
                faction.Steps = Steps(faction.Id, read);
            return faction;
        }

        private static readonly HashSet<string> failed = new HashSet<string>();
        internal static List<StandingView> Read()
        {
            var result = new List<StandingView>();
            if (!SuiteRuntime.HasRun())
                return result;
            if (Settings.On("standing_data") && !failed.Contains("game standing"))
            {
                try
                {
                    result.AddRange(Game());
                }
                catch (Exception error)
                {
                    failed.Add("game standing");
                    SuiteMod.Fault("game standing", error);
                }
            }

            Add(result, "Scavengers", Scavengers);
            Add(result, "DSI", Dsi);
            return result.Where(f => f != null && !string.IsNullOrEmpty(f.Id)
                && LedgerRules.Finite(f.Value)).GroupBy(f => f.Id, StringComparer.Ordinal).Select(g
                => g.First()).ToList();
        }

        private static void Add(List<StandingView> result, string name, Func<StandingView> read)
        {
            if (failed.Contains(name))
                return;
            try
            {
                StandingView value = read();
                if (value != null)
                    result.Add(value);
            }
            catch (Exception error)
            {
                failed.Add(name);
                SuiteMod.Fault(name + " standing", error);
            }
        }

        private static List<StandingView> ReadGame()
        {
            var result = new List<StandingView>();
            var factions = ReputationFeed.Read();
            if (factions == null)
                return result;
            foreach (StoreReputation faction in factions)
            {
                if (faction == null)
                    continue;
                result.Add(new StandingView
                {
                    Id = faction.factionId,
                    Faction = string.IsNullOrWhiteSpace(faction.factionDisplay) ? Rules.Readable(faction.factionId,
                    "FACTION_") : faction.factionDisplay,
                    Value = ReputationFeed.Value(faction),
                    Steps = Steps(faction.factionId, () => StandingBonuses.GameSteps(faction))
                });
            }

            return result;
        }

        // Language changes have no established cheap signal: refresh text once per loaded run.
        internal static void Loaded()
        {
            steps.Clear();
            OptionalStanding.Scavengers.ClearCache();
            OptionalStanding.Dsi.ClearCache();
            Ledger.Loaded();
            WindowRules.ClearLabels();
            StandingRules.ClearLabels();
        }
    }
}
