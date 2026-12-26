using System;

namespace AutoBottler
{
    // Unity and shop operations that the offline harness cannot run.
    internal static class BottlerCalls
    {
        internal static Func<GameInventory, GameItem, bool> CanAccept = (grid, item) =>
            GraphUtils.CanAccept(grid, item);
        internal static Func<GameInventory, GameItem, int> Accept = (grid, item) =>
            GraphUtils.TryAcceptAll(grid, item, item.unitCount);
        internal static Action<GameItem> Overflow = item => GraphUtils.EmporiumTryAdd(item);
        internal static Action<GameItem, GameItem> Transfer = (source, target) =>
            WaterHelper.TransferLiquid(source, target);
        internal static Action<GameItem> RefreshLiquid = item => WaterFeatureHelper.InitWaterFeature(item, false);
        internal static Func<GameGridInventory> RecipeGrid = BottlerMod.RecipeProbe;
        internal static Func<GameItem> CreateWineBottle = () => DirectoryMaster.Item("wine_bottle");
        internal static Func<GameItem> CreatePrinterProbe = () => DirectoryMaster.Item(BottlerInventory.PrinterId);
        internal static Action<GameItem> Destroy = item => item.Destroy();
    }
}
