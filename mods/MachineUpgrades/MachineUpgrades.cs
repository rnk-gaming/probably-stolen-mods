using System;
using LocalMods;

namespace MachineUpgrades
{
    public class MachineUpgradesMod : IMod
    {
        internal const string Version = "3.6.4";
        internal static bool Running;
        private static readonly Action<RichTextBuilder, GameItem> WriteTooltip = Upgrades.AddTooltip;

        public void Init(ModManifest manifest)
        {
            ReportNotes.Register(manifest);
            Storage.Prefix = "[Machine Upgrades]";
            Storage.Guard("machine version", () => Storage.Log?.Invoke(Storage.Prefix + " v" + Version));
            TextTable.Start(manifest.ID, TextFault);
            Incompatible.Log = BottlePrinterCreatedPatch.ReportConflict;
            // Mods it does not go together with: add one list line and two rows in en.csv.
            Incompatible.Register(manifest.ID, "[Machine Upgrades]", new IncompatibleMod[]
            {
                new IncompatibleMod("better_bottle_printer", "better_bottle_printer"),
            }, NoteFault);
            Storage.Guard("machine settings", () => Upgrades.Configure(manifest.ID));
            OptionsMenu.Register(manifest.ID, TextTable.Early(TextKeys.OptionsTitle), Storage.Fault);
            ModHook.OnCreateTooltipLate += AddTooltip;
        }

        // Text faults must not count towards gameplay faults, which stop upgrade loops.
        private static void TextFault(string where, Exception error) =>
            Storage.Log?.Invoke(Storage.Prefix + " a fault in " + where + "; using text fallback. "
                + error.GetType().Name + ": " + error.Message);

        private static void NoteFault(string id, Exception error) =>
            UnityEngine.Debug.LogWarning("[Machine Upgrades] a fault in note " + id + "; note delivery skipped. "
                + error.GetType().Name + ": " + error.Message);

        public void OnEnable()
        {
            Incompatible.Enable();
            Running = true;
            Material.Enable();
            CompactedMaterial.NativeRepeat = RepeatNative;
            CompactedMaterial.Install("mod.rnk.machine-upgrades",
                Upgrades.CanApplyCompacted, Upgrades.StackSteps, Upgrades.CompactedProgress);
            Storage.Guard("adding tooltip hook", () =>
            {
                ModHook.OnCreateTooltipLate -= AddTooltip;
                ModHook.OnCreateTooltipLate += AddTooltip;
            });
            ModHook.OnModAssetsLoaded -= BottlePrinterCreatedPatch.ModsLoaded;
            ModHook.OnModAssetsLoaded += BottlePrinterCreatedPatch.ModsLoaded;
        }

        // The native loop queries the patched compactor gate after each use. At step
        // nine that gate can now admit our recipe, which has its own repeat switch.
        private static bool RepeatNative()
        {
            if (!Running || !Upgrades.NativeSteps())
                return false;
            GameItem target = CompactedMaterial.CurrentTarget;
            return target?.identifier != Upgrades.BottlePrinter || !Upgrades.IsUpgradeable(target)
                || BottlePrinterCreatedPatch.GameCanUpgrade(target) || Upgrades.StackSteps();
        }

        public void OnDisable()
        {
            Material.Disable();
            Incompatible.Disable();
            Running = false;
            CompactedMaterial.Uninstall();
            ModHook.OnCreateTooltipLate -= AddTooltip;
            ModHook.OnModAssetsLoaded -= BottlePrinterCreatedPatch.ModsLoaded;
        }

        private static void AddTooltip(RichTextBuilder builder, GameItem item) =>
            PatchGuard.Run("machine tooltip", builder, item, WriteTooltip);
    }
}
