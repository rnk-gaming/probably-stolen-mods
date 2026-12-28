using System.Collections.Generic;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class MachineStorage
    {
        internal static void DescribeStorage(GameItem target, List<string> reasons)
        {
            string id = target.identifier;
            bool tool = CompactorStoragePatch.Tool(id);
            DropRefusals.AddSwitch(reasons, Storage.Switch,
                tool ? "compactor_storage_enabled" : "machine_storage_enabled",
                tool ? "Scrap Compactor, Parts Organizer and Wire Spooler storage upgrades"
                    : "Machine storage upgrades");
            if (tool && !CompactorStoragePatch.Ready)
            {
                reasons.Add("this tool's storage upgrades are unavailable");
                return;
            }
            DescribeGameSteps(target, reasons);
            if (Water(id))
            {
                if (WaterLevel(target, WaterCapacity(target)) >= WaterLimit)
                    reasons.Add("the largest size is reached");
                return;
            }
            int[][] basis = Machines[id];
            MachineSizes current = Current(target, basis, tolerateInvalid: true);
            if (current.Length == 0)
                reasons.Add("the target's storage could not be read");
            else
            {
                StorageSize achieved = TargetSize(basis[0], current[0], Extras(target, basis, current));
                if (!StorageRules.NextBayDimensions(
                    basis[0][0], basis[0][1], basis[0][2], basis[0][3], achieved).Exists)
                    reasons.Add("the largest size is reached");
            }
        }

        private static void DescribeGameSteps(GameItem target, List<string> reasons)
        {
            if (!GameSteps.TryGetValue(target.identifier, out var requirements))
                return;
            foreach (var step in requirements)
            {
                int steps = Storage.Read(target, step.Tag);
                if (steps < step.Required)
                    reasons.Add($"{step.Label} is at {steps} of {step.Required}");
            }
        }
    }
}
