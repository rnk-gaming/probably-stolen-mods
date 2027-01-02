using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
        private static IEnumerable<string> MaterialsFor(Track track) => track.Tiers == null
            ? new[] { track.Material } : track.Tiers.Select(tier => tier.Material);

        private static class UpgradeMaterials
        {
            internal static readonly Dictionary<string, string[]> ByMachine = Machines.ToDictionary(
                pair => pair.Key, pair => pair.Value.SelectMany(MaterialsFor).Distinct()
                    .OrderByDescending(material => material.Length).ToArray(), StringComparer.Ordinal);
            internal static readonly HashSet<string> Ids = new(
                ByMachine.Values.SelectMany(materials => materials), StringComparer.Ordinal);
        }

        internal static string DropReasons(GameItem source, GameItem target)
        {
            if (!MachineUpgradesMod.Running || target?.identifier == null || source == target
                || !Machines.TryGetValue(target.identifier, out Track[] tracks))
                return null;
            string id = source.identifier;
            string packed = CompactedMaterial.Kind(source);
            string material = packed ?? id;
            string[] materials = UpgradeMaterials.ByMachine[target.identifier];
            if (Array.IndexOf(materials, material) >= 0)
                return DropRefusals.Join(DescribeDrop(source, target, tracks, material, false));
            if (UpgradeMaterials.Ids.Contains(id) || packed != null)
                return null;
            foreach (string candidate in materials)
            {
                if (DropRefusals.ContainsMaterial(id, candidate)
                    && DescribeDrop(source, target, tracks, candidate, true).Count == 0)
                    return DropRefusals.NearMiss(id, candidate, MaterialLabel(candidate));
            }
            return null;
        }

        private static List<string> DescribeDrop(GameItem source, GameItem target, Track[] tracks, string material,
            bool hypothetical)
        {
            var reasons = new List<string>();
            bool machineAvailable = IsUpgradeable(target);
            if (!machineAvailable && target.identifier != Ras)
                reasons.Add("upgrades for this machine are unavailable");
            if (GameMaster.current != null && GameMaster.current.InCombat())
                reasons.Add("upgrades are unavailable during combat");
            if (!hypothetical && !Owns(source, target))
                DescribeOwnership(source, target, reasons);
            if (hypothetical && !Storage.Owned(target))
                reasons.Add("the target is not owned");
            if (!hypothetical && (Material.Spent(source) || source.unitCount < 1))
                reasons.Add("the dropped item has no unused units");
            if (InIntegratedFarm(target))
                reasons.Add("the machine is inside an Integrated Farm");

            Track chosen = machineAvailable ? FindMaterialTrack(material, target) : null;
            if (chosen != null)
                DescribeTrack(source, target, chosen, hypothetical, reasons);
            else
                foreach (Track track in tracks)
                    if (MaterialsFor(track).Contains(material))
                        DescribeUnavailableTrack(target, track, material, reasons);
            return reasons;
        }

        private static void DescribeOwnership(GameItem source, GameItem target, List<string> reasons)
        {
            bool sourceOwned = Storage.Owned(source), targetOwned = Storage.Owned(target);
            if (!sourceOwned)
                reasons.Add("the dropped item is not owned");
            if (!targetOwned)
                reasons.Add("the target is not owned");
            if (sourceOwned && targetOwned)
                reasons.Add("the game does not recognise the pair as owned");
        }

        private static void DescribeUnavailableTrack(GameItem target, Track track, string material,
            List<string> reasons)
        {
            if (track.Effect == Effect.FilterWear)
            {
                TrackTier tier = track.NextTier(Level(target, track));
                string label = TextTable.Get(TextKeys.FilterWear);
                reasons.Add(!RasFilterPatch.Available ? TextTable.Get(TextKeys.FilterUnavailable, label)
                    : tier == null ? TextTable.Get(TextKeys.FilterHighest, label)
                    : TextTable.Get(TextKeys.FilterNeeds, MaterialName(tier.MaterialName)));
                return;
            }
            if (!track.Available)
                reasons.Add($"the {track.Effect} upgrade is unavailable");
            if (track.Tiers == null)
                return;
            TrackTier next = track.NextTier(Level(target, track));
            if (next == null)
                reasons.Add($"the {track.Effect} upgrade is at its highest step");
            else if (next.Material != material)
                reasons.Add($"the next step needs {MaterialLabel(next.Material)}");
        }

        private static void DescribeTrack(GameItem source, GameItem target, Track track, bool contained,
            List<string> reasons)
        {
            int level = Level(target, track);
            if (level >= track.Max)
                reasons.Add($"the {track.Effect} upgrade is at its highest step");
            else if (track.Effect == Effect.Storage && target.identifier == Recycler
                && !RecyclerCanAddRow(target, track, level + 1))
                reasons.Add("the Recycler's storage cannot add the next row");
            if (track.Effect == Effect.Capacity)
                DescribePrinter(target, reasons);
            if (track.Effect == Effect.ReinforcedBars)
            {
                if (!CageWear.Available)
                    reasons.Add("the Reinforced Bars upgrade is unavailable");
                if (!CageWear.Enabled())
                    reasons.Add(DropRefusals.Off("Animal Cage: Reinforced Bars"));
                if (!contained && Storage.Read(source, "CURRENT_USE_COUNT_INT") < 1)
                    reasons.Add("the Module Extractor (Basic) has no uses left");
            }
            if (contained || !RequiresEmptyDonor(track, target))
                return;
            if (HasModuleExpansion(source))
                reasons.Add(track.Effect == Effect.FilterWear ? TextTable.Get(TextKeys.FilterDonorExpansion)
                    : "the donor machine has a module bay expansion");
            if (HasGutterflowPress(source, track))
                reasons.Add(TextTable.Get(TextKeys.FilterPress));
            if (!DonorEmpty(source, track))
                reasons.Add(track.Effect == Effect.FilterWear
                    ? TextTable.Get(source.identifier == Ras ? TextKeys.FilterRasDonorContents
                        : TextKeys.FilterDonorContents, MaterialLabel(source.identifier))
                    : "the donor machine still contains items");
        }

        private static void DescribePrinter(GameItem target, List<string> reasons)
        {
            int steps = BottlePrinterCreatedPatch.NativeCount(target);
            if (steps < 9)
                reasons.Add($"the game's own Bottle Printer upgrade is at {steps} of 9");
            else if (BottlePrinterCreatedPatch.GameCanUpgrade?.Invoke(target) == true)
                reasons.Add("the game's own Bottle Printer upgrade is still available");
            if (PrinterStep(target) >= PrinterLimit)
                reasons.Add("the Bottle Printer is at its highest step");
        }

        private static string MaterialLabel(string id)
        {
            return id switch
            {
                "energy_credit" => "Energy Cell",
                "energy_credit_ext" => "Energy Cell (Mk. II)",
                "energy_credit_breeder" => "Self Charging Energy Cell",
                "powerblock" => "PowerBloc",
                "wine_rack" => "AgeWell",
                "advanced_flux_agent" => "Flux Smelting Agent (Advanced)",
                "common_chemical" => "Chemical Supplies (Common)",
                "gun_part" => "Gun Parts",
                "module_extractor" => "Module Extractor (Basic)",
                WaterPurifier => MaterialName("item_water_purifier_name"),
                Ras => MaterialName("item_ras_name"),
                _ => DropRefusals.ItemName(id)
            };
        }
    }
}
