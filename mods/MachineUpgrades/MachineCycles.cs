using System;
using LocalMods;

namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
        [ThreadStatic] private static (GameItem Furnace, bool Produced) activeBatch;

        // A Furnace runs one batch per night or Turbo Booster use. Repeat the original
        // cycle while it produces or changes the input; the game itself handles overflow.
        internal static void RunBatches(GameItem furnace, Action<GameItem, GameInventory, SlotMarker> original,
            GameItem item, GameInventory parentInventory, SlotMarker slot)
        {
            if (original == null)
                return;
            if (!MachineUpgradesMod.Running)
            {
                original(item, parentInventory, slot);
                return;
            }
            int batches;
            try
            {
                batches = 1 + Level(furnace, Effect.Batches);
            }
            catch (Exception error)
            {
                Storage.Fault("reading furnace level", error);
                original(item, parentInventory, slot);
                return;
            }
            for (int i = 0; i < batches; i++)
            {
                (int, long) before;
                try
                {
                    before = InputState(furnace);
                }
                catch (Exception error)
                {
                    Storage.Fault("reading furnace input", error);
                    if (i == 0)
                        original(item, parentInventory, slot);
                    return;
                }
                bool produced = RunBatch(furnace, original, item, parentInventory, slot);
                try
                {
                    if (!produced && InputState(furnace) == before)
                        break;
                }
                catch (Exception error)
                {
                    Storage.Fault("reading furnace input", error);
                    return;
                }
            }
        }

        private static bool RunBatch(GameItem furnace, Action<GameItem, GameInventory, SlotMarker> original,
            GameItem item, GameInventory parentInventory, SlotMarker slot)
        {
            var previous = activeBatch;
            activeBatch = (furnace, false);
            try
            {
                original(item, parentInventory, slot);
                return activeBatch.Produced;
            }
            finally
            {
                activeBatch = previous;
            }
        }

        internal static void RecordProduction(GameItem machine)
        {
            if (machine is not null && ReferenceEquals(activeBatch.Furnace, machine))
                activeBatch.Produced = true;
        }

        // Loose inputs disappear; Ironfruit lowers unitCount and compacted inputs
        // lower only their internal count. All three can show batch progress.
        private static (int, long) InputState(GameItem furnace)
        {
            if (!(MachineHelper.GetBodyStorage(furnace, 2) is GameInventory input))
                return (0, 0);
            long units = 0;
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(input))
                units += Math.Max(0, child.unitCount) + (long)CompactedMaterial.ContainedUnits(child);
            return (input.childItems.Count, units);
        }

        // The first card fills the slot as usual. Extras use the game's overflow path:
        // connected hopper, back room, main storage, showcase and counter.
        internal static void AddExtraOutput(GameItem desequencer, GameSlotInventory outputSlot)
        {
            int extra = Level(desequencer, Effect.Output);
            if (extra <= 0 || outputSlot == null)
                return;
            string id = desequencer.GetTagReadonly("DESEQUENCER_TARGET_ID_TAG").GetString();
            if (string.IsNullOrEmpty(id))
                return;
            for (int i = 0; i < extra; i++)
                GraphUtils.EmporiumTryAdd(outputSlot, DirectoryMaster.Item(id));
        }

        internal static void AttachBatches(GameItem furnace)
        {
            if (furnace == null)
                return;
            Action<GameItem, GameInventory, SlotMarker> original = furnace.onCycleEndSlotItemFunc;
            furnace.onCycleEndSlotItemFunc = (item, inv, slot) =>
                RunBatches(item ?? furnace, original, item, inv, slot);
        }
    }
}
