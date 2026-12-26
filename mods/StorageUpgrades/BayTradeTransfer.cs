using System;
using System.Linq;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class BayTrade
    {
        internal static Func<GameItem, string, bool> HasTag = (item, key) => item.IsTag(key);
        internal static Action<GameItem, string> ClearTag = (item, key) => item.ModifyTag(key, tag => tag.Disable());
        internal static Action<GameItem, int[][]> PutSizesBack = RestoreSizes;

        private static void Transfer(GameItem item, State state)
        {
            string[] keys = Storage.BayKeys;
            int[] basis = StorageRules.Bays["smuggler_bay_mod"];
            int[] gains =
            {
                Math.Min(state.Columns,
                    StorageRules.Clamp(Storage.Setting("smuggler_bay_mod_columns", basis[2]),
                        basis[0], basis[2]) - basis[0]),
                Math.Min(state.Rows,
                    StorageRules.Clamp(Storage.Setting("smuggler_bay_mod_rows", basis[3]),
                        basis[1], basis[3]) - basis[1])
            };
            if (gains[0] <= 0 && gains[1] <= 0)
                return;
            int[][] sizes = Storage.Sizes(item);
            if (sizes == null || sizes.Length == 0 || sizes.Any(size => !StorageSize.Valid(size)))
                throw new InvalidOperationException("Missing reward grid");
            sizes = sizes.Select(size => (int[])size.Clone()).ToArray();
            bool[] had = keys.Select(key => HasTag(item, key)).ToArray();
            int[] before = keys.Select(key => Storage.Read(item, key)).ToArray();
            try
            {
                for (int i = 0; i < keys.Length; i++)
                    Storage.Write(item, keys[i], gains[i]);
                Storage.RestoreChecked(item);
            }
            catch (Exception error)
            {
                RollBackReward(item, keys, had, before, sizes);
                Storage.FaultWithStack("sizing bay trade reward", error);
            }
        }

        private static void RollBackReward(GameItem item, string[] keys, bool[] had, int[] before, int[][] sizes)
        {
            // The reward is empty, so its original grid is safe to restore. Each rollback
            // is independent; disabled tags retain their int, which save restoration reads.
            for (int i = 0; i < keys.Length; i++)
            {
                try
                { Storage.Write(item, keys[i], before[i]); }
                catch (Exception rollback) { Storage.Fault("bay trade", rollback); }
                if (!had[i])
                {
                    try
                    { ClearTag(item, keys[i]); }
                    catch (Exception rollback) { Storage.Fault("bay trade", rollback); }
                }
            }
            try
            { PutSizesBack(item, sizes); }
            catch (Exception rollback) { Storage.FaultWithStack("restoring bay trade reward grids", rollback); }
        }

        private static void RestoreSizes(GameItem item, int[][] sizes)
        {
            var grids = Storage.OwnGrids(item.contentWindow);
            if (grids.Count != sizes.Length)
                throw new InvalidOperationException("Reward pages changed during sizing");
            for (int i = 0; i < grids.Count; i++)
                if (grids[i].inventoryShape.width != sizes[i][0] || grids[i].inventoryShape.height != sizes[i][1])
                    grids[i].SetShape(sizes[i][0], sizes[i][1]);
            item.contentWindow.Validate();
        }
    }
}
