using System;
using System.Collections.Generic;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class MachineStorage
    {
        internal const string FridgeStepsTag = "FRIDGE_STORAGE_UPGRADE_COUNT_TAG";
        internal const string TankColumnsTag = "RAS_WIDTH_UPGRADE_COUNT_TAG";
        internal const string TankRowsTag = "RAS_HEIGHT_UPGRADE_COUNT_TAG";
        internal const string CageRowsTag = "CAGE_SIZE_TAG";

        private static readonly Dictionary<string, (string Tag, int Required, string Label)[]> GameSteps = new()
        {
            { "fridge", new[] { (FridgeStepsTag, 7, "the game's own storage upgrade") } },
            { "ras", new[] { (TankColumnsTag, 4, "the game's own width upgrade"),
                (TankRowsTag, 4, "the game's own height upgrade") } },
            { "animal_cage", new[] { (CageRowsTag, 8, "the game's own storage upgrade") } }
        };

        // Each row is the game's final width/height followed by our largest width/height.
        // Only the first grid chooses the next axis; the fridge shares its extras.
        internal static readonly Dictionary<string, int[][]> Machines = new Dictionary<string, int[][]>
        {
            { "fridge", new[] { new[] { 5, 9, 9, 13 }, new[] { 3, 9, 7, 13 } } },
            { "wine_rack", new[] { new[] { 6, 4, 12, 16 } } },
            { "ras", new[] { new[] { 12, 8, 24, 16 } } },
            { "animal_cage", new[] { new[] { 10, 8, 24, 16 } } },
            { "scrap_compactor", new[] { new[] { 6, 3, 6, 12 } } },
            { "parts_organizer", new[] { new[] { 6, 3, 6, 12 } } },
            { "wire_spooler", new[] { new[] { 6, 3, 6, 12 } } }
        };

        private static bool Water(string id) => id == "ras_water_tank";
        internal static bool Supported(string id) => id != null && (Water(id) || Machines.ContainsKey(id));

        internal static bool Tagged(GameItem item) => item != null && Supported(item.identifier)
            && (Storage.Read(item, Storage.ColumnsTag) > 0 || Storage.Read(item, Storage.RowsTag) > 0
                || Storage.Read(item, WaterTag) > 0);
        internal static bool Pair(GameItem source, GameItem target) => source != null && target != null
            && source != target
            && source.identifier == "metal_ingot" && Supported(target.identifier)
            && (!CompactorStoragePatch.Tool(target.identifier) || CompactorStoragePatch.Ready);

        internal static bool Complete(GameItem item)
        {
            string id = item.identifier;
            if (id == null)
                return false;
            if (!GameSteps.TryGetValue(id, out var requirements))
                return Supported(id);
            foreach (var step in requirements)
                if (Storage.Read(item, step.Tag) < step.Required)
                    return false;
            return true;
        }

        internal static bool On(string id) => Storage.Switch("storage_enabled")
            && Storage.Switch(CompactorStoragePatch.Tool(id) ? "compactor_storage_enabled" : "machine_storage_enabled");

        private static StorageSize Extras(GameItem item, int[][] basis, MachineSizes current)
        {
            // Saved extras can exceed today's limit; only newly adopted dimensions are clamped.
            int columns = StorageRules.Clamp(Storage.Read(item, Storage.ColumnsTag),
                0, StorageRules.Sane - basis[0][0]);
            int rows = StorageRules.Clamp(Storage.Read(item, Storage.RowsTag), 0, StorageRules.Sane - basis[0][1]);
            for (int i = 0; i < basis.Length; i++)
            {
                columns = Math.Max(columns,
                    StorageRules.Clamp(current[i].Width - basis[i][0], 0, basis[i][2] - basis[i][0]));
                rows = Math.Max(rows,
                    StorageRules.Clamp(current[i].Height - basis[i][1], 0, basis[i][3] - basis[i][1]));
            }
            return new StorageSize(columns, rows);
        }

        // Only vanilla-complete machines interpret dimensions as extras beyond the game's end size.
        // Adoption is independent of settings and ownership.
        private static StorageSize Adopt(GameItem item, int[][] basis, MachineSizes current)
        {
            StorageSize extra = Extras(item, basis, current);
            if (extra.Width > Storage.Read(item, Storage.ColumnsTag))
                Storage.Write(item, Storage.ColumnsTag, extra.Width);
            if (extra.Height > Storage.Read(item, Storage.RowsTag))
                Storage.Write(item, Storage.RowsTag, extra.Height);
            return extra;
        }

        private struct Plan
        {
            internal bool Ready;
            internal StorageSize Extra;
            internal MachineSizes Sizes;
            internal int WaterLevel, Capacity;
        }

        private static Plan Prepare(GameItem source, GameItem target)
        {
            if (!Pair(source, target) || !On(target.identifier) || Storage.InCombat()
                || !Storage.Owned(source) || !Storage.Owned(target) || !Complete(target))
                return default;
            if (Water(target.identifier))
            {
                int capacity = WaterCapacity(target), level = WaterLevel(target, capacity);
                if (level >= WaterLimit)
                    return default;
                return new Plan { Ready = true, WaterLevel = level + 1, Capacity = WaterTarget(capacity, level + 1) };
            }
            int[][] basis = Machines[target.identifier];
            MachineSizes current = Current(target, basis);
            if (current.Length == 0)
                return default;
            StorageSize extra = Extras(target, basis, current);
            StorageSize achieved = TargetSize(basis[0], current[0], extra);
            StorageSize next = StorageRules.NextBayDimensions(
                basis[0][0], basis[0][1], basis[0][2], basis[0][3], achieved);
            if (!next.Exists)
                return default;
            extra = new StorageSize(
                Math.Max(extra.Width, StorageRules.Clamp(next.Width - basis[0][0], 0, basis[0][2] - basis[0][0])),
                Math.Max(extra.Height, StorageRules.Clamp(next.Height - basis[0][1], 0, basis[0][3] - basis[0][1])));
            return new Plan { Ready = true, Extra = extra, Sizes = TargetDimensions(basis, current, extra) };
        }

        internal static bool CanApply(GameItem source, GameItem target)
        {
            try
            { return Prepare(source, target).Ready; }
            catch (Exception error)
            {
                Storage.Fault("machine storage targeting", error);
                return false;
            }
        }

        internal static bool Verdict(GameItem source, GameItem target, bool original)
            => original || CanApply(source, target);

        internal static bool Apply(GameItem source, GameItem target)
        {
            try
            {
                Plan plan = Prepare(source, target);
                if (!plan.Ready)
                    return false;
                if (Water(target.identifier))
                    ApplyWater(source, target, plan);
                else
                {
                    CommitGrids(target, plan);
                    UseMaterial(source);
                }
                return true;
            }
            catch (Exception error)
            {
                Storage.Fault("machine storage upgrade", error);
                return false;
            }
        }

        private static void CommitGrids(GameItem target, Plan plan)
        {
            int[][] sizes = plan.Sizes.ToArray();
            int oldColumns = Storage.Read(target, Storage.ColumnsTag), oldRows = Storage.Read(target, Storage.RowsTag);
            int[][] gridsBefore = Array.ConvertAll(Sizes(target), page => (int[])page.Clone());
            try
            {
                Storage.Write(target, Storage.ColumnsTag, plan.Extra.Width);
                Storage.Write(target, Storage.RowsTag, plan.Extra.Height);
                Resize(target, sizes);
                MachineSizes actual = Current(target, Machines[target.identifier]);
                if (actual.Length == 0)
                    throw new InvalidOperationException("Machine grids disappeared after resize");
                for (int i = 0; i < actual.Length; i++)
                    if (actual[i].Width < sizes[i][0] || actual[i].Height < sizes[i][1])
                        throw new InvalidOperationException("Machine grid did not grow");
            }
            catch (Exception error)
            {
                bool grew = false;
                try
                { grew = Material.Grew(gridsBefore, Sizes(target)); }
                catch (Exception checkError) { Storage.Fault("checking grown machine storage", checkError); }
                if (grew)
                    Storage.Fault("validating grown machine storage", error);
                else
                {
                    // No zone grew, so the saved step can be rolled back.
                    Storage.Guard("putting machine columns back",
                        () => Storage.Write(target, Storage.ColumnsTag, oldColumns));
                    Storage.Guard("putting machine rows back", () => Storage.Write(target, Storage.RowsTag, oldRows));
                    throw;
                }
            }
        }

        private static void UseMaterial(GameItem source)
        {
            try
            { Material.UseOne(source); }
            catch (Exception error) { Storage.Fault("using machine storage material", error); }
        }

        internal static bool Restore(GameItem item)
        {
            try
            {
                if (item == null || !Supported(item.identifier) || !Complete(item))
                    return false;
                if (Water(item.identifier))
                {
                    int capacity = WaterCapacity(item);
                    int target = WaterTarget(capacity, AdoptWater(item, capacity));
                    if (target > capacity)
                    {
                        SetWaterCapacity(item, target);
                        return true;
                    }
                    return false;
                }
                int[][] basis = Machines[item.identifier];
                MachineSizes current = Current(item, basis);
                if (current.Length == 0)
                    return false;
                StorageSize extra = Adopt(item, basis, current);
                int[][] targets = Targets(basis, current, extra);
                for (int i = 0; i < current.Length; i++)
                    if (targets[i][0] != current[i].Width || targets[i][1] != current[i].Height)
                    {
                        Resize(item, targets);
                        return true;
                    }
                return false;
            }
            catch (Exception error)
            {
                Storage.Fault("restoring machine containers", error);
                return false;
            }
        }

        internal static void Attach(GameItem item, string identifier)
        {
            try
            {
                if (item != null && Supported(identifier))
                {
                    item.onLoaded -= RestoreLoaded;
                    item.onLoaded += RestoreLoaded;
                }
            }
            catch (Exception error) { Storage.Fault("preparing machine containers", error); }
        }

        private static void RestoreLoaded(GameItem item) => Restore(item);
    }
}
