using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static class ReputationFeed
    {
        internal static Func<List<StoreReputation>> Read = () => PlayerStore.Instance.storeReputations;
        internal static Func<StoreReputation, double> Value = faction => faction.GetReputationExact();
        internal static Func<string, string> Name = id => StoreReputation.GetFactionNameByID(id);
        internal static Action<string, string> Notify = (message, colour) =>
        {
            ReputationUIManager panel = ReputationUIManager.Instance;
            if (panel != null)
                panel.Notify(message, colour);
        };
        private static readonly ReputationChanges changes = new ReputationChanges();
        private static readonly List<(List<StandingView> Factions, List<KeyValuePair<string, double>> Delta)> pending =
            new List<(List<StandingView>, List<KeyValuePair<string, double>>)>();
        internal static List<StandingView> Latest = new List<StandingView>();
        private static string changeTemplate;
        private static float nextPoll = float.NegativeInfinity;
        internal static void Reset()
        {
            changes.Reset();
            pending.Clear();
            Latest = new List<StandingView>();
            nextPoll = float.NegativeInfinity;
            changeTemplate = null;
        }

        internal static void Poll() => PollCore(false);
        internal static void ReadForWindow() => PollCore(true);
        internal static void Saving() => PollCore(true, quiet: true);

        private static void PollCore(bool immediate, bool quiet = false)
        {
            try
            {
                Ledger.CheckTallySwitch();
                if (!Settings.On("enabled") || !SuiteRuntime.HasRun())
                    return;
                if (quiet && !Settings.On("standing_tally"))
                    return;
                if (!immediate && !Settings.On("reputation_feed") && !Settings.On("tablet_feed")
                    && !Settings.On("standing_tally") && !Settings.On("window"))
                    return;
                float now = SuiteRuntime.Clock();
                if (!immediate && now < nextPoll)
                    return;
                if (!quiet)
                    nextPoll = now + 1;
                var factions = AllStanding.Read();
                // Freeze the reading: a provider may reuse its objects on subsequent polls.
                Latest = factions.Select(f => new StandingView
                {
                    Id = f.Id,
                    Faction = f.Faction,
                    Value = f.Value,
                    Status = f.Status,
                    Steps = f.Steps
                }).ToList();
                changes.Observe(factions.Select(f => new KeyValuePair<string, double>(f.Id, f.Value)));
                var delta = changes.Exact;
                Ledger.ObserveStanding(factions, delta);
                if (quiet)
                {
                    if (delta.Count > 0)
                        pending.Add((Latest, delta));
                    return;
                }
                Deliver(factions, delta);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("standing feed", error);
            }
        }

        private static void Deliver(List<StandingView> factions, List<KeyValuePair<string, double>> delta)
        {
            bool show = Settings.On("reputation_feed"), tablet = Settings.On("tablet_feed");
            if ((!show && !tablet) || pending.Count == 0 && delta.Count == 0)
            {
                pending.Clear();
                return;
            }

            var lines = new List<string>();
            var labels = StandingRules.Labels();
            try
            {
                foreach (var reading in pending)
                    CollectChanges(reading.Factions, reading.Delta, labels, lines, tablet);
            }
            finally
            {
                pending.Clear();
            }

            CollectChanges(factions, delta, labels, lines, tablet);
            if (show && lines.Count > 0)
                Notify(string.Join("\n", lines), "default");
        }

        private static void CollectChanges(List<StandingView> factions, List<KeyValuePair<string, double>> delta,
            IReadOnlyDictionary<string, string> labels, List<string> lines, bool tablet)
        {
            changeTemplate ??= TextTable.Get(TextKeys.ReputationChange, "{0}", "{1}");
            foreach (var change in delta)
            {
                StandingView faction = factions.First(f => f.Id == change.Key);
                string amount = string.Format(CultureInfo.InvariantCulture, changeTemplate,
                    StandingRules.Clean(faction.Faction), Math.Round(change.Value, 2,
                    MidpointRounding.AwayFromZero).ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture));
                var crossed = StandingRules.Changes(faction, faction.Value - change.Value, faction.Value, labels);
                if (Math.Abs(change.Value) >= .005 || crossed.Count > 0)
                {
                    string details = crossed.Count == 0 ? "" : ". " + string.Join(". ", crossed.Select(c => c.Text));
                    lines.Add(amount + details);
                    if (tablet)
                        TabletScreen.Enqueue(change.Key, faction.Faction, change.Value, crossed.Select(c => c.Text));
                }
            }
        }
    }
}
