using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ShopkeepingSuite
{
    internal static class InspectionLampShapes
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
            | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
        internal static Func<string, MemberInfo, MemberInfo> Lookup = (name, member) => member;
        internal static MethodInfo Innate => AccessTools.Method(typeof(StoreUIManager), "IsInnateWindow",
            new[] { typeof(PixelWindow) });

        private static void Require(bool yes, string name)
        {
            if (!yes)
                throw new InvalidOperationException("Inspection Lamp: " + name + " shape differs.");
        }

        private static void Member(string name, MemberInfo member, Type expected,
            bool isStatic = false, bool write = false)
        {
            MemberInfo found = Lookup(name, member);
            if (found is FieldInfo field)
                Require(field.FieldType == expected && field.IsStatic == isStatic
                    && (!write || !field.IsInitOnly), name);
            else if (found is PropertyInfo property)
                Require(property.PropertyType == expected && property.GetIndexParameters().Length == 0
                    && property.GetGetMethod(true)?.IsStatic == isStatic
                    && (!write || property.GetSetMethod(true)?.IsStatic == isStatic), name);
            else
                Require(false, name);
        }

        private static void Method(string name, MethodInfo member, Type returns, bool isStatic, params Type[] args)
        {
            var method = Lookup(name, member) as MethodInfo;
            Require(method != null && !method.ContainsGenericParameters && method.ReturnType == returns
                && method.IsStatic == isStatic
                && method.GetParameters().Select(p => p.ParameterType).SequenceEqual(args), name);
        }

        private static void Constructor(string name, ConstructorInfo constructor)
            => Require(Lookup(name, constructor) is ConstructorInfo, name + " constructor");

        internal static bool Fits()
        {
            CheckConstructors();
            CheckMembers();
            CheckMethods();
            return true;
        }

        private static void CheckConstructors()
        {
            Constructor("PixelWindow", typeof(PixelWindow).GetConstructor(new[] {
                typeof(bool), typeof(string), typeof(WindowStyle) }));
            Constructor("GameSlotInventory", typeof(GameSlotInventory).GetConstructor(new[] {
                typeof(int), typeof(int), typeof(bool), typeof(bool) }));
        }

        private static void CheckMembers()
        {
            Member("Instance", (MemberInfo)typeof(EmporiumEntry).GetField("Instance", Any)
                ?? typeof(EmporiumEntry).GetProperty("Instance", Any), typeof(EmporiumEntry), true);
            Member("cassettePlayerWindow", (MemberInfo)typeof(EmporiumEntry).GetField("cassettePlayerWindow", Any)
                ?? typeof(EmporiumEntry).GetProperty("cassettePlayerWindow", Any), typeof(PixelWindow));
            Member("canvasWidth", typeof(EmporiumEntry).GetField("canvasWidth", Any), typeof(int));
            Member("canvasHeight", typeof(EmporiumEntry).GetField("canvasHeight", Any), typeof(int));
            Member("childElement", typeof(PixelWindow).GetProperty("childElement", Any), typeof(PixelElement));
            Member("rectTransform", (MemberInfo)typeof(TreeNodeRender).GetField("rectTransform", Any)
                ?? typeof(TreeNodeRender).GetProperty("rectTransform", Any), typeof(UnityEngine.RectTransform));
            Member("mayInventoryAddItemFunc", typeof(GameInventory).GetProperty("mayInventoryAddItemFunc", Any),
                typeof(Func<GameItem, GameInventory, bool>), write: true);
            Member("mayInventoryRemoveItemFunc", typeof(GameInventory).GetProperty("mayInventoryRemoveItemFunc", Any),
                typeof(Func<GameItem, GameInventory, bool>), write: true);
            Member("canActivateSlotItemFunc", (MemberInfo)typeof(GameItem).GetField("canActivateSlotItemFunc", Any)
                ?? typeof(GameItem).GetProperty("canActivateSlotItemFunc", Any),
                typeof(Func<GameItem, GameInventory, SlotMarker, bool>), write: true);
            Member("mayActivateSlotItemFunc", (MemberInfo)typeof(GameItem).GetField("mayActivateSlotItemFunc", Any)
                ?? typeof(GameItem).GetProperty("mayActivateSlotItemFunc", Any),
                typeof(Func<GameItem, GameInventory, SlotMarker, bool>), write: true);
            Member("onActivateSlotItemFunc", (MemberInfo)typeof(GameItem).GetField("onActivateSlotItemFunc", Any)
                ?? typeof(GameItem).GetProperty("onActivateSlotItemFunc", Any),
                typeof(Action<GameItem, GameInventory, SlotMarker>), write: true);
            Member("soundActivate", (MemberInfo)typeof(GameItem).GetField("soundActivate", Any)
                ?? typeof(GameItem).GetProperty("soundActivate", Any), typeof(string), write: true);
            Member("uniqueId", (MemberInfo)typeof(GameItem).GetField("uniqueId", Any)
                ?? typeof(GameItem).GetProperty("uniqueId", Any), typeof(int), write: true);
            Member("name", (MemberInfo)typeof(GameItem).GetField("name", Any)
                ?? typeof(GameItem).GetProperty("name", Any), typeof(string), write: true);
            Member("shortDescription", (MemberInfo)typeof(GameItem).GetField("shortDescription", Any)
                ?? typeof(GameItem).GetProperty("shortDescription", Any), typeof(string), write: true);
        }

        private static void CheckMethods()
        {
            Method("TryLoadFromAtlas", AccessTools.Method(typeof(RenderHandler), "TryLoadFromAtlas",
                new[] { typeof(string), typeof(string) }), typeof(UnityEngine.Sprite), true,
                typeof(string), typeof(string));
            Method("CreateEmptyItem", AccessTools.Method(typeof(ItemDirectory), "CreateEmptyItem",
                new[] { typeof(string) }), typeof(GameItem), true, typeof(string));
            Method("SetItemOwned", AccessTools.Method(typeof(GeneralHelper), "SetItemOwned",
                new[] { typeof(GameItem), typeof(bool) }), typeof(void), true, typeof(GameItem), typeof(bool));
            var hook = Lookup("OnNetworkUpgradeUnlocked",
                typeof(ModHook).GetEvent("OnNetworkUpgradeUnlocked", Any)) as EventInfo;
            Require(hook != null && hook.EventHandlerType == typeof(Action<string>)
                && hook.AddMethod?.IsStatic == true && hook.RemoveMethod?.IsStatic == true,
                "OnNetworkUpgradeUnlocked");
            Method("SetTransparency", AccessTools.Method(typeof(PixelWindow), "SetTransparency"),
                typeof(PixelWindow), false, typeof(float));
            Method("Attach", AccessTools.Method(typeof(PixelWindow), "Attach"), typeof(bool), false,
                typeof(PixelElement));
            Method("SetTransparency", AccessTools.Method(typeof(GameSlotInventory), "SetTransparency"),
                typeof(GameSlotInventory), false, typeof(float));
            Method("UncheckedAccept", AccessTools.Method(typeof(GameSlotInventory), "UncheckedAccept"),
                typeof(bool), false, typeof(GameItem));
            Method("SetSpriteAndShape", AccessTools.Method(typeof(GameItem), "SetSpriteAndShape"),
                typeof(GameItem), false, typeof(string), typeof(string));
            Method("SetSpriteQuick", AccessTools.Method(typeof(GameItem), "SetSpriteQuick"),
                typeof(GameItem), false, typeof(string), typeof(string));
            Method("Validate", AccessTools.Method(typeof(GameItemElement), "Validate"), typeof(void), false);
            Method("IsDestroyed", AccessTools.Method(typeof(GameItemElement), "IsDestroyed"), typeof(bool), false);
            Method("Validate", AccessTools.Method(typeof(PixelWindow), "Validate"), typeof(void), false);
            Method("Show", AccessTools.Method(typeof(PixelWindow), "Show", Type.EmptyTypes),
                typeof(PixelWindow), false);
            Method("Destroy", AccessTools.Method(typeof(PixelWindow), "Destroy"), typeof(void), false);
            Method("Destroy", AccessTools.Method(typeof(GameItemElement), "Destroy"), typeof(void), false);
            Method("IsInnateWindow", Innate, typeof(bool), false, typeof(PixelWindow));
            Method("IsNetworkUpgradeUnlocked", AccessTools.Method(typeof(ModHelper), "IsNetworkUpgradeUnlocked"),
                typeof(bool), true, typeof(string));
            Method("RemoveNetworkUpgrades", AccessTools.Method(typeof(ModHelper), "RemoveNetworkUpgrades"),
                typeof(int), true, typeof(string));
            Method("AddNetworkUpgrade", AccessTools.Method(typeof(ModHelper), "AddNetworkUpgrade"),
                typeof(void), true, typeof(string), typeof(string),
                typeof(int), typeof(string), typeof(Func<string>), typeof(Func<string>), typeof(Action),
                typeof(string), typeof(string), typeof(string[]), typeof(int), typeof(Func<string>),
                typeof(Func<string>), typeof(bool));
        }
    }
}
