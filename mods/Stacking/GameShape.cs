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
        private static readonly Lazy<bool> sellerMarks = new Lazy<bool>(CheckSellerMarks);
        internal static bool SellerMarksReady => sellerMarks.Value;

        // Both engines can still compare seller marks normally if the optional rule no longer fits.
        private static bool CheckSellerMarks()
        {
            try
            {
                if (SellerFieldsFit(typeof(GameItem).GetField("itemFeatures"),
                        typeof(ItemFeature).GetField("useCondition"))
                    && MemberShape.Property(typeof(GameItem).GetProperty("state"), typeof(TagSystem), false, true, true)
                    && MemberShape.Property(typeof(GameItem).GetProperty("modifiedState"), typeof(TagSystem),
                        false, true, true)
                    && PatchSupport.MethodFits(typeof(TagSystem).GetMethod("IsTag", new[] { typeof(string) }),
                        typeof(bool), false, true, typeof(string)))
                    return true;
                Bridge.Report("seller marks shape", "the game's item features or tags have changed. "
                    + "Seller and price marks still keep goods apart, and possible fakes can stack.");
            }
            catch (Exception error) { Bridge.Fault("checking seller marks", error); }
            return false;
        }

        private static bool SellerFieldsFit(FieldInfo features, FieldInfo condition) =>
            MemberShape.Field(features, typeof(List<ItemFeature>), false)
            && MemberShape.Field(condition, typeof(bool), false);

        private static bool Check()
        {
            try
            {
                _ = SellerMarksReady;
                PropertyInfo count = typeof(GameItem).GetProperty("unitCount");
                return count?.PropertyType == typeof(int) && count.CanRead && count.CanWrite
                    && typeof(GameItem).GetProperty("mayStackItemFunc")?.PropertyType
                        == typeof(Func<GameItem, GameItem, bool>)
                    && typeof(GameItem).GetProperty("maxSlotAmountItemFunc")?.PropertyType
                        == typeof(Func<GameItem, GameInventory, SlotMarker, int>)
                    && typeof(GameItem).GetProperty("state")?.PropertyType == typeof(TagSystem)
                    && typeof(GameItem).GetProperty("modifiedState")?.PropertyType == typeof(TagSystem)
                    && typeof(GameItem).GetField("itemFeatures")?.FieldType == typeof(List<ItemFeature>)
                    && EligibilityFits()
                    && SplitLook.Fits()
                    && PatchSupport.MethodFits(AccessTools.Method(typeof(DurabilityHelper), "ChangeDurability",
                        new[] { typeof(GameItem), typeof(int) }), typeof(void), true, true,
                        typeof(GameItem), typeof(int))
                    && Fits(AccessTools.Method(typeof(DirectoryMaster), "Item",
                        new[] { typeof(string), typeof(bool) }), typeof(GameItem), true)
                    && Fits(AccessTools.Method(typeof(GameItem), "GetSplitItem",
                        new[] { typeof(int) }), typeof(GameItem))
                    && GameValue.FindCurrentValueMethod() != null
                    && Fits(AccessTools.Method(typeof(GameItem), "GetNegociatedValue", Type.EmptyTypes), typeof(long))
                    && TargetFits(AccessTools.Method(typeof(GameItem), "Target", new[] { typeof(GameItem) }))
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

        private static bool EligibilityFits() =>
            ItemValue("isDebugMenu", typeof(bool)) && ItemValue("isCombatBackpack", typeof(bool))
                && ItemValue("onToggleSlotItemFunc", typeof(Action<GameItem, GameInventory, SlotMarker>))
                && ItemValue("onConfigureSlotItemFunc", typeof(Action<GameItem, GameInventory, SlotMarker>))
                && Fits(AccessTools.Method(typeof(GameItem), "IsGameItemType", new[] { typeof(string) }), typeof(bool))
                && InventorySearchFits();

        private static bool ItemValue(string name, Type expected)
        {
            PropertyInfo property = typeof(GameItem).GetProperty(name);
            if (property != null)
                return property.PropertyType == expected && property.CanRead && !property.GetMethod.IsStatic;
            FieldInfo field = typeof(GameItem).GetField(name);
            return field != null && field.FieldType == expected && !field.IsStatic;
        }

        private static bool InventorySearchFits()
        {
            foreach (MethodInfo method in typeof(GraphUtils).GetMethods())
            {
                if (method.Name != "FindChildrenType" || !method.IsGenericMethodDefinition
                    || method.GetGenericArguments().Length != 1)
                    continue;
                MethodInfo search = method.MakeGenericMethod(typeof(GameInventory));
                if (PatchSupport.MethodFits(search, typeof(List<GameInventory>), true, true, typeof(GraphNodeStorage),
                    typeof(Func<GameInventory, bool>), typeof(Func<GameInventory, bool>)))
                    return search.GetParameters()[1].IsOptional && search.GetParameters()[2].IsOptional;
            }
            return false;
        }

        private static bool Fits(MethodInfo method, Type result, bool isStatic = false) =>
            MemberShape.Method(method, result, isStatic);

        internal static bool TargetFits(MethodInfo method) =>
            PatchSupport.MethodFits(method, typeof(void), false, true, typeof(GameItem))
                && method.GetParameters()[0].Name == "targetItem";

        // Optional: a changed dialog disables only delayed activation protection.
        internal static bool ConfirmationFits(Type type, PropertyInfo instance, MethodInfo open, MethodInfo single,
            MethodInfo confirm, MethodInfo cancel)
        {
            if (type == null || !type.IsClass || type.ContainsGenericParameters
                || !ConfirmationInstanceFits(type, instance))
                return false;
            return open?.Name == "OpenPanel" && open.DeclaringType.IsAssignableFrom(type)
                && PatchSupport.MethodFits(open, typeof(void), false, true,
                typeof(string), typeof(string), typeof(string), typeof(Action), typeof(Action))
                && single?.Name == "OpenPanelSingleButton" && single.DeclaringType.IsAssignableFrom(type)
                && PatchSupport.MethodFits(single, typeof(void), false, true,
                    typeof(string), typeof(string), typeof(Action))
                && confirm?.Name == "ConfirmButtonPressed" && confirm.DeclaringType.IsAssignableFrom(type)
                && PatchSupport.MethodFits(confirm, typeof(void), false, true)
                && cancel?.Name == "CancelButtonPressed" && cancel.DeclaringType.IsAssignableFrom(type)
                && PatchSupport.MethodFits(cancel, typeof(void), false, true);
        }

        private static bool ConfirmationInstanceFits(Type type, PropertyInfo member)
        {
            if (member?.Name != "Instance" || !member.DeclaringType.IsAssignableFrom(type))
                return false;
            return member.PropertyType == type && member.GetIndexParameters().Length == 0
                && PatchSupport.MethodFits(member.GetGetMethod(), type, true, true);
        }
    }
}
