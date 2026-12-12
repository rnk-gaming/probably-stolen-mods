using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
        internal const string BasePowerTag = "MACHINE_UPGRADES_BASE_POWER_INT";
        internal const int MaxRows = 12;
        private static readonly Action<GameItem> RestoreStorage = ApplyStorage;
        private static readonly Action<GameItem> Loaded = OnMachineLoaded;
        private static readonly ConditionalWeakTable<GameItem, object> attached =
            new ConditionalWeakTable<GameItem, object>();
        private static readonly object attachment = new object();

        // Body storage index, width and base height from the game's machine factories.
        private static readonly Dictionary<string, int[][]> Grids = new Dictionary<string, int[][]>
        {
            { Furnace, new[] { new[] { 2, 9, 6 }, new[] { 3, 9, 6 } } },
            { Printer, new[] { new[] { 2, 9, 6 }, new[] { 4, 9, 5 } } },
            { Recycler, new[] { new[] { 2, 7, 5 }, new[] { 3, 7, 5 } } },
            { Deconstructor, new[] { new[] { 2, 6, 4 }, new[] { 3, 13, 8 } } },
            { Hydroponic, new[] { new[] { 4, 9, 6 } } },
            { ChemFinisher, new[] { new[] { 2, 6, 4 } } },
        };

        internal static void ApplyStorage(GameItem machine)
        {
            if (!IsUpgradeable(machine) || !Grids.ContainsKey(machine.identifier))
                return;
            int level = Level(machine, Effect.Storage);
            if (level <= 0)
                return;
            foreach (int[] grid in Grids[machine.identifier])
            {
                if (MachineHelper.GetBodyStorage(machine, grid[0]) is GameGridInventory inventory)
                {
                    inventory.SetShape(grid[1], Math.Min(MaxRows, grid[2] + level));
                    inventory.Validate();
                }
            }
            machine.contentWindow?.Validate();
            machine.Validate();
        }

        // Like the Vending Machine, each Storage step raises nightly energy use by 1.
        private static void ApplyBasePower(GameItem machine)
        {
            if (!machine.IsTag(BasePowerTag))
            {
                int original = machine.GetTagReadonly("MACHINERY_DRAWN_POWER_BASE").GetInt();
                machine.ModifyTag(BasePowerTag, tag => tag.Enable().SetInt(original));
            }
            int basePower = machine.GetTagReadonly(BasePowerTag).GetInt() + Level(machine, Effect.Storage);
            machine.ModifyTag("MACHINERY_DRAWN_POWER_BASE", tag => tag.Enable().SetInt(basePower));
        }

        // The game assigns the identifier after the factory returns: do not test it here.
        internal static void Attach(GameItem machine)
        {
            if (machine == null || attached.TryGetValue(machine, out _))
                return;
            machine.onLoaded = (Action<GameItem>)Delegate.Combine(machine.onLoaded, Loaded);
            attached.Add(machine, attachment);
        }

        private static void OnMachineLoaded(GameItem item)
        {
            if (MachineUpgradesMod.Running)
                PatchGuard.Run("restoring machine storage", item, RestoreStorage);
        }
    }
}
