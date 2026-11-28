using System;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class MachineStorage
    {
        internal const string WaterTag = "MACHINE_UPGRADES_WATER_INT";
        private const int WaterBase = 12000000, WaterStep = 6000000, WaterLimit = 6;
        internal static Func<GameItem, int> WaterCapacity =
            item => item.GetTagReadonly("LIQUID_CONTAINER_CAPACITY").GetInt();
        internal static Action<GameItem, int> SetWaterCapacity = (item, value) =>
        {
            item.ModifyTag("LIQUID_CONTAINER_CAPACITY", state => state.SetInt(value));
            item.ValidateShapeState();
        };

        private static int WaterLevel(GameItem item, int current)
        {
            int saved = StorageRules.Clamp(Storage.Read(item, WaterTag), 0, WaterLimit);
            int adopted = (int)Math.Min(WaterLimit, Math.Max(0L, (long)current - WaterBase) / WaterStep);
            return Math.Max(saved, adopted);
        }

        private static int AdoptWater(GameItem item, int current)
        {
            int level = WaterLevel(item, current);
            if (level > Storage.Read(item, WaterTag))
                Storage.Write(item, WaterTag, level);
            return level;
        }

        private static int WaterTarget(int current, int level) => Math.Max(current, WaterBase + WaterStep * level);

        private static void ApplyWater(GameItem source, GameItem target, Plan plan)
        {
            int oldLevel = Storage.Read(target, WaterTag), oldCapacity = WaterCapacity(target);
            bool capacityAttempted = false;
            try
            {
                Storage.Write(target, WaterTag, plan.WaterLevel);
                capacityAttempted = true;
                SetWaterCapacity(target, Math.Max(oldCapacity, plan.Capacity));
                if (WaterCapacity(target) < Math.Max(oldCapacity, plan.Capacity))
                    throw new InvalidOperationException("Water tank capacity did not grow");
            }
            catch (Exception error)
            {
                if (WaterCapacity(target) >= plan.Capacity)
                    Storage.Fault("validating grown water capacity", error);
                else
                {
                    if (capacityAttempted)
                        Storage.Guard("putting water capacity back", () => SetWaterCapacity(target, oldCapacity));
                    Storage.Guard("putting water level back", () => Storage.Write(target, WaterTag, oldLevel));
                    throw;
                }
            }
            UseMaterial(source);
        }
    }
}
