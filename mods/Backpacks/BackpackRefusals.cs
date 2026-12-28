using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace Backpacks
{
    internal static partial class Backpacks
    {
        private static readonly string[] looseMaterials = PocketRules.Materials
            .Concat(BackpackRules.Materials).Concat(BackpackRules.Bags.Keys)
            .Concat(new[] { "printer_plastic", "kotton_fabric", "storage_bay_expansion_kit" })
            .Distinct(StringComparer.Ordinal).OrderByDescending(id => id.Length).ToArray();

        internal static string DropReasons(GameItem source, GameItem target)
        {
            if (!BackpacksMod.Running || !Pair(source, target))
                return null;
            string id = source.identifier;
            string pack = CompactedMaterial.Kind(source);
            if (pack != null || Array.IndexOf(looseMaterials, id) >= 0)
            {
                string material = pack ?? id;
                return SupportsMaterial(target.identifier, material)
                    ? DropRefusals.Join(DescribeDrop(source, target, material, loose: pack == null)) : null;
            }
            foreach (string material in looseMaterials)
                if (DropRefusals.ContainsMaterial(id, material)
                    && DescribeDrop(source, target, material, loose: false).Count == 0)
                    return DropRefusals.NearMiss(id, material, RefusalItemName(material));
            return null;
        }

        private static bool SupportsMaterial(string target, string material) =>
            material is "kotton_fabric" or "printer_plastic" || Array.IndexOf(BackpackRules.Materials, material) >= 0
            || BackpackRules.MaxTabs(target) > 0 && BackpackRules.TabMaterial(material)
            || PocketRules.UsesMaterial(target, material, false) || PocketRules.UsesMaterial(target, material, true);

        private static List<string> DescribeDrop(GameItem source, GameItem target, string material, bool loose)
        {
            var reasons = new List<string>();
            DropRefusals.AddSwitch(reasons, Switch, "backpacks_enabled", "Backpack upgrades");
            if (Storage.InCombat())
                reasons.Add("upgrades are unavailable during combat");
            if (OwnPacks.IsOwnPack(target.identifier) && !OwnPacks.Enabled())
                reasons.Add(DropRefusals.Off("Scavenger's Pack and Hauler's Pack"));
            if (!Storage.Owned(target))
                reasons.Add("the target backpack is not owned");
            if (loose && !Storage.Owned(source))
                reasons.Add("the dropped item is not owned");
            if (loose && (Material.Spent(source) || source.unitCount < 1))
                reasons.Add("the dropped item has no unused units");
            int[] current = Current(target, tolerateInvalid: true);
            if (current == null)
                reasons.Add("the backpack's storage could not be read");
            else
                DescribePlan(source, target, material, loose, current, reasons);
            return reasons;
        }

        private static void DescribePlan(GameItem source, GameItem target, string material, bool loose, int[] current,
            List<string> reasons)
        {
            UpgradeState state = ReadUpgradeState(material, target, current);
            Plan plan = SelectPlan(source, target, 0, state, material, hypothetical: !loose);
            if (plan != null)
            {
                if (ChangesWindow(plan) && !ShownContent.CanDescribeUpgrade(target))
                    reasons.Add("take the backpack out of its slot before upgrading its layout");
                return;
            }
            int before = reasons.Count;
            if (ChooseTrack(material, 0, state) == 2)
            {
                if (loose && Supported(source.identifier))
                {
                    if (source.unitCount != 1)
                        reasons.Add("a compartment needs a single donor bag");
                    if (!Storage.Empty(source))
                        reasons.Add("the donor bag is not empty");
                }
                if (!TabsAvailable())
                    reasons.Add("the backpack's compartments could not be changed");
                return;
            }
            DescribeDimensions(target.identifier, material, state, reasons);
            DescribeRecipes(target, material, state, reasons);
            if (reasons.Count == before)
                reasons.Add("this backpack has no upgrade that takes this material");
        }

        private static void DescribeDimensions(string targetId, string material, UpgradeState state,
            List<string> reasons)
        {
            if (material == "kotton_fabric")
            {
                DropRefusals.AddSwitch(reasons, Switch, "backpack_rows_enabled", "Backpack rows");
                if (state.NextRow == 0)
                    reasons.Add("the largest height is reached");
            }
            if (material != "printer_plastic" && material != BackpackRules.ColumnCost(targetId, 1).Material)
                return;
            DropRefusals.AddSwitch(reasons, Switch, "backpack_width_enabled", "Backpack width");
            if (state.NextColumn == 0)
                reasons.Add("the largest width is reached");
            else if (state.ColumnCost.Material != material && state.ColumnCost.Material != null)
                reasons.Add("the next width step needs " + RefusalItemName(state.ColumnCost.Material));
            else if (state.ColumnProgress >= state.ColumnCost.Units)
                reasons.Add("the saved width step has no material left to pay");
        }

        private static void DescribeRecipes(GameItem target, string material, UpgradeState state, List<string> reasons)
        {
            if (BackpackRules.TabMaterial(material) && BackpackRules.MaxTabs(target.identifier) > 0)
            {
                DropRefusals.AddSwitch(reasons, Switch, "backpack_tabs_enabled", "Backpack compartments");
                if (state.NextTab == null)
                    reasons.Add("the maximum number of compartments is reached");
                else if (state.NextTab != material)
                    reasons.Add("the next compartment needs " + RefusalItemName(state.NextTab));
            }
            int index = Array.IndexOf(BackpackRules.Materials, material);
            if (index >= 0)
            {
                DropRefusals.AddSwitch(reasons, Switch, "backpack_stacking_enabled", "Backpack stack size");
                DescribeRecipe("stack size", BackpackRules.Ingredients(state.Level), Progress(target),
                    BackpackRules.Materials, index, reasons);
            }
            DescribeSlotRecipe(target, material, false, reasons);
            DescribeSlotRecipe(target, material, true, reasons);
        }

        private static void DescribeSlotRecipe(GameItem target, string material, bool toolbox, List<string> reasons)
        {
            int index = Array.IndexOf(PocketRules.Materials, material);
            string id = target.identifier;
            if (index < 0 || !PocketRules.UsesMaterial(id, material, toolbox))
                return;
            string track = toolbox ? "toolbox slot" : "side bag slots";
            DropRefusals.AddSwitch(reasons, Switch, toolbox ? "backpack_toolbox_enabled" : "backpack_pockets_enabled",
                "Backpack " + track);
            int level = Math.Max(0, Storage.Read(target, toolbox ? Pockets.ToolboxTag : Pockets.PocketsTag));
            int[] progress = UpgradeProgress.Read(target,
                toolbox ? Pockets.ToolboxProgressTags : Pockets.PocketProgressTags);
            int[] costs = PocketRules.Recipe(id, level, toolbox);
            if (costs != null)
                for (int i = 0; i < costs.Length; i++)
                    progress[i] = StorageRules.Clamp(progress[i], 0, costs[i]);
            DescribeRecipe(track, costs, progress, PocketRules.Materials, index, reasons);
        }

        private static void DescribeRecipe(string track, int[] costs, int[] paid, string[] materials, int index,
            List<string> reasons)
        {
            if (costs == null)
                reasons.Add($"the maximum {track} upgrade is reached");
            else if (paid.Where((count, i) => count < 0 || count > costs[i]).Any())
                reasons.Add($"the saved {track} payment is invalid");
            else if (costs[index] == 0)
            {
                var needed = materials.Where((_, i) => costs[i] > Math.Max(0, paid[i])).Select(RefusalItemName);
                string names = string.Join(", ", needed);
                if (names.Length != 0)
                    reasons.Add($"the next {track} step needs {names}");
                else
                    reasons.Add($"the saved {track} step has no material left to pay");
            }
            else if (paid[index] >= costs[index])
                reasons.Add($"the {track} step already has enough of this material");
        }

        private static string RefusalItemName(string material) => material switch
        {
            "backpack_small" => "Backpack (Small)",
            "backpack_medium" => "Backpack (Basic)",
            "backpack_large" => "Backpack (Large)",
            "kids_backpack" => "Kid's Backpack",
            "kids_backpack_large" => "Kid's Backpack (Large)",
            OwnPacks.Medium => "Scavenger's Pack",
            OwnPacks.Large => "Hauler's Pack",
            _ => DropRefusals.ItemName(material)
        };
    }
}
