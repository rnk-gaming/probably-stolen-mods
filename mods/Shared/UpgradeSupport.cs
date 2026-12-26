// Compiled separately into each mod. No state crosses assembly boundaries.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEngine;

namespace LocalMods
{
    internal static partial class StorageRules
    {
        internal const int Sane = 100;
        internal static int Clamp(int value, int minimum, int maximum) => Math.Max(minimum, Math.Min(maximum, value));
    }

    internal static partial class Storage
    {
        internal const string ColumnsTag = "MACHINE_UPGRADES_COLUMNS_INT", RowsTag = "MACHINE_UPGRADES_ROWS_INT";
        private static readonly HashSet<string> reported = new HashSet<string>();
        internal static string Prefix = "[" + typeof(Storage).Assembly.GetName().Name + "]";
        internal static Action<string> Log = message => Debug.LogWarning(message);
        internal static Func<bool> InCombat = () => GameMaster.current != null && GameMaster.current.InCombat();
        internal static Func<GameItem, bool> Owned = item => GeneralHelper.IsItemOwned(item);
        internal static Func<GameItem, bool> Locked = item => LockHelper.IsCurrentlyLocked(item);
        internal static Func<GameItem, bool> Empty = IsEmpty;
        internal static Func<GameItem, string, int> Read = (item, key) => item.GetTagReadonly(key).GetInt();
        internal static Action<GameItem, string, int> Write = (item, key, value) =>
            item.ModifyTag(key, state => state.Enable().SetInt(value));
        internal static Func<GameItem, int[][]> Sizes = GridSizes;
        internal static Action<GameItem, int, int> Resize = ResizeGrids;
        internal static Action<RichTextBuilder, string> Line = (builder, text) =>
            builder.AddLine(text, true, RenderHandler.ColorPalette.LightCyan);
        internal static long Faults;
        private static readonly Action<string, Exception> writeFault = WriteFault;
        private static readonly Action<string, Exception> writeFaultWithStack = (where, error) =>
            Log?.Invoke(Prefix + " a fault in " + where + ". " + error);
        private static readonly Action<string, Exception> fault = Fault;

        internal static void Fault(string where, Exception error) => ReportFault(where, error, writeFault);

        internal static void FaultWithStack(string where, Exception error) =>
            ReportFault(where, error, writeFaultWithStack);

        private static void ReportFault(string where, Exception error, Action<string, Exception> write)
        {
            unchecked
            {
                Faults++;
            }
            FaultGuard.Report(reported, where, write, error);
        }

        private static void WriteFault(string where, Exception error) =>
            Log?.Invoke(Prefix + " a fault in " + where + "; leaving the game's own behaviour. "
                + error.GetType().Name + ": " + error.Message);

        internal static void Guard(string where, Action action) => FaultGuard.Run(where, action, fault);

        // Unlike the game's search, stop at items as well as grids, including pocket-slot bags.
        internal static List<GameGridInventory> OwnGrids(GraphNodeStorage root)
        {
            var grids = new List<GameGridInventory>();
            foreach (GraphNodeStorage node in GridWalk.Pages(root, node => node.children,
                node => node is GameItem, node => node is GameGridInventory))
                grids.Add((GameGridInventory)node);
            return grids;
        }

        private static bool IsEmpty(GameItem item)
        {
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(item))
                if (child != null && child != item)
                    return false;
            return true;
        }

        private static int[][] GridSizes(GameItem item)
        {
            if (item.contentWindow == null)
                return Array.Empty<int[]>();
            var sizes = new List<int[]>();
            foreach (GameGridInventory grid in OwnGrids(item.contentWindow))
                sizes.Add(new[] { grid.inventoryShape.width, grid.inventoryShape.height });
            return sizes.ToArray();
        }

        private static void ResizeGrids(GameItem item, int width, int height)
        {
            if (item.contentWindow == null)
                return;
            var grids = OwnGrids(item.contentWindow);
            // Validate all shapes before changing the first page.
            foreach (GameGridInventory grid in grids)
                if (grid.inventoryShape.width > width || grid.inventoryShape.height > height)
                    throw new InvalidOperationException("Storage resize would shrink a page");
            List<Exception> errors = null;
            foreach (GameGridInventory grid in grids)
            {
                if (grid.inventoryShape.width == width && grid.inventoryShape.height == height)
                    continue;
                try
                { grid.SetShape(width, height); }
                catch (Exception error)
                {
                    // Try the remaining pages even if this grid never acquired its new shape.
                    (errors ??= new List<Exception>()).Add(error);
                }
            }
            try
            { item.contentWindow.Validate(); }
            catch (Exception error)
            {
                if (errors == null)
                    throw;
                errors.Add(error);
            }
            if (errors?.Count == 1)
                ExceptionDispatchInfo.Capture(errors[0]).Throw();
            if (errors != null)
                throw new AggregateException(errors);
        }
    }
}
