using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using LocalMods;

[assembly: AssemblyVersion("0.4.3.0")]
[assembly: AssemblyFileVersion("0.4.3.0")]
[assembly: InternalsVisibleTo("Harness")]

namespace FaucetUpgrades
{
    public sealed class FaucetMod : IMod
    {
        internal const string Id = "rnk.faucet-upgrades";
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> MendDurability;
        internal static ConfigEntry<bool> ShowAddons, FetchSpares;
        internal static Action<string> Log = message => UnityEngine.Debug.Log(message);
        internal static Action Start = FaucetRuntime.Enable, Stop = FaucetRuntime.Disable;
        internal static Action<string, string> RegisterTakeOut = RegisterRemoval;
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly Action<string, Exception> writeFault = GameFault;
        private static readonly Action<string, Exception> writeHandoverFault =
            (where, error) => Log("[Faucet Upgrades] " + where + ": " + error.ToString());
        internal static long Faults;

        internal static void ResetFaults()
        {
            reported.Clear();
        }

        internal static void GameFault(string where, Exception error)
        {
            try
            {
                Log("[Faucet Upgrades] " + where + ": " + error.GetType().Name + ": " + error.Message);
            }
            catch (Exception) { }
        }

        internal static void Fault(string where, Exception error) => Fault(where, error, writeFault);

        internal static void WindowHandoverFault(string where, Exception error) =>
            Fault(where, error, writeHandoverFault);

        private static void Fault(string where, Exception error, Action<string, Exception> write)
        {
            unchecked
            { Faults++; }
            FaultGuard.Report(reported, where, write, error);
        }

        internal static void ReportOnce(string message)
        {
            if (reported.Add(message))
                Log("[Faucet Upgrades] " + message);
        }

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest, records: SavedRecords);
            Storage.Prefix = "[Faucet Upgrades]";
            TextTable.Start(manifest.ID, Fault);
            try
            {
                string section = TextTable.Early(TextKeys.Section);
                Enabled = ModConfig.For(manifest.ID).Define("enabled", true, section,
                    TextTable.Later(TextKeys.Enabled), TextTable.Later(TextKeys.EnabledTip));
                MendDurability = ModConfig.For(manifest.ID).Define("mend_durability", true, section,
                    TextTable.Later(TextKeys.MendDurability), TextTable.Later(TextKeys.MendDurabilityTip));
                ShowAddons = ModConfig.For(manifest.ID).Define("show_addons", true, section,
                    TextTable.Later(TextKeys.ShowAddons), TextTable.Later(TextKeys.ShowAddonsTip));
                FetchSpares = ModConfig.For(manifest.ID).Define("fetch_spares", false, section,
                    TextTable.Later(TextKeys.OptionFetchSpares), TextTable.Later(TextKeys.OptionFetchSparesDesc));
                ShowAddons.OnChanged += _ => FaucetRuntime.Guard("faucet picture setting",
                    () => FaucetRuntime.Current?.Refresh());
                FetchSpares.OnChanged += value => FaucetRuntime.Guard("faucet fetch setting",
                    () => FaucetSession.FetchOptionChanged(value));
                Enabled.OnChanged += _ => FaucetRuntime.Guard("faucet setting", () =>
                {
                    FaucetRuntime.Attach();
                    if (FaucetRuntime.Setting())
                        FaucetRuntime.Current?.RetryRead();
                    FaucetRuntime.Current?.Refresh();
                });
                OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Fault);
                RegisterTakeOut(manifest.ID, section);
                Incompatible.Log = Log;
                // Mods it does not go together with: add one list line and two rows in en.csv.
                Incompatible.Register(manifest.ID, "[Faucet Upgrades]", new IncompatibleMod[]
                {
                    new IncompatibleMod("faucet_filter", "faucet_filter"),
                }, NoteFault);
                Notes.Register(new NoteDefinition("save_fault", TextKeys.SaveFaultTitle,
                    TextKeys.SaveFaultBody, FaucetRuntime.SaveNotice));
            }
            catch (Exception error)
            {
                Fault("settings", error);
            }
        }

        private static void NoteFault(string id, Exception error) => Fault("note delivery skipped: " + id, error);

        private static void RegisterRemoval(string id, string section)
        {
            string sectionId = OptionsRules.SectionId(id, section);
            var option = GameOptionRegistry.Toggle(OptionsRules.OptionId(id, "take_everything_out"),
                TextTable.Later(TextKeys.OptionTakeEverythingOut), () => false, value =>
                {
                    if (value)
                        FaucetRuntime.TakeOut();
                }, TextTable.Later(TextKeys.OptionTakeEverythingOutDesc));
            option.source = id;
            GameOptionRegistry.GetOrAddSection(sectionId,
                () => OptionsRules.SectionLabel(TextTable.Get(TextKeys.OptionsTitle), section), id);
            GameOptionRegistry.Add(sectionId, option);
        }

        private static void SavedRecords(Action<string, int> add)
        {
            ReportNotes.Records(Id, add, "state", FaucetRuntime.SaveNoticeKey);
            var record = FaucetRuntime.Current?.Record;
            if (record?.Ready != true)
                return;
            var state = record.State;
            add("faucet materials", state.Materials.Count);
            add("faucet slots", state.Slots.Count);
            add("faucet tanks", state.Tanks.Count);
            add("unreadable fields", state.OpaqueFields.Count);
        }

        public void OnEnable()
        {
            try
            {
                Incompatible.Enable();
                Start();
                FaucetCompactedMaterial.Install();
            }
            catch (Exception error)
            {
                Fault("enable", error);
            }
        }

        public void OnDisable()
        {
            try
            {
                Stop();
                Incompatible.Disable();
            }
            catch (Exception error)
            {
                Fault("disable", error);
            }
        }
    }
}
