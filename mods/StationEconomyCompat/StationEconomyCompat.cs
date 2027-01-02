using System;
using LocalMods;

namespace StationEconomyCompat
{
    public class StationEconomyCompatMod : IMod
    {
        internal const string Version = "2.11.3";
        internal static ConfigEntry<bool> Enabled, OverSides, FitText, English, Names, Furnace, Hoppers,
            Previews, Initials, FundedFounding, BulkMaterials, ReportUntranslatedTexts;
        internal static ConfigEntry<int> FitShare;

        public void Init(ModManifest manifest)
        {
            ReportNotes.RegisterWithTexts(manifest);
            TextTable.Start(manifest.ID, Bridge.Fault);
            // Mods it does not go together with: add one list line and two rows in en.csv.
            Incompatible.Register(manifest.ID, "[Station Economy Compat]", new IncompatibleMod[]
            {
                // No confirmed conflicts yet.
            }, NoteFault);
            Bridge.HarmonyId = "mod." + manifest.ID;
            try
            {
                DefineSettings(manifest.ID);
                OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Bridge.Fault);
            }
            catch (Exception error) { Bridge.Fault("settings", error); }
        }

        private static void DefineSettings(string id)
        {
            var config = ModConfig.For(id);
            string section = TextTable.Early(TextKeys.Section);
            Enabled = Toggle(config, section, "phone_in_view", TextKeys.PhoneInView, TextKeys.PhoneInViewTip);
            OverSides = Toggle(config, section, "phone_over_sides",
                TextKeys.PhoneOverSides, TextKeys.PhoneOverSidesTip);
            FitText = Toggle(config, section, "phone_fit_text", TextKeys.PhoneFitText, TextKeys.PhoneFitTextTip);
            FitShare = config.Define("phone_fit_share", Rules.DefaultShare, section,
                TextTable.Later(TextKeys.PhoneFitShare), Rules.LeastShare, Rules.MostShare,
                TextTable.Later(TextKeys.PhoneFitShareTip));
            English = Toggle(config, section, "english_additions",
                TextKeys.EnglishAdditions, TextKeys.EnglishAdditionsTip);
            English.OnChanged += EnglishAdditions.SettingChanged;
            Names = Toggle(config, section, "english_names", TextKeys.EnglishNames, TextKeys.EnglishNamesTip);
            Previews = Toggle(config, section, "english_previews",
                TextKeys.EnglishPreviews, TextKeys.EnglishPreviewsTip);
            Initials = Toggle(config, section, "english_initials",
                TextKeys.EnglishInitials, TextKeys.EnglishInitialsTip);
            Furnace = Toggle(config, section, "furnace_feed", TextKeys.FurnaceFeed, TextKeys.FurnaceFeedTip);
            Hoppers = Toggle(config, section, "furnace_hopper", TextKeys.FurnaceHopper, TextKeys.FurnaceHopperTip);
            FundedFounding = Toggle(config, section, "funded_shop_founding",
                TextKeys.FundedFounding, TextKeys.FundedFoundingTip);
            BulkMaterials = Toggle(config, section, "bulk_stack_materials",
                TextKeys.BulkMaterials, TextKeys.BulkMaterialsTip);
            BulkMaterials.OnChanged += BulkStackUse.SettingChanged;
            ReportUntranslatedTexts = Toggle(config, section, "report_untranslated_texts",
                TextKeys.ReportUntranslatedTexts, TextKeys.ReportUntranslatedTextsTip, defaultValue: false);
        }

        private static ConfigEntry<bool> Toggle(ModConfig config, string section,
            string key, string label, string tip, bool defaultValue = true) =>
            config.Define(key, defaultValue, section, TextTable.Later(label), TextTable.Later(tip));

        private static void NoteFault(string id, Exception error) =>
            UnityEngine.Debug.LogWarning("[Station Economy Compat] a fault in note " + id
                + "; note delivery skipped. " + error.GetType().Name + ": " + error.Message);

        public void OnEnable()
        {
            Incompatible.Enable();
            EnglishAdditions.Active = true;
            EnglishNames.Active = true;
            EnglishPreviews.Active = true;
            EnglishInitials.Active = true;
            FurnaceFeed.Active = true;
            FurnaceHopper.Active = true;
            FundedShopFounding.Active = true;
            BulkStackUse.Active = true;
            CompactedGoods.Active = true;
            FarmStoryGoods.Active = true;
            ShippingBoxes.Active = true;
            ModHook.OnModAssetsLoaded -= OnModAssetsLoaded;
            ModHook.OnGameLoadedEarly -= Bridge.InstallOrSayWhy;
            ModHook.OnGameLoadedLate -= CompactedCollectors.TryInstall;
            ModHook.OnNewGameStarted -= OnNewGameStarted;
            ModHook.OnModAssetsLoaded += OnModAssetsLoaded;
            ModHook.OnGameLoadedEarly += Bridge.InstallOrSayWhy;
            ModHook.OnGameLoadedLate += CompactedCollectors.TryInstall;
            ModHook.OnNewGameStarted += OnNewGameStarted;
            Bridge.TryInstall();
        }

        public void OnDisable()
        {
            CompactedGoods.Active = false;
            FarmStoryGoods.Active = false;
            Incompatible.Disable();
            EnglishAdditions.Disable();
            PhoneEnglishLabels.Disable();
            PhoneReplyRoom.Disable();
            EnglishNames.Disable();
            EnglishHistory.Disable();
            EnglishPreviews.Disable();
            EnglishInitials.Disable();
            FurnaceFeed.Disable();
            FurnaceHopper.Disable();
            FundedShopFounding.Disable();
            ShippingBoxes.Disable();
            BulkStackUse.Disable();
            ModHook.OnModAssetsLoaded -= OnModAssetsLoaded;
            ModHook.OnGameLoadedEarly -= Bridge.InstallOrSayWhy;
            ModHook.OnGameLoadedLate -= CompactedCollectors.TryInstall;
            ModHook.OnNewGameStarted -= OnNewGameStarted;
            // The loader removes all patches under HarmonyId afterwards.
            Bridge.Installed = false;
            Bridge.ConvertInstalled = false;
            Bridge.FitInstalled = false;
        }

        private static void OnModAssetsLoaded(LoadedMod mod) => Bridge.TryInstall();

        private static void OnNewGameStarted(string _) => CompactedCollectors.TryInstall();
    }
}
