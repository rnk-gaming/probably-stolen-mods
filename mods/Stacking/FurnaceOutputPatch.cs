using System;
using System.Collections.Generic;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Run after the automation's normal-priority postfix. Machine Upgrades may
    // call this wrapper once per batch or run all its batches inside it.
    [HarmonyPatch(typeof(MachineFurnace), nameof(MachineFurnace.Furnace), new Type[0])]
    [HarmonyPriority(Priority.Last)]
    internal static class FurnaceOutputPatch
    {
        [ThreadStatic] private static Cycle current;

        private sealed class Cycle
        {
            internal Cycle Outer;
            internal GameInventory Output;
            internal List<(GameItem Ingot, GameItem Target)> Offers;
        }

        private static bool Prepare()
        {
            try
            {
                var callback = typeof(GameItem).GetProperty(nameof(GameItem.onCycleEndSlotItemFunc));
                var action = typeof(Action<GameItem, GameInventory, SlotMarker>);
                if (MemberShape.DeclaredMethod(typeof(MachineFurnace).GetMethod("Furnace", Type.EmptyTypes),
                        typeof(MachineFurnace), "Furnace", true, typeof(GameItem))
                    && MemberShape.Property(callback, action, false, true, true)
                    && MemberShape.Method(callback.GetSetMethod(), typeof(void), false, true, action)
                    && MemberShape.DeclaredMethod(typeof(MachineHelper).GetMethod("GetSlot",
                        new[] { typeof(GameItem), typeof(int) }), typeof(MachineHelper), "GetSlot", true,
                        typeof(GameInventory), typeof(GameItem), typeof(int)))
                    return true;
                Bridge.Reject("furnace shape", "the Furnace factory, cycle or output lookup has changed.");
            }
            catch (Exception error) { Bridge.Fault("checking the Furnace cycle", error); }
            return false;
        }

        private static void Postfix(GameItem __result)
        {
            try
            {
                var original = __result?.onCycleEndSlotItemFunc;
                if (original != null)
                    __result.onCycleEndSlotItemFunc = (item, inventory, slot) =>
                        Run(item ?? __result, original, item, inventory, slot);
            }
            catch (Exception error) { Bridge.Fault("wrapping the Furnace cycle", error); }
        }

        private static void Run(GameItem furnace, Action<GameItem, GameInventory, SlotMarker> original,
            GameItem item, GameInventory inventory, SlotMarker slot)
        {
            Cycle outer = current, cycle = null;
            try
            {
                if ((EngineRules.On || (Runtime.Mode == StackMode.Economy && Bridge.On()))
                    && MachineHelper.GetSlot(furnace, 3) is GameInventory output)
                    cycle = new Cycle { Outer = outer, Output = output };
            }
            catch (Exception error) { Bridge.Fault("finding the Furnace output", error); }

            // Once the callback starts it can move goods. Never retry it, even on a partial move.
            current = cycle ?? outer;
            try
            { original(item, inventory, slot); }
            finally { current = outer; }

            if (cycle?.Offers == null)
                return;
            HashSet<GameItem> failed = null;
            foreach (var (ingot, target) in cycle.Offers)
            {
                if (failed?.Contains(ingot) == true)
                    continue;
                try
                {
                    if (ingot.parentInventory != cycle.Output)
                        SortMerge.MergeMoved(ingot, target);
                }
                catch (Exception error)
                {
                    // A grid may have offered several stacks for the same ingot. Never retry a failed transfer.
                    (failed ??= new HashSet<GameItem>()).Add(ingot);
                    Bridge.Fault("stacking Furnace output", error, true);
                }
            }
        }

        // The grid asks the moving item first. Defer that offer so its search reaches a free cell.
        internal static bool Defer(GameItem item, GameItem other)
        {
            if (current == null || item?.identifier != "metal_ingot")
                return false;
            for (Cycle cycle = current; cycle != null; cycle = cycle.Outer)
            {
                if (item.parentInventory != cycle.Output)
                    continue;
                if (SortMerge.Installed && other?.parentInventory is GameGridInventory grid
                    && grid != cycle.Output && other.identifier == item.identifier)
                    (cycle.Offers ??= new List<(GameItem, GameItem)>()).Add((item, other));
                return true;
            }
            return false;
        }
    }
}
