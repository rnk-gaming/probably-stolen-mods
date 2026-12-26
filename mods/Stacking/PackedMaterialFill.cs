using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Stacking
{
    internal static class PackedMaterialFill
    {
        [ThreadStatic] private static int depth;
        [ThreadStatic] private static List<(GameItem Pack, GameGridInventory Grid)> filled;

        internal static bool Enabled => PackedMaterials.Installed
            && (Runtime.Own || Runtime.Mode == StackMode.Economy && Bridge.PackedUsableInstalled);

        internal static int Begin()
        {
            if (!Enabled)
                return 0;
            depth++;
            // Zero is reserved for a prefix that did not enter. An inner call that
            // fails discards only the fills it recorded.
            return (filled?.Count ?? 0) + 1;
        }

        internal static void Enter(out int __state) => __state = Begin();

        internal static void CountSet(GameItem __0, int __1)
        {
            try
            {
                if (depth > 0 && __1 == 20 && __0.parentInventory is GameGridInventory grid)
                    (filled ??= new List<(GameItem, GameGridInventory)>()).Add((__0, grid));
            }
            catch (Exception error) { Bridge.Fault("following a filled compacted material", error); }
        }

        // Finish after the pack-change guard restores its outer state. TargetFrames also
        // uses this boundary, after Economy settles and before the next round of a repeat.
        [HarmonyPriority(Priority.Last)]
        internal static void Leave(int __state, Exception __exception)
        {
            if (__state == 0)
                return;
            depth--;
            if (filled == null)
                return;
            var candidates = filled;
            if (depth == 0)
                filled = null;
            try
            {
                if (__exception != null)
                    candidates.RemoveRange(__state - 1, candidates.Count - __state + 1);
                else if (depth == 0)
                    foreach (var (pack, grid) in candidates)
                        if (!Join(pack, grid))
                            break;
            }
            catch (Exception error) { Bridge.Fault("finishing a compacted material fill", error); }
        }

        private static bool Join(GameItem pack, GameGridInventory grid)
        {
            bool started = false;
            try
            {
                GameItem target = FindStack(pack, grid);
                if (target == null)
                    return true;
                int total = target.unitCount + 1;
                started = true;
                try
                {
                    RestGuard.ReturnToStack(target, pack, 1, reportFault: false);
                }
                catch (Exception error)
                {
                    try { FinishTransfer(pack, target, total); }
                    catch (Exception cleanup) { throw new AggregateException(error, cleanup); }
                    throw;
                }
                FinishTransfer(pack, target, total);
                return true;
            }
            catch (Exception error)
            {
                // The game already packed the piece. Throwing here would make a finished use look failed.
                string outcome = "The new full pack was left in place.";
                if (started)
                    outcome = pack.unitCount == 0 && pack.parentInventory != null
                        ? "An emptied item was left in the grid."
                        : "The join stopped after starting the transfer.";
                Bridge.Fault("joining a full compacted material", error, details: true, consequence: outcome);
                return false;
            }
        }

        private static void FinishTransfer(GameItem pack, GameItem target, int total)
        {
            // A setter can fail after its write. Destroy only the source of a
            // confirmed transfer, as for an emptied drag item.
            if (pack.unitCount != 0 || target.unitCount != total)
                return;
            pack.state.GetTag(PackedMaterials.CountTag).SetInt(0);
            pack.modifiedState?.GetTag(PackedMaterials.CountTag).SetInt(0);
            try
            {
                OneUnit.Destroy(pack);
            }
            catch (Exception error)
            {
                if (pack.parentInventory != null)
                {
                    try
                    {
                        // The game clamps the piece count to one and looks for owned packs when refilling.
                        pack.state.DisableTag(PackedMaterials.Tag);
                        pack.modifiedState?.DisableTag(PackedMaterials.Tag);
                        pack.state.DisableTag("IS_OWNED_TAG");
                        pack.modifiedState?.DisableTag("IS_OWNED_TAG");
                    }
                    catch (Exception cleanup) { throw new AggregateException(error, cleanup); }
                }
                throw;
            }
            Runtime.Redraw(target);
        }

        private static GameItem FindStack(GameItem pack, GameGridInventory grid)
        {
            if (!Enabled || (Runtime.Mode == StackMode.Economy && !Bridge.On()) || PackedMaterials.Changing(pack)
                || pack.unitCount != 1 || !InGrid(pack, grid))
                return null;
            GameItem tool = Bridge.Parent(grid);
            if (tool == null || !Bridge.Owned(tool) || !PackedMaterials.ToolHoldsPack(grid, tool, pack))
                return null;
            int limit = Rules.Limit(Bridge.Setting(PackedMaterials.Category), false, 0);
            foreach (GameItem item in grid.childItems)
                if (item != null && item != pack && item.unitCount > 0 && item.unitCount < limit
                    && item.identifier == pack.identifier && InGrid(item, grid) && PackedMaterials.Pair(pack, item)
                    && item.MayStack(pack) && InGrid(pack, grid) && InGrid(item, grid))
                    return item;
            return null;
        }

        private static bool InGrid(GameItem item, GameGridInventory grid) =>
            ReferenceEquals(item.parentInventory, grid) && !RestGuard.Gone(item);
    }
}
