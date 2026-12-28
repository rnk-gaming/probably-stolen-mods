using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private static readonly HashSet<string> upgradeMaterials = new(
            Levels.All.Take(Levels.HighestBuilt).SelectMany(level => level.Materials.Keys), StringComparer.Ordinal);

        internal string UpgradeReasons(GameItem item, int offered, bool intake)
        {
            string id = item.identifier;
            string packed = CompactedMaterial.Kind(item);
            if (upgradeMaterials.Contains(packed ?? id))
                return DropRefusals.Join(DescribeUpgrade(item, packed ?? id, offered, intake, false));
            var recipe = NextLevel()?.Materials;
            if (recipe == null || packed != null)
                return null;
            foreach (string material in recipe.Keys.OrderByDescending(key => key.Length))
                if (DropRefusals.ContainsMaterial(id, material)
                    && DescribeUpgrade(item, material, offered, intake, true).Count == 0)
                    return DropRefusals.NearMiss(id, material, DropRefusals.ItemName(material));
            return null;
        }

        private Level NextLevel()
        {
            int level = Record.State?.Level ?? 0;
            return level >= 1 && level < Levels.HighestBuilt ? Levels.At(level + 1) : null;
        }

        private List<string> DescribeUpgrade(GameItem item, string material, int offered, bool intake,
            bool hypothetical)
        {
            var reasons = new List<string>();
            DescribeAvailability(reasons);
            if (intake && (Window == null || !Window.IsVisible() || upgradePanel == null || upgradePanel.isHidden))
                reasons.Add("the Core drop slot is closed");
            if (!hypothetical)
                DescribeMaterial(item, offered, reasons);
            Level next = NextLevel();
            if (next == null)
            {
                if (Record.State?.Level == Levels.HighestBuilt)
                    reasons.Add("the highest level available in this version is reached");
                return reasons;
            }
            if (!(FaucetResearch.Registered || FaucetResearch.Failed)
                || !Levels.MayBuild(next.Number, !FaucetResearch.Failed, FaucetResearch.Unlocked))
                reasons.Add(FaucetResearch.Registered ? ResearchName(next) + " is not researched"
                    : "the research for the next level is unavailable");
            DescribeRecipe(item, next, material, hypothetical, reasons);
            return reasons;
        }

        private static string ResearchName(Level next) => next.NameKey switch
        {
            TextKeys.Level2Name => "Filter housing",
            TextKeys.Level3Name => "UV chamber",
            TextKeys.Level4Name => "Filter rack",
            _ => TextTable.Get(next.ResearchNameKey)
        };

        private void DescribeAvailability(List<string> reasons)
        {
            if (!FaucetRuntime.Setting())
                reasons.Add(DropRefusals.Off("Treat tap water"));
            if (!RunAvailable || !FaucetRuntime.Running || !FaucetRuntime.LoadComplete
                || !ReferenceEquals(Token, FaucetRuntime.Token))
                reasons.Add("the faucet is not ready");
            if (Broken || saveFailed || Archive.FailedCapture || !Record.Ready || Record.Frozen || Record.WriteFailed
                || Record.State == null || Record.State.HasInvalidEntries
                || Record.State.Level < 1 || Record.State.Level > Levels.HighestBuilt)
                reasons.Add("the faucet's saved upgrades could not be read or saved");
            if (mutating)
                reasons.Add("the faucet is already changing");
        }

        private static void DescribeMaterial(GameItem item, int offered, List<string> reasons)
        {
            if (item.unitCount < 1 || offered < 1 || Material.Spent(item))
                reasons.Add("the dropped item has no unused units");
            if (!GameAccess.Owned(item))
                reasons.Add("the dropped item is not owned");
            if (GameAccess.Flagged(item))
                reasons.Add("the dropped item can be flagged as contraband");
            if (GameAccess.HasItems(item))
                reasons.Add("the dropped item still contains items");
        }

        private void DescribeRecipe(GameItem item, Level next, string material, bool hypothetical,
            List<string> reasons)
        {
            var paid = Record.State.Materials;
            if (!next.Materials.TryGetValue(material, out int needed))
            {
                string names = string.Join(", ", next.Materials
                    .Where(cost => !paid.TryGetValue(cost.Key, out int count) || count < cost.Value)
                    .Select(cost => DropRefusals.ItemName(cost.Key)));
                reasons.Add(names.Length > 0 ? "the next step needs " + names
                    : "the next level has no material left to pay");
                return;
            }
            if (!hypothetical && !GameAccess.UpgradeMaterialFor(next.Number, item, material))
                reasons.Add("the next step needs an unused " + DropRefusals.ItemName(material));
            if (paid.TryGetValue(material, out int countPaid))
            {
                if (countPaid < 0)
                    reasons.Add("the saved payment for this material is invalid");
                if (countPaid >= needed)
                    reasons.Add("the next step already has enough of this material");
            }
        }
    }
}
