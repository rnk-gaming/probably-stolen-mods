using System;
using System.Collections.Generic;
using System.Linq;
using StorageUpgrades;

namespace LocalMods
{
    internal static partial class Storage
    {
        internal static string DropReasons(GameItem source, GameItem target)
        {
            if (!StorageUpgradesMod.Running || source == target || target == null)
                return null;
            string targetId = target.identifier;
            bool machine = MachineStorage.Supported(targetId);
            if (!machine && !Supported(targetId))
                return null;
            bool bay = StorageRules.Bays.TryGetValue(targetId, out int[] basis);
            string material = machine || bay ? "metal_ingot" : targetId;
            string name = DropName(material);
            bool exact = source.identifier == material;
            string near = exact ? null : DropRefusals.NearMiss(source.identifier, material, name);
            if (!exact && (near == null || IsStorageMaterial(source.identifier)))
                return null;

            var reasons = new List<string>();
            DropRefusals.AddSwitch(reasons, Switch, "storage_enabled", "Storage upgrades");
            if (InCombat())
                reasons.Add("upgrades are unavailable during combat");
            if (!Owned(target))
                reasons.Add("the target is not owned");
            if (exact && !Owned(source))
                reasons.Add($"the dropped {name} is not owned");
            if (exact && (Material.Spent(source) || source.unitCount < 1))
                reasons.Add("the dropped item has no unused units");
            if (machine)
                MachineStorage.DescribeStorage(target, reasons);
            else
                DescribeStorage(source, target, bay, basis, exact, reasons);
            return exact ? DropRefusals.Join(reasons) : reasons.Count == 0 ? near : null;
        }

        private static bool IsStorageMaterial(string id) => id == "metal_ingot" || id == "beerCase" || IsCrate(id);

        private static string DropName(string id) => id switch
        {
            "metal_ingot" => "Metal Ingot",
            "beerCase" => "Red Imp Beer Case",
            "eng_box" => "Engineering Foundry Supply Crate",
            "med_box" => "Medical Bay Supply Crate",
            "sec_box" => "Security Supply Crate",
            "service_box" => "Service Supply Crate",
            "evidence_box" => "Evidence Box",
            _ => id
        };

        private static void DescribeStorage(GameItem source, GameItem target, bool bay, int[] basis,
            bool exact, List<string> reasons)
        {
            int[][] pages = Sizes(target);
            bool readable = pages != null && pages.Length != 0 && pages.All(StorageSize.Valid);
            if (!readable)
                reasons.Add("the target's storage could not be read");
            if (bay)
            {
                if (readable && !NextBay(target, basis, BaySize(target, basis, Current(pages))).Exists)
                    reasons.Add("the largest size set for this bay is reached");
                return;
            }
            bool beer = target.identifier == "beerCase";
            DropRefusals.AddSwitch(reasons, Switch, beer ? "beer_case_enabled" : "crates_enabled",
                beer ? "Red Imp Beer Case upgrades" : "Crate upgrades");
            if (Locked(target))
                reasons.Add("the target is locked");
            if (exact)
                DescribeDonor(source, reasons);
            int donor = exact ? Multiplier(source) : 1;
            int current = Multiplier(target);
            int sum = StorageRules.Sum(current, donor, Setting("crate_limit", 6));
            if (current == 0 || donor == 0)
                reasons.Add("a container's saved size is invalid");
            else if (sum == 0)
                reasons.Add("joining these containers would exceed the largest combined size");
            else if (readable && !JoinedSize(target.identifier, Basis(target, Current(pages)), sum).Exists)
                reasons.Add("the combined storage size is unavailable");
        }

        private static void DescribeDonor(GameItem source, List<string> reasons)
        {
            if (source.unitCount > 1)
                DropRefusals.AddSwitch(reasons, Switch, "stack_steps", "Several upgrade steps per dropped stack");
            if (Locked(source))
                reasons.Add("the dropped container is locked");
            if (!Empty(source))
                reasons.Add("the dropped container is not empty");
        }
    }
}
