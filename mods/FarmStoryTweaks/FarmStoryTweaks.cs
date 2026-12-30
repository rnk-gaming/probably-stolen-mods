using System;
using LocalMods;

namespace FarmStoryTweaks
{
    public class StockOddsMod : IMod
    {
        internal const string Version = "3.5.1";
        internal static ConfigEntry<int> UnownedChance;
        internal static ConfigEntry<int> OwnedChance;

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest);
            try
            {
                TextTable.Start(manifest.ID, Faults.Report);
                // Mods it does not go together with: add one list line and two rows in en.csv.
                Incompatible.Register(manifest.ID, "[Farm Story Tweaks]", new IncompatibleMod[]
                {
                    // No confirmed conflicts yet.
                }, NoteFault);
                ModConfig config = ModConfig.For(manifest.ID);
                string section = TextTable.Early(TextKeys.Section);
                UnownedChance = config.Define("unowned_chance", StockRules.DefaultUnownedChance, section,
                    TextTable.Later(TextKeys.UnownedChance), 0, 100, TextTable.Later(TextKeys.UnownedChanceTip));
                OwnedChance = config.Define("owned_chance", StockRules.DefaultOwnedChance, section,
                    TextTable.Later(TextKeys.OwnedChance), 0, 100, TextTable.Later(TextKeys.OwnedChanceTip));

                OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Faults.Report);
                SettingsNumbers.Install(manifest.ID, "mod." + manifest.ID, Faults.Report);
            }
            catch (Exception error)
            {
                Faults.Report("initialising", error);
            }
        }

        private static void NoteFault(string id, Exception error) =>
            UnityEngine.Debug.LogWarning("[Farm Story Tweaks] a fault in note " + id + "; note delivery skipped. "
                + error.GetType().Name + ": " + error.Message);

        public void OnEnable()
        {
            Incompatible.Enable();
            SettingsNumbers.Enable();
            Faults.Guard("enabling", SubscribeOffers);
            FermentingWinePicture.Enable();
            FlowerEnglish.Enable();
        }

        private static void SubscribeOffers()
        {
            UnsubscribeOffers();
            ModHook.OnPlaceInventorInventoryItemEarly += MachineStock.OfferOwnedMachines;
        }

        public void OnDisable()
        {
            FlowerEnglish.Disable();
            FermentingWinePicture.Disable();
            Incompatible.Disable();
            SettingsNumbers.Disable();
            Faults.Guard("disabling", UnsubscribeOffers);
        }

        private static void UnsubscribeOffers() =>
            ModHook.OnPlaceInventorInventoryItemEarly -= MachineStock.OfferOwnedMachines;
    }
}
