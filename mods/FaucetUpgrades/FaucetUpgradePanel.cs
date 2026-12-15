using System;
using System.Collections.Generic;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal GameSlotInventory UpgradeIntake;
        private MachineryPanel upgradePanel;
        internal FaucetCore core;

        private MachineryPanel UpgradePanel()
        {
            UpgradeIntake = new GameSlotInventory(3, 2);
            UpgradeIntake.SetMachineryStyle();
            AttachCore();
            upgradePanel = new MachineryPanel(TextTable.Get(TextKeys.PanelUpgrade),
                new MachineryIntake(UpgradeIntake), "core");
            return upgradePanel;
        }

        private void AttachCore()
        {
            core = new FaucetCore(this);
            if (!core.Attach(UpgradeIntake))
                UpgradeIntake.mayInventoryAddItemFunc = (item, inventory) => CanUpgrade(item);
            // The checked transfer patch pays directly from the source; no item enters this intake.
            UpgradeIntake.mayInventoryRemoveItemFunc = (item, inventory) => false;
        }

        internal bool CanUpgrade(GameItem item) => Window != null && Window.IsVisible()
            && upgradePanel != null && !upgradePanel.isHidden && CanPayUpgrade(item);

        internal bool CanPayUpgrade(GameItem item)
            => CanPayMaterial(item, item?.identifier);

        internal bool CanPayMaterial(GameItem item, string material)
        {
            try
            {
                if (!Ready || mutating || item == null || item.unitCount < 1 || !GameAccess.Owned(item)
                    || GameAccess.Flagged(item) || GameAccess.HasItems(item)
                    || !FaucetResearch.MayBuild(Record.State.Level + 1))
                    return false;
                int next = Record.State.Level + 1;
                if (!GameAccess.UpgradeMaterialFor(next, item, material))
                    return false;
                int paid = Record.State.Materials.TryGetValue(material, out int count) ? count : 0;
                return paid >= 0 && paid < Levels.At(next).Materials[material];
            }
            catch (Exception error)
            {
                FaucetMod.Fault("checking faucet upgrade material", error);
                return false;
            }
        }

        internal bool Upgrade(GameItem item, int offered = int.MaxValue)
        {
            if (!CanPayUpgrade(item))
                return false;
            mutating = true;
            try
            {
                return UpgradeMaterials.Drop(Record.State, item, offered);
            }
            finally
            {
                mutating = false;
                Refresh();
            }
        }

        internal string[] UpgradeLines()
        {
            if (Record.State == null)
                return Array.Empty<string>();
            int next = Record.State.Level + 1;
            if (next > Levels.HighestBuilt)
            {
                return new[] { TextTable.Get(TextKeys.UpgradeVersionLimit) };
            }
            var row = Levels.At(next);
            var lines = new List<string> { TextTable.Get(row.NameKey), TextTable.Get(row.AddsKey) };
            if (!FaucetResearch.MayBuild(next))
                lines.Add(TextTable.Get(TextKeys.UpgradeNeedsResearch, TextTable.Get(row.ResearchNameKey)));
            foreach (var cost in row.Materials)
            {
                int paid = Record.State.Materials.TryGetValue(cost.Key, out int count) ? count : 0;
                lines.Add(TextTable.Get(TextKeys.UpgradeMaterial, GameAccess.MaterialName(cost.Key), paid, cost.Value));
            }
            return lines.ToArray();
        }
    }
}
