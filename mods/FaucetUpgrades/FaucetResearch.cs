using System;
using LocalMods;

namespace FaucetUpgrades
{
    internal static class FaucetResearch
    {
        internal const string Icon = FaucetMod.Id + ":rnk_faucet_research";
        internal static Func<bool> GameReady = () => PlayerStore.HasInstance && FaucetRuntime.LoadComplete;
        internal static Func<bool> Verify = FaucetShapes.ResearchFits;
        internal static Func<string, bool> Unlocked = id => ModHelper.IsNetworkUpgradeUnlocked(id);
        internal static Action Remove = () => ModHelper.RemoveNetworkUpgrades(FaucetMod.Id);
        internal static Action<Level, string> Register = (row, tab) => Definition(row, tab).Register();
        internal static bool Registered, Failed;

        internal static FaucetResearchDefinition Definition(Level row, string tab) => new FaucetResearchDefinition
        {
            Id = row.ResearchId,
            Price = row.ResearchPrice,
            Tab = tab,
            Prerequisites = Prerequisites(row.Number),
            Title = TextTable.Later(row.ResearchNameKey),
            Description = TextTable.Later(row.AddsKey)
        };

        internal static void Disable()
        {
            try
            {
                if (GameReady())
                    FaucetRuntime.Guard("removing stopped faucet research definitions", Remove);
            }
            finally
            {
                Registered = Failed = false;
            }
        }

        internal static string[] Prerequisites(int level) => level == 2 ? new[] { "RUSTWATER_TAP" }
            : new[] { "RUSTWATER_TAP", Levels.At(level - 1).ResearchId };

        internal static void Ensure()
        {
            if (Registered || Failed)
                return;
            bool attempted = false;
            try
            {
                if (!GameReady())
                    return;
                if (!Verify())
                    throw new InvalidOperationException("Research API shape differs.");
                string tab = ResearchTab.Register(FaucetMod.Fault);
                attempted = true;
                for (int level = 2; level <= Levels.HighestBuilt; level++)
                    Register(Levels.At(level), tab);
                Registered = true;
            }
            catch (Exception error)
            {
                Fallback(error, attempted);
            }
        }

        private static void Fallback(Exception error, bool attempted = false)
        {
            // A partially registered card must not offer paid research once materials alone open its levels.
            if (attempted || Registered)
                FaucetRuntime.Guard("removing unavailable faucet research definitions", Remove);
            Registered = false;
            Failed = true;
            FaucetMod.Fault("faucet research unavailable; upgrades use materials alone", error);
        }

        internal static bool MayBuild(int next)
        {
            if (next < 2 || next > Levels.HighestBuilt)
                return false;
            if (!Registered && !Failed)
                return false;
            try
            {
                return Levels.MayBuild(next, !Failed, Unlocked);
            }
            catch (Exception error)
            {
                FaucetMod.Fault("reading faucet research; this level remains unbuilt", error);
                return false;
            }
        }
    }
}
