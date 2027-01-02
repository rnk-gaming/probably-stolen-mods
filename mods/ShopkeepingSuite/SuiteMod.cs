using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LocalMods;
using UnityEngine;

namespace ShopkeepingSuite
{
    public sealed class SuiteMod : IMod
    {
        internal const string Id = "rnk.shopkeeping-suite";
        internal const string Version = "0.14.3";
        internal static Func<string, bool> IsRunning = ModHelper.IsModRunning;
        internal static Assembly LoadedAssembly(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest, () => Shapes.Unavailable.Select(reason =>
                reason.Replace("static/instance", "static or instance")
                    .Replace("public getter/static/indexer", "public getter, static or indexer")
                    .Replace("type/public getter/static", "type, public getter or static")
                    .Replace("type/getter/static", "type, getter or static")),
                SavedRecords);
            try
            {
                TextTable.Start(manifest.ID, Fault);
                // Mods it does not go together with: add one list line and two rows in en.csv.
                Incompatible.Register(manifest.ID, "[Shopkeeping Suite]", new IncompatibleMod[] {
                    new IncompatibleMod("loyce_shop_assist", "shop_assist"), }, NoteFault);
                RegisterSettings();
            }
            catch (Exception error)
            {
                Fault("settings", error);
            }
        }

        private static void NoteFault(string id, Exception error)
            => UnityEngine.Debug.LogWarning("[Shopkeeping Suite] a fault in note " + id
            + "; note delivery skipped. " + error.GetType().Name + ": " + error.Message);
        public void OnEnable()
        {
            Incompatible.Enable();
            SettingsNumbers.Enable();
            try
            {
                Shapes.Apply();
                PreviewLifecycle.Enable();
                SubscribeSaving();
                ModHook.OnCreateTooltipLate -= SuiteRuntime.Tooltip;
                ModHook.OnGameLoadedEarly -= SuiteRuntime.Loaded;
                ModHook.OnShutterOpenedLate -= SuiteRuntime.Opened;
                ModHook.OnShutterClosedLate -= SuiteRuntime.Closed;
                ModHook.OnModAssetsLoaded -= SuiteRuntime.AssetsLoaded;
                ModHook.OnCreateTooltipLate += SuiteRuntime.Tooltip;
                ModHook.OnGameLoadedEarly += SuiteRuntime.Loaded;
                ModHook.OnShutterOpenedLate += SuiteRuntime.Opened;
                ModHook.OnShutterClosedLate += SuiteRuntime.Closed;
                ModHook.OnModAssetsLoaded += SuiteRuntime.AssetsLoaded;
                SuiteRuntime.Active = true;
                var status = new List<string>();
                foreach (string key in Settings.Keys)
                    status.Add(key + "=" + (Settings.Disabled.Contains(key) ? "unavailable" : Settings.On(key)
                    ? "on" : "off"));
                Log("[Shopkeeping Suite] loaded " + Version + ": " + string.Join(", ", status) + "; price_margin="
                    + Settings.PriceMargin() + "; price_margin_strong=" + Settings.PriceMarginStrong()
                    + "; unavailable targets: " + string.Join(", ", Shapes.LogReasons));
            }
            catch (Exception error)
            {
                Fault("enabling", error);
            }

            SuiteRuntime.TryStartLoop(false);
        }

        public void OnDisable()
        {
            PreviewLifecycle.Disable();
            Incompatible.Disable();
            SettingsNumbers.Disable();
            Counterfeit.Reset();
            try
            {
                SuiteRuntime.StopLoop();
            }
            catch (Exception error)
            {
                Fault("stopping", error);
            }

            try
            {
                UnsubscribeSaving();
                ModHook.OnCreateTooltipLate -= SuiteRuntime.Tooltip;
                ModHook.OnGameLoadedEarly -= SuiteRuntime.Loaded;
                ModHook.OnShutterOpenedLate -= SuiteRuntime.Opened;
                ModHook.OnShutterClosedLate -= SuiteRuntime.Closed;
                ModHook.OnModAssetsLoaded -= SuiteRuntime.AssetsLoaded;
                Shapes.Unpatch();
                SuiteWindow.Close();
                Marks.Reset();
                ModHelper.RemoveGameOptions(Id);
            }
            catch (Exception error)
            {
                Fault("disabling", error);
            }
        }

        internal static void SubscribeSaving()
        {
            UnsubscribeSaving();
            ModHook.OnAfterhourLeaveLate += HandsHome.Returned;
            ModHook.OnGameSaving += SuiteRuntime.Saving;
            ModHook.OnGameLoadedInit += SuiteRuntime.ClearRecovery;
            ModHook.OnGameLoadedInit += CashBalance.Loading;
            ModHook.OnGameLoadedEarly += CashBalance.Loaded;
            ModHook.OnGameLoadedLate += CashBalance.Late;
            ModHook.OnNewGameStarted += SuiteRuntime.NewRun;
        }

        internal static void UnsubscribeSaving()
        {
            ModHook.OnAfterhourLeaveLate -= HandsHome.Returned;
            ModHook.OnGameSaving -= SuiteRuntime.Saving;
            ModHook.OnGameLoadedInit -= SuiteRuntime.ClearRecovery;
            ModHook.OnGameLoadedInit -= CashBalance.Loading;
            ModHook.OnGameLoadedEarly -= CashBalance.Loaded;
            ModHook.OnGameLoadedLate -= CashBalance.Late;
            ModHook.OnNewGameStarted -= SuiteRuntime.NewRun;
        }

        private static void SavedRecords(Action<string, int> add)
        {
            ReportNotes.Records(Id, add, Ledger.MainKey, Ledger.PaymentsKey, Ledger.CashKey, Ledger.StandingKey,
                Ledger.MainKey + "_wide", Ledger.PaymentsKey + "_wide", "search_preview_v1");
            if (StationReserve.Running)
                ReportNotes.Records(Id, add, Ledger.StationKey);
        }

        internal static Action<string> Log = message => Debug.LogWarning(message);
        static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly Action<string, Exception> writeFault = WriteFault;
        private static readonly Action<string, Exception> fault = Fault;

        private static void WriteFault(string where, Exception error)
        {
            string message = error.Message;
            Log("[Shopkeeping Suite] " + where + ": "
                + (string.IsNullOrWhiteSpace(message) ? error.GetType().Name : message));
        }

        internal static void Fault(string where, Exception error) =>
            FaultGuard.Report(reported, where, writeFault, error);

        internal static void WarnOnce(string key, Exception warning, Func<string> details = null) =>
            FaultGuard.Report(reported, key, (_, error) => Log("[Shopkeeping Suite] "
                + error.Message + details?.Invoke()), warning);

        internal static void LogOnce(string key, string message) =>
            FaultGuard.Report(reported, key, message, Log, "[Shopkeeping Suite] ");

        private static void RegisterSettings()
        {
            ModConfig config = ModConfig.For(Id);
            string section = TextTable.Early(TextKeys.SectionShopkeepingSuite);
            foreach (var option in Settings.Options)
            {
                string key = option.Key;
                ConfigEntry<bool> entry = config.Define(key, true, section, TextTable.Later(option.Label),
                    TextTable.Later(option.Tip));
                Settings.Entries[key] = entry;
                entry.OnChanged += value => SuiteRuntime.SettingsChanged();
            }

            Settings.Key = config.Define("open_key", "F6", section, TextTable.Later(TextKeys.OpenKeyLabel));
            Settings.MarkSize = config.Define("mark_size", 2, section, TextTable.Later(TextKeys.MarkSizeLabel), 1,
                3, TextTable.Later(TextKeys.MarkSizeDescription));
            Settings.MarkSize.OnChanged += value => Marks.RequestAll();
            Settings.PriceMarginEntry = config.Define("price_margin", 5, section,
                TextTable.Later(TextKeys.PriceMarginLabel), 1, 100, TextTable.Later(TextKeys.PriceMarginDescription));
            Settings.PriceMarginStrongEntry = config.Define("price_margin_strong", 20, section,
                TextTable.Later(TextKeys.PriceMarginStrongLabel), 1, 300,
                TextTable.Later(TextKeys.PriceMarginStrongDescription));
            Settings.PriceMarginEntry.OnChanged += value => Marks.RequestAll();
            Settings.PriceMarginStrongEntry.OnChanged += value => Marks.RequestAll();
            Settings.LampXEntry = config.Define("inspection_lamp_x", -244, section,
                TextTable.Later(TextKeys.LampXLabel), -960, 960, TextTable.Later(TextKeys.LampXDescription));
            Settings.LampYEntry = config.Define("inspection_lamp_y", 11, section,
                TextTable.Later(TextKeys.LampYLabel), -540, 540, TextTable.Later(TextKeys.LampYDescription));
            LocalMods.OptionsMenu.Register(Id, TextTable.Early(TextKeys.Title), Fault);
            SettingsNumbers.Install(Id, Shapes.Owner + ".settings-numbers", Fault);
            ModHelper.AddGameOptionKeyBind(Id, ModHelper.OPTION_SECTION_KEYBIND, "open_key",
                TextTable.Later(TextKeys.OpenKeyLabel), Settings.KeyCode, value =>
            {
                try
                {
                    Settings.Key.Set(value.ToString());
                }
                catch (Exception error)
                {
                    Fault("key setting", error);
                }
            }, TextTable.Later(TextKeys.OpenKeyDescription));
        }

        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, fault);

        internal static MiddaySaveHold SaveHold(string id, string wait, string release) =>
            new MiddaySaveHold(id, wait, release, message => ReputationFeed.Notify(message, "default"), fault);
    }
}
