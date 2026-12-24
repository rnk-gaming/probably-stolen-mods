using System;
using System.Collections.Generic;
using System.Reflection;

namespace FaucetUpgrades
{
    internal static partial class FaucetShapes
    {
        private static bool CheckSlotMembers() =>
            Member((MemberInfo)typeof(EmporiumEntry).GetProperty("faucet", Any)
                ?? typeof(EmporiumEntry).GetField("faucet", Any), typeof(GameItem), false)
            && Member(typeof(PlayerStore).GetField("savedItemFeatureList", Any), typeof(List<ItemFeature>), false)
            && Member(typeof(PlayerStore).GetProperty("HasInstance", Any), typeof(bool), true)
            && Member((MemberInfo)typeof(EmporiumEntry).GetProperty("invElement", Any)
                ?? typeof(EmporiumEntry).GetField("invElement", Any), typeof(GameGridInventory), false)
            && Member((MemberInfo)typeof(EmporiumEntry).GetProperty("backInvinvElement", Any)
                ?? typeof(EmporiumEntry).GetField("backInvinvElement", Any), typeof(GameGridInventory), false)
            && Member((MemberInfo)typeof(ItemBehaviourManager).GetProperty("current", Any)
                ?? typeof(ItemBehaviourManager).GetField("current", Any), typeof(ItemBehaviourManager), true)
            && Member((MemberInfo)typeof(GameSlotInventory).GetProperty("childItem", Any)
                ?? typeof(GameSlotInventory).GetField("childItem", Any), typeof(GameItem), false)
            && Member((MemberInfo)typeof(GameInventory).GetProperty("mayInventoryAddItemFunc", Any)
                ?? typeof(GameInventory).GetField("mayInventoryAddItemFunc", Any),
                typeof(Func<GameItem, GameInventory, bool>), false)
            && Method(typeof(GameInventory).GetProperty("mayInventoryAddItemFunc", Any)?.GetSetMethod(),
                typeof(GameInventoryFunc), "set_mayInventoryAddItemFunc", false, typeof(void),
                typeof(Func<GameItem, GameInventory, bool>))
            && Member((MemberInfo)typeof(GameInventory).GetProperty("mayInventoryRemoveItemFunc", Any)
                ?? typeof(GameInventory).GetField("mayInventoryRemoveItemFunc", Any),
                typeof(Func<GameItem, GameInventory, bool>), false)
            && Member((MemberInfo)typeof(GameInventory).GetProperty("maxSlotAmountItemFunc", Any)
                ?? typeof(GameInventory).GetField("maxSlotAmountItemFunc", Any),
                typeof(Func<GameItem, GameInventory, SlotMarker, int>), false)
            && Member((MemberInfo)typeof(GameInventory).GetProperty("onSlotAddItemEndFunc", Any)
                ?? typeof(GameInventory).GetField("onSlotAddItemEndFunc", Any),
                typeof(Action<GameItem, GameInventory, SlotMarker>), false)
            && Member((MemberInfo)typeof(GameInventory).GetProperty("onSlotRemoveItemEndFunc", Any)
                ?? typeof(GameInventory).GetField("onSlotRemoveItemEndFunc", Any),
                typeof(Action<GameItem, GameInventory, SlotMarker>), false)
            && Member((MemberInfo)typeof(PixelWindow).GetProperty("openCallback", Any)
                ?? typeof(PixelWindow).GetField("openCallback", Any), typeof(Action), false)
            && Method(typeof(PixelWindow).GetMethod("AddInventoryStateChangeAction", new[] { typeof(Action) }),
                typeof(PixelWindow), "AddInventoryStateChangeAction", false, typeof(PixelWindow), typeof(Action))
            && Member(typeof(StoreStation).GetField("todayRustwaterPurity", Any), typeof(int), false)
            && Member(typeof(StoreStation).GetField("todayGutterflowPurity", Any), typeof(int), false)
            && Member(typeof(Liquid).GetField("Liquids", Any), typeof(List<Liquid>), true)
            && Member(typeof(Liquid).GetField("currentPart", Any), typeof(string), false)
            && Member(typeof(Liquid).GetField("identifier", Any), typeof(string), false)
            && Member((MemberInfo)typeof(MachineryPanel).GetProperty("isHidden", Any)
                ?? typeof(MachineryPanel).GetField("isHidden", Any), typeof(bool), false);

        private static bool CheckSaveMembers() =>
            Member(typeof(SaveState).GetField("saveItems", Any), typeof(List<SaveItemNode>), false)
            && Member(typeof(SaveItemNode).GetField("childItems", Any), typeof(List<long>), false)
            && Member(typeof(SaveItemNode).GetField("uuid", Any), typeof(long), false)
            && Member(typeof(SaveItemNode).GetField("identifier", Any), typeof(string), false)
            && Member(typeof(SaveItemNode).GetField("unitCount", Any), typeof(int), false)
            && Member(typeof(SaveItemNode).GetField("childItemInventoryNode", Any), typeof(List<int>), false)
            && Method(typeof(GameInventory).GetMethod("GetParentItem", Type.EmptyTypes),
                typeof(GameInventory), "GetParentItem", false, typeof(GameItem))
            && Member(typeof(GameItem).GetProperty("parentInventory", Any), typeof(GameInventory), false);

        private static bool CheckLoadHooks() =>
            Hook("OnGameLoadedInit", typeof(Action)) && Hook("OnGameLoadedLate", typeof(Action))
            && Hook("OnNewGameStarted", typeof(Action<string>))
            && Hook("OnNetworkUpgradeUnlocked", typeof(Action<string>))
            && Hook("OnLeavingStoreEarly", typeof(Action)) && Hook("OnGoingSleepLate", typeof(Action))
            && Hook("OnShutterOpenedLate", typeof(Action)) && Hook("OnGameSaving", typeof(Action));

        private static bool Hook(string name, Type handler)
        {
            var hook = typeof(ModHook).GetEvent(name, Any);
            return hook != null && hook.EventHandlerType == handler
                && hook.AddMethod?.IsStatic == true && hook.RemoveMethod?.IsStatic == true;
        }
    }
}
