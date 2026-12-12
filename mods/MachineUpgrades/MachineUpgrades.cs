using System;
using LocalMods;

namespace MachineUpgrades
{
    public class MachineUpgradesMod : IMod
    {
        internal const string Version = "3.5.0";
        internal static bool Running;
        private static readonly Action<RichTextBuilder, GameItem> WriteTooltip = Upgrades.AddTooltip;

        public void Init(ModManifest manifest)
        {
            Storage.Prefix = "[Machine Upgrades]";
            Storage.Guard("machine version", () => Storage.Log?.Invoke(Storage.Prefix + " v" + Version));
            TextTable.Start(manifest.ID, TextFault);
            // Mods it does not go together with: add one list line and two rows in en.csv.
            Incompatible.Register(manifest.ID, "[Machine Upgrades]", new IncompatibleMod[]
            {
                // No confirmed conflicts yet.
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
            CompactedMaterial.NativeRepeat = () => Running && Upgrades.NativeSteps();
            CompactedMaterial.Install("mod.rnk.machine-upgrades",
                Upgrades.CanApplyCompacted, Upgrades.StackSteps, Upgrades.CompactedProgress);
            Storage.Guard("adding tooltip hook", () =>
            {
                ModHook.OnCreateTooltipLate -= AddTooltip;
                ModHook.OnCreateTooltipLate += AddTooltip;
            });
        }

        public void OnDisable()
        {
            Incompatible.Disable();
            Running = false;
            CompactedMaterial.Uninstall();
            ModHook.OnCreateTooltipLate -= AddTooltip;
        }

        private static void AddTooltip(RichTextBuilder builder, GameItem item) =>
            PatchGuard.Run("machine tooltip", builder, item, WriteTooltip);
    }
}
