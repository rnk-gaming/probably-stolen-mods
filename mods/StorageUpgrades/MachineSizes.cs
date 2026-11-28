using System.Collections.Generic;
using LocalMods;

namespace StorageUpgrades
{
    // Game storage accessors expose one or two grids; keep those transient reads on the stack.
    internal readonly struct MachineGrids
    {
        private readonly GameGridInventory first, second;
        internal readonly int Length;
        internal GameGridInventory this[int index] => index == 0 ? first : second;

        internal MachineGrids(GameGridInventory first)
        {
            this.first = first;
            second = null;
            Length = 1;
        }

        internal MachineGrids(GameGridInventory first, GameGridInventory second)
        {
            this.first = first;
            this.second = second;
            Length = 2;
        }

        // Enumeration is used only by the on-demand removal report.
        internal IEnumerable<GameGridInventory> Enumerate()
        {
            for (int i = 0; i < Length; i++)
                yield return this[i];
        }
    }

    internal readonly struct MachineSizes
    {
        private readonly StorageSize first, second;
        private readonly int[][] supplied;
        internal readonly int Length;
        internal StorageSize this[int index] => supplied != null
            ? new StorageSize(supplied[index][0], supplied[index][1]) : index == 0 ? first : second;

        internal MachineSizes(StorageSize first, StorageSize second, int length)
        {
            this.first = first;
            this.second = second;
            Length = length;
            supplied = null;
        }

        // Preserve arbitrary grid counts offered at the replaceable offline boundary.
        internal MachineSizes(int[][] sizes)
        {
            supplied = sizes;
            Length = sizes.Length;
            first = second = default;
        }

        internal int[][] ToArray()
        {
            var result = new int[Length][];
            for (int i = 0; i < Length; i++)
                result[i] = this[i].ToArray();
            return result;
        }
    }
}
