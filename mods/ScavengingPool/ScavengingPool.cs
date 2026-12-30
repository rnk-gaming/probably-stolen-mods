using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using LocalMods;
using UnityEngine;

[assembly: AssemblyVersion("2.4.9.0")]

namespace ScavengingPool
{
    // All of a night's scavenging in one trip. In the game every arrival at the dumping ground gives a fresh
    // set of attempts, so a player with several outings a night gets the most by spending every trip there.
    // This mod makes one pool for the night: the attempts of one trip times the night's trips; what is used is
    // remembered, so leaving and coming back does not give it again; and the chance of a wound is worked out
    // as if each trip's worth of attempts were a trip of its own. The other trips are then free.
    public class PoolMod : IMod
    {
        internal const string Id = "rnk.scavenging-pool";
        internal const string OldId = "local.scavenging-pool";
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<int> Rounds;
        internal static ConfigEntry<int> MostTrips;
        internal static ConfigEntry<bool> ReadTransitQuota;
        internal static ConfigEntry<bool> RiskPerRound;
        internal static ConfigEntry<bool> CountTrips;
        internal static ConfigEntry<bool> ProtectFinds;
        internal static ConfigEntry<bool> FindPockets;
        private static bool? leavingFits;
        private static readonly Action enable = EnablePool;
        private static readonly Action disable = DisablePool;

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest, records: Pool.SavedRecords);
            TextTable.Start(manifest.ID, Pool.Fault);
            // Mods it does not go together with: add one list line and two rows in en.csv.
            Incompatible.Register(manifest.ID, "[Scavenging Pool]", new IncompatibleMod[]
            {
                new IncompatibleMod("station_scavenging", "station_scavenging"),
            }, NoteFault);
            DefineSettings(ModConfig.For(manifest.ID));
            OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Pool.Fault);
        }

        private static void DefineSettings(ModConfig config)
        {
            Enabled = config.Define("enabled", true, TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionEnabled),
                TextTable.Later(TextKeys.OptionEnabledDesc));
            Rounds = config.Define("rounds", 0, TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionRounds), 0, Night.MostRounds,
                TextTable.Later(TextKeys.OptionRoundsDesc));
            MostTrips = config.Define("most_trips", 4, TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionMostTrips), 1, Night.MostRounds,
                TextTable.Later(TextKeys.OptionMostTripsDesc));
            ReadTransitQuota = config.Define("read_transit_quota", true,
                TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionReadTransitQuota),
                TextTable.Later(TextKeys.OptionReadTransitQuotaDesc));
            CountTrips = config.Define("count_trips", true, TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionCountTrips),
                TextTable.Later(TextKeys.OptionCountTripsDesc));
            RiskPerRound = config.Define("risk_per_round", true, TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionRiskPerRound),
                TextTable.Later(TextKeys.OptionRiskPerRoundDesc));
            ProtectFinds = config.Define("protect_finds", true, TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionProtectFinds), TextTable.Later(TextKeys.OptionProtectFindsDesc));
            FindPockets = config.Define("find_pockets", true, TextTable.Early(TextKeys.SectionScavengingpool),
                TextTable.Later(TextKeys.OptionFindPockets), TextTable.Later(TextKeys.OptionFindPocketsDesc));
        }

        private static void NoteFault(string id, Exception error) =>
            Debug.LogWarning("[Scavenging Pool] a fault in note " + id + "; note delivery skipped. "
                + error.GetType().Name + ": " + error.Message);

        public void OnEnable()
        {
            FindProtection.Enable();
            Incompatible.Enable();
            Pool.Guard("enabling", enable);
        }

        private static void EnablePool()
        {
            ModHook.OnGameLoadedEarly -= Pool.Forget;
            ModHook.OnGameLoadedEarly += Pool.Forget;
            if (LeavingFits())
                SubscribeLeaving();
            else
                Pool.Report("leaving shape",
                    "the leaving-store hook differs; counting outings with the fallback rule.");
            Pool.Forget();
        }

        public void OnDisable()
        {
            FindProtection.Disable();
            Incompatible.Disable();
            Pool.Guard("disabling", disable);
        }

        private static void DisablePool()
        {
            ModHook.OnGameLoadedEarly -= Pool.Forget;
            if (LeavingFits())
                UnsubscribeLeaving();
        }

        internal static bool LeavingFits()
        {
            if (leavingFits.HasValue)
                return leavingFits.Value;
            var hook = typeof(ModHook).GetEvent("OnLeavingStoreEarly", BindingFlags.Public | BindingFlags.Static);
            leavingFits = FindProtection.FitsEvent(hook, typeof(Action));
            return leavingFits.Value;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SubscribeLeaving()
        {
            ModHook.OnLeavingStoreEarly -= Pool.Leaving;
            ModHook.OnLeavingStoreEarly += Pool.Leaving;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UnsubscribeLeaving() => ModHook.OnLeavingStoreEarly -= Pool.Leaving;
    }
}
