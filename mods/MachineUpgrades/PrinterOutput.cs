using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    internal static class PrinterOutput
    {
        // Six increases from 6x4 to 8x8. The last step unlocks the Water Tank.
        private static readonly (int Width, int Height)[] sizes =
        {
            (6, 5), (6, 6), (7, 6), (7, 7), (8, 7), (8, 8), (8, 8)
        };

        internal static (int Width, int Height) Size(int step) =>
            step > 9 ? sizes[step - 10] : (step == 9 ? 6 : step >= 3 ? 5 : 4, 4);

        private sealed class Bounds
        {
            internal int Width, Height;

            internal void Include(GridShape shape)
            {
                if (shape == null)
                    return;
                Width = Math.Max(Width, shape.maxX + 1);
                Height = Math.Max(Height, shape.maxY + 1);
            }

            internal void Apply(GameGridInventory output)
            {
                foreach (GameItem item in output.childItems)
                    Include(item?.shape);
                GridShape live = output.inventoryShape;
                Width = Math.Max(Width, live?.width ?? 0);
                Height = Math.Max(Height, live?.height ?? 0);
                if (live?.width != Width || live.height != Height)
                    output.SetShape(Width, Height);
            }
        }

        // Remember the largest shape seen on this live output across the game's resets.
        private static readonly ConditionalWeakTable<GameGridInventory, Bounds> bounds = new();

        internal static void Preserve(GameGridInventory output, ref int width, ref int height)
        {
            if (!bounds.TryGetValue(output, out var minimum))
                return;
            GridShape live = output.inventoryShape;
            width = Math.Max(width, Math.Max(minimum.Width, live?.width ?? 0));
            height = Math.Max(height, Math.Max(minimum.Height, live?.height ?? 0));
        }

        internal static void Grow(GameItem printer, GameGridInventory output)
        {
            var (width, height) = Size(Upgrades.PrinterStep(printer));
            Bounds minimum = bounds.GetOrCreateValue(output);
            minimum.Width = Math.Max(minimum.Width, width);
            minimum.Height = Math.Max(minimum.Height, height);
            minimum.Apply(output);
        }

        internal static void Restore(GameItem printer, GameGridInventory output)
        {
            // Track this output for saved placement even when the upgrades are inactive.
            bounds.GetOrCreateValue(output);
            if (Upgrades.SavedPrinterSteps(printer) > 0)
                Grow(printer, output);
        }

        internal static bool IsCurrent(GameItem printer, GameGridInventory output) =>
            ReferenceEquals(MachineHelper.GetBodyStorage(printer, 1), output);

        // Older printers can have goods below the last row their step would give
        // here. Only the saved position needs room, and it grants no upgrade steps.
        internal static void FitSavedItem(GameGridInventory grid, GameItem item)
        {
            if (!bounds.TryGetValue(grid, out var minimum) || !BottlePrinterSavedItemPatch.Decoding()
                || item?.shape == null)
                return;
            GridShape shape = item.shape;
            if (shape.maxX >= 8 || shape.maxY >= 8)
                return;
            minimum.Include(shape);
            minimum.Apply(grid);
        }
    }

    [HarmonyPatch]
    internal static class BottlePrinterSavedItemPatch
    {
        internal static Func<bool> Decoding = () => SaveManager.IsDecoding;

        internal static Func<MethodInfo> FindAccept = () =>
            AccessTools.DeclaredMethod(typeof(GameGridInventory), "UncheckedAccept", new[] { typeof(GameItem) });

        private static MethodInfo TargetMethod() => FindAccept();

        private static bool Prepare()
        {
            try
            {
                MethodInfo method = TargetMethod();
                if (MemberShape.DeclaredMethod(method, typeof(GameGridInventory), "UncheckedAccept", false,
                    typeof(bool), typeof(GameItem)) && !method.IsGenericMethod)
                    return true;
                throw new InvalidOperationException("The grid placement method changed.");
            }
            catch (Exception error) { Storage.Fault("checking saved Bottle Printer placement", error); }
            return false;
        }

        private static void Prefix(GameGridInventory __instance, GameItem __0)
        {
            try
            { PrinterOutput.FitSavedItem(__instance, __0); }
            catch (Exception error) { Storage.Fault("making room for saved printer contents", error); }
        }
    }

    // Reapplying our size after the game runs is too late if its temporary 6x4
    // shape has already put a tank out of bounds. Only tracked outputs have a floor.
    [HarmonyPatch]
    internal static class BottlePrinterOutputShapePatch
    {
        internal static Func<MethodInfo> FindResize = () => AccessTools.DeclaredMethod(typeof(GameGridInventory),
            "SetShape", new[] { typeof(int), typeof(int) });

        private static MethodInfo TargetMethod() => FindResize();

        internal static bool ResizeMatches()
        {
            MethodInfo method = TargetMethod();
            return MemberShape.DeclaredMethod(method, typeof(GameGridInventory), "SetShape", false,
                typeof(GameGridInventory), typeof(int), typeof(int)) && !method.IsGenericMethod;
        }

        private static bool Prepare()
        {
            try
            {
                if (ResizeMatches())
                    return true;
                throw new InvalidOperationException("The grid resize method changed.");
            }
            catch (Exception error) { Storage.Fault("protecting Bottle Printer output", error); }
            return false;
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(GameGridInventory __instance, ref int __0, ref int __1)
        {
            try
            { PrinterOutput.Preserve(__instance, ref __0, ref __1); }
            catch (Exception error) { Storage.Fault("keeping Bottle Printer output size", error); }
        }
    }
}
