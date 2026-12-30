using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LocalMods;

[assembly: AssemblyVersion("0.4.8.0")]
[assembly: AssemblyFileVersion("0.4.8.0")]

namespace Perks
{
    public sealed class PerkMod : IMod
    {
        internal const string Id = "rnk.perks", HarmonyId = "mod.rnk.perks";
        internal static ConfigEntry<bool> Enabled;
        internal static readonly Dictionary<string, ConfigEntry<bool>> Offers =
            new Dictionary<string, ConfigEntry<bool>>();

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest, () => Runtime.Unavailable.Select(p => p.Key + ": " + p.Value),
                add => ReportNotes.Records(Id, add, "advert_day", "luxury_day", "trade", "aug"));
            TextTable.Start(manifest.ID, Runtime.Fault);
            // Mods it does not go together with: add one list line and two rows in en.csv.
            Incompatible.Register(manifest.ID, "[Perks]", new IncompatibleMod[]
            {
                new IncompatibleMod("xiaowo_trade_perks", "trade_perks"),
            }, NoteFault);
            Runtime.Guard("settings", () =>
            {
                var config = ModConfig.For(manifest.ID);
                string section = TextTable.Early(TextKeys.Section);
                Enabled = config.Define("enabled", true, section,
                    TextTable.Later(TextKeys.Enabled), TextTable.Later(TextKeys.EnabledTip));
                foreach (Definition perk in Catalogue.All)
                {
                    Definition entry = perk;
                    Offers[entry.Slug] = config.Define("offer_" + entry.Slug, true, section,
                        () => TextTable.Get(TextKeys.Offer, entry.Name()), TextTable.Later(TextKeys.OfferTip));
                }
                OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Runtime.Fault);
            });
        }

        private static void NoteFault(string id, Exception error) =>
            UnityEngine.Debug.LogWarning("[Perks] a fault in note " + id + "; note delivery skipped. "
                + error.GetType().Name + ": " + error.Message);

        public void OnEnable()
        {
            Incompatible.Enable();
            Runtime.Guard("enabling", () =>
            {
                Runtime.Reset();
                Runtime.Registered.Clear();
                // A second call must not leave two copies of a patch on a method.
                new Harmony(HarmonyId).UnpatchAll(HarmonyId);
                Bindings.Enable();
                SummaryRow.Enable();
                ModHelper.RemoveStartingPerks(Id);
                foreach (Definition entry in Catalogue.All)
                    Runtime.Register(entry);
                ModHook.OnGenerateCustomerLate -= Customers.Generate;
                ModHook.OnGenerateCustomerLate += Customers.Generate;
                ModHook.OnShutterClosedLate -= Night.Closed;
                ModHook.OnShutterClosedLate += Night.Closed;
                ModHook.OnHandlingNightlyServicesEarly -= Night.Services;
                ModHook.OnHandlingNightlyServicesEarly += Night.Services;
                ModHook.OnGameLoadedEarly -= Runtime.Loaded;
                ModHook.OnGameLoadedEarly += Runtime.Loaded;
                Runtime.Summary();
            });
        }

        public void OnDisable()
        {
            Incompatible.Disable();
            Runtime.Guard("disabling", () =>
            {
                ModHook.OnGenerateCustomerLate -= Customers.Generate;
                ModHook.OnShutterClosedLate -= Night.Closed;
                ModHook.OnHandlingNightlyServicesEarly -= Night.Services;
                ModHook.OnGameLoadedEarly -= Runtime.Loaded;
                ModHelper.RemoveStartingPerks(Id);
                new Harmony(HarmonyId).UnpatchAll(HarmonyId);
                Runtime.Reset();
                Runtime.Registered.Clear();
            });
        }
    }
}
