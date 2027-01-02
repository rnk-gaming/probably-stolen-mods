using System;
using LocalMods;

namespace Backpacks
{
    public class BackpacksMod : IMod
    {
        internal const string Version = "1.11.3";
        internal static bool Running;
        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest);
            Storage.Prefix = "[Backpacks]";
            TextTable.Start(manifest.ID, TextFault);
            // Mods it does not go together with: add one list line and two rows in en.csv.
            Incompatible.Register(manifest.ID, "[Backpacks]", new IncompatibleMod[]
            {
                // No confirmed conflicts yet.
            }, NoteFault);
            Storage.Guard("backpack version", () => Storage.Log?.Invoke(Storage.Prefix + " v" + Version));
            Storage.Guard("backpack settings", () => Backpacks.Configure(manifest.ID));
            Storage.Guard("own pack settings", () => OwnPacks.Configure(manifest.ID));
            Storage.Guard("starting perk settings", () => BackpackPerks.Configure(manifest.ID));
            OwnPacks.Subscribe();
            DebugTools.Register(manifest.ID);
            Storage.Guard("backpack source settings", () => BackpackSources.Configure(manifest.ID));
            ModHook.OnPlaceInventorInventoryItemLate += BackpackSources.Jackson;
            ModHook.OnGenerateCustomerVeryLate += BackpackSources.Sellers;
            OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Storage.Fault);
            SettingsNumbers.Install(manifest.ID, "mod." + manifest.ID, Storage.Fault);
            ModHook.OnCreateTooltipLate += AddTooltip;
        }

        // TextTable reports each text fault once; keep gameplay fault counts untouched.
        private static void TextFault(string where, Exception error) =>
            Storage.Log?.Invoke(Storage.Prefix + " a fault in " + where + "; using text fallback. "
                + error.GetType().Name + ": " + error.Message);

        private static void NoteFault(string id, Exception error) =>
            UnityEngine.Debug.LogWarning("[Backpacks] a fault in note " + id + "; note delivery skipped. "
                + error.GetType().Name + ": " + error.Message);

        public void OnEnable()
        {
            Incompatible.Enable();
            SettingsNumbers.Enable();
            Running = true;
            Material.Enable();
            CompactedMaterial.Install("mod.rnk.backpacks",
                Backpacks.CanApplyCompacted, () => Backpacks.Switch("stack_steps"), Backpacks.CompactedProgress);
            BackpackStackPatch.Reset();
            ModHook.OnModAssetsLoaded -= BackpackStackPatch.AssetsLoaded;
            ModHook.OnModAssetsLoaded += BackpackStackPatch.AssetsLoaded;
            ModHook.OnGameLoadedEarly -= BackpackStackPatch.RefreshStacking;
            ModHook.OnGameLoadedEarly += BackpackStackPatch.RefreshStacking;
            BackpackStackPatch.RefreshStacking();
            TabHover.Enable();
            ModHook.OnModItemDirectoryInit -= OwnPackItems.Register;
            ModHook.OnModItemDirectoryInit += OwnPackItems.Register;
            ModHook.OnCreateTooltipLate -= AddTooltip;
            ModHook.OnCreateTooltipLate += AddTooltip;
            ModHook.OnPlaceInventorInventoryItemLate -= BackpackSources.Jackson;
            ModHook.OnPlaceInventorInventoryItemLate += BackpackSources.Jackson;
            ModHook.OnGenerateCustomerVeryLate -= BackpackSources.Sellers;
            ModHook.OnGenerateCustomerVeryLate += BackpackSources.Sellers;
            BackpackPerks.Enable();
            RemovalList.Register(Texts.ModId, TextTable.Early(TextKeys.OptionsTitle),
                TextTable.Early(TextKeys.SectionBackpacks), Removal.Describe);
        }

        public void OnDisable()
        {
            Material.Disable();
            Incompatible.Disable();
            SettingsNumbers.Disable();
            Running = false;
            CompactedMaterial.Uninstall();
            ModHook.OnModAssetsLoaded -= BackpackStackPatch.AssetsLoaded;
            ModHook.OnGameLoadedEarly -= BackpackStackPatch.RefreshStacking;
            BackpackStackPatch.Reset();
            UpgradeView.Disable();
            TabHover.Disable();
            ModHook.OnModItemDirectoryInit -= OwnPackItems.Register;
            BackpackPerks.Disable();
            RemovalList.Disable();
            ModHook.OnCreateTooltipLate -= AddTooltip;
            ModHook.OnPlaceInventorInventoryItemLate -= BackpackSources.Jackson;
            ModHook.OnGenerateCustomerVeryLate -= BackpackSources.Sellers;
        }

        private static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            Backpacks.AddTooltip(builder, item);
            Pockets.AddTooltip(builder, item);
        }
    }
}
