using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Backpacks
{
    // Only metadata crosses this boundary. Actual lookups name fixed game types so
    // the game's scanner can verify which API we inspect; tests supply stand-ins.
    internal sealed class TabHoverApi
    {
        internal Type Single, Multi, Tabs, Node, Inventory;
        internal FieldInfo SingleCurrent, MultiCurrent;
        internal PropertyInfo SingleDragging, GroupDragging;
        internal MemberInfo Count, Selected;
        internal MethodInfo Select, NodeInventory, IndexInventory;
        internal MethodInfo[] ParentMethods;
    }

    internal static partial class TabHover
    {
        private static bool Readable(MemberInfo member, Type value) => global::Backpacks.GameShape.Readable(member,
            value);
        private static bool DragShape(Type owner, FieldInfo current, PropertyInfo dragging)
        {
            return current != null && current.IsPublic && current.IsStatic && current.FieldType == owner
                && dragging?.PropertyType == typeof(bool)
                && dragging.GetIndexParameters().Length == 0 && dragging.GetGetMethod()?.IsStatic == false;
        }

        private static bool Method(MethodInfo method, Type result, params Type[] args) =>
            global::Backpacks.GameShape.Method(method, result, true, false, args);
        internal static bool Fits(TabHoverApi api) => SharedFits(api)
            && DragShape(api.Single, api.SingleCurrent, api.SingleDragging)
            && Readable(api.Selected, typeof(int)) && Method(api.Select, api.Tabs, typeof(int), typeof(bool));

        internal static bool SharedFits(TabHoverApi api)
        {
            if (!DragShape(api.Multi, api.MultiCurrent, api.GroupDragging) || !Readable(api.Count, typeof(int))
                || !Method(api.NodeInventory, api.Inventory, api.Node) || !Method(api.IndexInventory, api.Inventory,
                    typeof(int)))
                return false;
            foreach (MethodInfo method in api.ParentMethods)
                if (method.Name == "FindParentElement" && method.IsPublic && !method.IsStatic
                    && method.IsGenericMethodDefinition
                    && method.GetGenericArguments().Length == 1 && method.GetParameters().Length == 0
                    && method.ReturnType == method.GetGenericArguments()[0])
                {
                    try
                    {
                        return method.MakeGenericMethod(api.Tabs).ReturnType == api.Tabs;
                    }
                    catch (ArgumentException)
                    {
                        return false;
                    }
                }
            return false;
        }
        private static TabHoverApi SharedApi() => new TabHoverApi
        {
            Multi = typeof(ItemMultiSelectHandler),
            Tabs = typeof(MachineryTabs),
            Node = typeof(TreeNodeRender),
            Inventory = typeof(GameInventory),
            MultiCurrent = typeof(ItemMultiSelectHandler).GetField("current",
                BindingFlags.Public | BindingFlags.Static),
            GroupDragging = typeof(ItemMultiSelectHandler).GetProperty("IsGroupDragging",
                BindingFlags.Public | BindingFlags.Instance),
            Count = (MemberInfo)typeof(MachineryTabs).GetField("count", BindingFlags.Public | BindingFlags.Instance)
                ?? typeof(MachineryTabs).GetProperty("count", BindingFlags.Public | BindingFlags.Instance),
            NodeInventory = typeof(MachineryTabs).GetMethod("GetTabInventory", new[] { typeof(TreeNodeRender) }),
            IndexInventory = typeof(MachineryTabs).GetMethod("GetTabInventory", new[] { typeof(int) }),
            ParentMethods = typeof(TreeNodeRender).GetMethods(BindingFlags.Public | BindingFlags.Instance)
        };
        internal static bool GameShape()
        {
            TabHoverApi api = SharedApi();
            api.Single = typeof(ItemMouseDragHandler);
            api.SingleCurrent = typeof(ItemMouseDragHandler).GetField("current",
                BindingFlags.Public | BindingFlags.Static);
            api.SingleDragging = typeof(ItemMouseDragHandler).GetProperty("IsDraggingItem",
                BindingFlags.Public | BindingFlags.Instance);
            api.Selected = (MemberInfo)typeof(MachineryTabs).GetField("selected",
                BindingFlags.Public | BindingFlags.Instance)
                ?? typeof(MachineryTabs).GetProperty("selected", BindingFlags.Public | BindingFlags.Instance);
            api.Select = typeof(MachineryTabs).GetMethod("Select", new[] { typeof(int), typeof(bool) });
            return Fits(api) && RaycastShape();
        }
        internal static bool GameSharedShape() => SharedFits(SharedApi()) && RaycastShape();
        private static bool RaycastShape() =>
            typeof(EventSystem).GetMethod("RaycastAll", new[] { typeof(PointerEventData),
                typeof(List<RaycastResult>) }) is MethodInfo raycast
            && !raycast.IsStatic && raycast.ReturnType == typeof(void)
            && StaticProperty(typeof(EventSystem).GetProperty("current"), typeof(EventSystem))
            && typeof(PointerEventData).GetConstructor(new[] { typeof(EventSystem) }) != null
            && Readable(typeof(PointerEventData).GetProperty("position"), typeof(Vector2))
            && typeof(PointerEventData).GetProperty("position")?.GetSetMethod()?.IsStatic == false
            && Readable(typeof(RaycastResult).GetProperty("gameObject"), typeof(GameObject));
        private static bool StaticProperty(PropertyInfo property, Type value) => property?.PropertyType == value
            && property.GetIndexParameters().Length == 0 && property.GetGetMethod()?.IsStatic == true;
    }
}
