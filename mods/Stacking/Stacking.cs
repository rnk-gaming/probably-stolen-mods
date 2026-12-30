using System;
using System.Collections.Generic;
using System.Globalization;
using LocalMods;

namespace Stacking
{
    public partial class StackingMod : IMod
    {
        internal const string Version = "1.24.1";
        internal static readonly Dictionary<string, ConfigEntry<bool>> Switches =
            new Dictionary<string, ConfigEntry<bool>>();
        internal static readonly Dictionary<string, ConfigEntry<string>> ItemLists =
            new Dictionary<string, ConfigEntry<string>>();
        internal static readonly Dictionary<string, ConfigEntry<int>> Limits =
            new Dictionary<string, ConfigEntry<int>>();

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest, records: PackedMaterials.SavedRecords);
            try
            {
                TextTable.Start(manifest.ID, Bridge.Fault);
                // Mods it does not go together with: add one list line and two rows in en.csv.
                Incompatible.Register(manifest.ID, "[Stacking]", new IncompatibleMod[]
                {
                    new IncompatibleMod("local.item-stacks", "item_stacks"),
                    new IncompatibleMod("keycard_stack", "keycard_stack"),
                }, NoteFault);
                Bridge.HarmonyId = "mod.rnk.stacking";
                ModConfig config = ModConfig.For(manifest.ID);
                DefineSwitches(config);
                DefineLimits(config);
                DefineItemLists(config);
                OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Bridge.Fault);
                SettingsNumbers.Install(manifest.ID, Bridge.HarmonyId, Bridge.Fault);
            }
            catch (Exception error)
            {
                Bridge.Fault("settings", error);
            }
        }

        private static void NoteFault(string id, Exception error) =>
            UnityEngine.Debug.LogWarning("[Stacking] a fault in note " + id + "; note delivery skipped. "
                + error.GetType().Name + ": " + error.Message);

        public void OnEnable()
        {
            Incompatible.Enable();
            SettingsNumbers.Enable();
            EconomyStackingNote.Enable();
            Bridge.Reset();
            Bridge.Active = true;
            ModHook.OnModAssetsLoaded -= OnModAssetsLoaded;
            ModHook.OnGameLoadedEarly -= LoadedEarly;
            ModHook.OnGameLoadedLate -= PackedMaterials.LoadHeld;
            ModHook.OnNewGameStarted -= PackedMaterials.NewGame;
            ModHook.OnCreateTooltipLate -= Tooltip;
            ModHook.OnModAssetsLoaded += OnModAssetsLoaded;
            ModHook.OnGameLoadedEarly += LoadedEarly;
            ModHook.OnGameLoadedLate += PackedMaterials.LoadHeld;
            ModHook.OnNewGameStarted += PackedMaterials.NewGame;
            ModHook.OnCreateTooltipLate += Tooltip;
            Bridge.TryInstall();
        }

        public void OnDisable()
        {
            Incompatible.Disable();
            SettingsNumbers.Disable();
            EconomyStackingNote.Disable();
            ModHook.OnModAssetsLoaded -= OnModAssetsLoaded;
            ModHook.OnGameLoadedEarly -= LoadedEarly;
            ModHook.OnGameLoadedLate -= PackedMaterials.LoadHeld;
            ModHook.OnNewGameStarted -= PackedMaterials.NewGame;
            ModHook.OnCreateTooltipLate -= Tooltip;
            Runtime.Mode = StackMode.Pending;
            Bridge.Reset(); // The loader removes all patches under HarmonyId afterwards.
        }

        private static void OnModAssetsLoaded(LoadedMod mod) => Runtime.Start();

        private static void LoadedEarly()
        {
            Later.Reset();
            Runtime.Start();
        }

        private static void Tooltip(RichTextBuilder builder, GameItem item)
        {
            if (!Bridge.Active)
                return;
            try
            {
                EngineRules.AddTooltip(builder, item);
            }
            catch (Exception error)
            {
                Bridge.Fault("describing a stack", error);
            }
            try
            {
                if (builder != null && !string.IsNullOrEmpty(item?.identifier)
                    && Bridge.Switch("item_ids_in_tooltips"))
                    // Format here so a damaged translation leaves the existing tooltip unchanged.
                    EngineRules.Line(builder, string.Format(CultureInfo.InvariantCulture,
                        TextTable.Get(TextKeys.TooltipItemId), item.identifier));
            }
            catch (Exception error)
            {
                Bridge.Fault("showing an item's ID", error);
            }
        }
    }
}
