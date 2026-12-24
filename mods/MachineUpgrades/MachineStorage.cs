using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace MachineUpgrades
{
    internal static partial class Upgrades
    {
        internal const string BasePowerTag = "MACHINE_UPGRADES_BASE_POWER_INT";
        internal const int MaxRows = 12;
        private const int RecyclerBaseRows = 7;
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
            { Recycler, new[] { new[] { 2, 9, RecyclerBaseRows }, new[] { 3, 9, RecyclerBaseRows } } },
            { Deconstructor, new[] { new[] { 2, 6, 4 }, new[] { 3, 13, 8 } } },
            { Hydroponic, new[] { new[] { 4, 9, 6 } } },
            { ChemFinisher, new[] { new[] { 2, 6, 4 } } },
            { AutoButcher, new[] { new[] { 0, 10, 10 } } },
            { FeedDispenser, new[] { new[] { 0, 6, 4 } } },
            { Recharger, new[] { new[] { 0, 4, 2 } } },
            {
                AmmoPress, new[]
                {
                    new[] { 1, 4, 4 }, new[] { 2, 4, 4 }, new[] { 3, 6, 4 }, new[] { 4, 6, 4 },
                    new[] { 5, 6, 4 }, new[] { 6, 4, 4 }, new[] { 7, 8, 3 },
                }
            },
        };

        internal static void ApplyStorage(GameItem machine)
        {
            if (machine?.identifier == BottlePrinter)
            {
                if (BottlePrinterCreatedPatch.Active && MachineHelper.GetBodyStorage(machine, 1)
                    is GameGridInventory output)
                {
                    PrinterOutput.Grow(machine, output);
                    if (BottlePrinterCreatedPatch.Available)
                        PrinterPanel.Refresh(machine);
                    output.Validate();
                    machine.contentWindow?.Validate();
                    machine.Validate();
                }
                return;
            }
            if (machine?.identifier == null || !Grids.TryGetValue(machine.identifier, out int[][] grids))
                return;
            // Saves need their rows even when a factory shape has disabled new upgrades.
            Track track = FindDefinedTrack(machine.identifier, Effect.Storage);
            if (track == null)
                return;
            int level = Math.Min(track.Max, Level(machine, track));
            if (level <= 0)
                return;
            foreach (int[] grid in grids)
            {
                if (MachineHelper.GetBodyStorage(machine, grid[0]) is GameGridInventory inventory)
                {
                    int rows = StorageRows(grid, track, level);
                    inventory.SetShape(Math.Max(grid[1], inventory.inventoryShape?.width ?? 0),
                        Math.Max(rows, inventory.inventoryShape?.height ?? 0));
                    inventory.Validate();
                }
            }
            machine.contentWindow?.Validate();
            machine.Validate();
        }

        private static int StorageRows(int[] grid, Track track, int level) =>
            Math.Min(MaxRows, grid[2] + level * track.RowsPerStep);

        private static bool RecyclerCanAddRow(GameItem machine, Track track, int next)
        {
            foreach (int[] grid in Grids[Recycler])
                if (MachineHelper.GetBodyStorage(machine, grid[0]) is GameGridInventory inventory
                    && inventory.inventoryShape is GridShape shape && shape.height < StorageRows(grid, track, next))
                    return true;
            return false;
        }

        internal static void RestoreDecodedStorage(GameItem machine)
        {
            if (machine?.identifier == BottlePrinter)
            {
                if (BottlePrinterCreatedPatch.Active)
                {
                    ApplyStorage(machine);
                    AttachPrinter(machine);
                }
                else if (MachineHelper.GetBodyStorage(machine, 1) is GameGridInventory output)
                    PrinterOutput.Restore(machine, output);
                return;
            }
            if (machine?.identifier == null || !Grids.ContainsKey(machine.identifier))
                return;
            // A refused factory cannot attach the callback that restores rows after the game's load handler.
            Attach(machine);
            ApplyStorage(machine);
        }

        // Only machines whose Storage steps affect power reach this routine.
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

        // The factory assigns both callbacks before the item receives its id. The game
        // resets the output even for a drop that does not upgrade the printer.
        internal static void AttachPrinter(GameItem machine)
        {
            if (machine == null || attached.TryGetValue(machine, out _))
                return;
            Attach(machine);
            machine.onItemTargetThisFunc += (_, _) => OnMachineLoaded(machine);
        }

        internal static void OnMachineLoaded(GameItem item)
        {
            if (MachineUpgradesMod.Running)
                PatchGuard.Run("restoring machine storage", item, RestoreStorage);
        }
    }
}
