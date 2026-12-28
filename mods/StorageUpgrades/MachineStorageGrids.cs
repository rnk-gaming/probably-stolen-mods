using System;
using System.Collections.Generic;
using LocalMods;

namespace StorageUpgrades
{
    internal static partial class MachineStorage
    {
        // Unity boundaries are substituted by the offline harness.
        private static readonly Func<GameItem, int[][]> GameSizes = GridSizes;
        internal static Func<GameItem, int[][]> Sizes = GameSizes;
        internal static Action<GameItem, int[][]> Resize = ResizeGrids;
        internal static Func<GameItem, IEnumerable<GameGridInventory>> Inventories = item => Grids(item).Enumerate();

        private static MachineGrids Grids(GameItem item)
        {
            // The window also contains module, water and power grids; use only named storage accessors.
            return item.identifier switch
            {
                "fridge" => new MachineGrids(MachineFridge.GetChillZone(item), MachineFridge.GetFreezeZone(item)),
                "wine_rack" => new MachineGrids(MachineHelper.GetBodyStorage(item, 2) as GameGridInventory),
                "ras" => new MachineGrids(MachineRAS.GetTankGrid(item)),
                "animal_cage" => new MachineGrids(AnimalCage.GetCageInventory(item)),
                // Reuse the game's first-grid lookup; resize that grid in place for its packing routines.
                "scrap_compactor" or "parts_organizer" or "wire_spooler" =>
                    new MachineGrids(CompactorStoragePatch.Grid(item)),
                _ => default
            };
        }

        private static int[][] GridSizes(GameItem item)
        {
            if (item.contentWindow == null)
                return null;
            MachineGrids grids = Grids(item);
            var sizes = new int[grids.Length][];
            for (int i = 0; i < grids.Length; i++)
            {
                if (grids[i] == null)
                    return null;
                sizes[i] = new[] { grids[i].inventoryShape.width, grids[i].inventoryShape.height };
            }
            return sizes;
        }

        private static void ResizeGrids(GameItem item, int[][] sizes)
        {
            MachineGrids grids = Grids(item);
            if (item.contentWindow == null || grids.Length != sizes.Length)
                throw new InvalidOperationException("Missing machine storage");
            // Validate every zone first. Other mods' larger sizes always survive.
            for (int i = 0; i < grids.Length; i++)
                if (grids[i] == null || grids[i].inventoryShape == null)
                    throw new InvalidOperationException("Missing machine grid");
            for (int i = 0; i < grids.Length; i++)
            {
                int width = Math.Max(grids[i].inventoryShape.width, sizes[i][0]);
                int height = Math.Max(grids[i].inventoryShape.height, sizes[i][1]);
                if (width != grids[i].inventoryShape.width || height != grids[i].inventoryShape.height)
                    grids[i].SetShape(width, height);
            }
            item.contentWindow.Validate();
        }

        private static MachineSizes Current(GameItem item, int[][] basis, bool tolerateInvalid = false)
        {
            // Preserve replaceable array boundaries for tests and transaction snapshots.
            // Normal targeting and tooltips read live grid dimensions into values, so a
            // resize or replaced storage panel is visible without retaining stale grids.
            if (Sizes == GameSizes)
                return CurrentGameSizes(item, basis, tolerateInvalid);
            int[][] sizes = Sizes(item);
            if (sizes == null || sizes.Length == 0)
                return default;
            if (sizes.Length != basis.Length)
            {
                if (tolerateInvalid)
                    return default;
                throw new InvalidOperationException("Machine grid count differs");
            }
            foreach (int[] size in sizes)
                if (!StorageSize.Valid(size))
                {
                    if (tolerateInvalid)
                        return default;
                    throw new InvalidOperationException("Invalid machine grid shape");
                }
            return new MachineSizes(sizes);
        }

        private static MachineSizes CurrentGameSizes(GameItem item, int[][] basis, bool tolerateInvalid)
        {
            if (item.contentWindow == null)
                return default;
            MachineGrids grids = Grids(item);
            if (grids.Length == 0)
                return default;
            if (grids[0] == null)
                return default;
            StorageSize first = ReadSize(grids[0]);
            StorageSize second = default;
            if (grids.Length == 2)
            {
                if (grids[1] == null)
                    return default;
                second = ReadSize(grids[1]);
            }
            if (grids.Length != basis.Length)
            {
                if (tolerateInvalid)
                    return default;
                throw new InvalidOperationException("Machine grid count differs");
            }
            if (!first.Exists || (grids.Length == 2 && !second.Exists))
            {
                if (tolerateInvalid)
                    return default;
                throw new InvalidOperationException("Invalid machine grid shape");
            }
            return new MachineSizes(first, second, grids.Length);
        }

        private static StorageSize ReadSize(GameGridInventory grid)
            => new StorageSize(grid.inventoryShape.width, grid.inventoryShape.height);

        private static StorageSize TargetSize(int[] basis, StorageSize current, StorageSize extra)
            => new StorageSize(Math.Max(current.Width, basis[0] + extra.Width),
                Math.Max(current.Height, basis[1] + extra.Height));

        private static int[][] Targets(int[][] basis, MachineSizes current, StorageSize extra)
        {
            var sizes = new int[basis.Length][];
            for (int i = 0; i < basis.Length; i++)
                sizes[i] = TargetSize(basis[i], current[i], extra).ToArray();
            return sizes;
        }

        private static MachineSizes TargetDimensions(int[][] basis, MachineSizes current, StorageSize extra)
        {
            if (basis.Length > 2)
                return new MachineSizes(Targets(basis, current, extra));
            return new MachineSizes(TargetSize(basis[0], current[0], extra),
                basis.Length == 2 ? TargetSize(basis[1], current[1], extra) : default, basis.Length);
        }
    }
}
