using System;

namespace ShopkeepingSuite
{
    // Game boundaries are replaceable by the offline harness; the fill loop owns no game state.
    internal static class FillCalls
    {
        internal static Func<GameItem, bool> Liquid = item => item.IsTag("LIQUID_CONTAINER_TAG");
        internal static Func<GameItem, bool> Dropper = item => item.IsTag("DROPPER_TAG");
        internal static Func<GameItem, bool> Owned = GeneralHelper.IsItemOwned;
        internal static Func<GameItem, bool> Empty = WaterHelper.IsEmpty;
        internal static Func<GameItem, bool> Faucet = WaterHelper.IsFaucet;
        internal static Func<GameItem, bool> Drain = WaterHelper.IsDrain;
        internal static Func<GameItem, int> Count = item => item.unitCount;
        internal static Func<GameItem, int> Held = FillDrag.Held;
        internal static Func<GameItem, bool> Exists = item =>
            item != null && (!(item is GameItemElement element) || !element.IsDestroyed());
        internal static Action<GameItem, int> SetCount = (item, count) => item.unitCount = count;
        internal static Func<GameItem, GameInventory> Home = item => item.parentInventory;
        internal static Func<GameItem, string> Identifier = item => item.identifier;
        internal static Func<GraphNodeStorage> Main = () => EmporiumEntry.Instance?.invElement;
        internal static Func<GraphNodeStorage> BackRoom = () => EmporiumEntry.Instance?.backInvinvElement;
        internal static Func<GameItem, int, GameItem> Split = (item, count) => item.GetSplitItem(count);
        internal static Action<GameItem, GameItem> Pour = WaterHelper.TransferLiquid;
        internal static Func<GraphNodeStorage, GameItem, int> Accept =
            (inventory, item) => GraphUtils.TryAcceptAll(inventory, item, 1);
        internal static Action<GameItem> Destroy = item => item.Destroy();
        internal static Action<GameItem> Validate = item => item.Validate();
        internal static Action<GameItem> BottleSound = WaterHelper.UpdateWaterBottleSound;
        internal static Action PourSound = AudioHelper.PourWater;
        internal static Action Refresh = () => OverlayHandler.current.UpdateInventoryStateUI();
    }
}
