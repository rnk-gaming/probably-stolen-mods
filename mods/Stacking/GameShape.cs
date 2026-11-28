using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // A common gate for the engine's patches: no partial engine on a changed game.
    internal static class GameShape
    {
        private static readonly Lazy<bool> ready = new Lazy<bool>(Check);
        internal static bool Ready => ready.Value;

        private static bool Check()
        {
            try
            {
                PropertyInfo count = typeof(GameItem).GetProperty("unitCount");
                return count?.PropertyType == typeof(int) && count.CanRead && count.CanWrite
                    && typeof(GameItem).GetProperty("mayStackItemFunc")?.PropertyType
                        == typeof(Func<GameItem, GameItem, bool>)
                    && typeof(GameItem).GetProperty("maxSlotAmountItemFunc")?.PropertyType
                        == typeof(Func<GameItem, GameInventory, SlotMarker, int>)
                    && typeof(GameItem).GetProperty("state")?.PropertyType == typeof(TagSystem)
                    && typeof(GameItem).GetProperty("modifiedState")?.PropertyType == typeof(TagSystem)
                    && typeof(GameItem).GetField("itemFeatures")?.FieldType == typeof(List<ItemFeature>)
                    && Fits(AccessTools.Method(typeof(DirectoryMaster), "Item",
                        new[] { typeof(string), typeof(bool) }), typeof(GameItem), true)
                    && Fits(AccessTools.Method(typeof(GameItem), "GetSplitItem",
                        new[] { typeof(int) }), typeof(GameItem))
                    && Fits(AccessTools.Method(typeof(GameItem), "GetCurrentValue",
                        new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(long) }), typeof(long))
                    && Fits(AccessTools.Method(typeof(GameItem), "GetNegociatedValue", Type.EmptyTypes), typeof(long))
                    && Fits(AccessTools.Method(typeof(GameItem), "Target", new[] { typeof(GameItem) }), typeof(void))
                    && Fits(AccessTools.Method(typeof(ItemBehaviourManager), "Target",
                        new[] { typeof(GameItem), typeof(GameItem) }), typeof(void))
                    && Fits(AccessTools.Method(typeof(GameItemElement), "Destroy", Type.EmptyTypes), typeof(void))
                    && Fits(AccessTools.Method(typeof(GameItem), "MayActivateSlotItem", Type.EmptyTypes), typeof(bool))
                    && Fits(AccessTools.Method(typeof(GameItem), "CanActivateSlotItem", Type.EmptyTypes), typeof(bool))
                    && Fits(AccessTools.Method(typeof(GameItem), "ActivateSlotItem", Type.EmptyTypes), typeof(void));
            }
            catch (Exception error)
            {
                Bridge.Fault("checking the game shape", error);
                return false;
            }
        }

        private static bool Fits(MethodInfo method, Type result, bool isStatic = false) =>
            MemberShape.Method(method, result, isStatic);
    }
}
