using System;
using System.Collections.Generic;
using System.Reflection;

namespace Backpacks
{
    internal sealed class TabDragApi
    {
        internal Type Owner;
        internal MethodInfo End, Restore, ClearTarget, ClearSelection;
        internal FieldInfo CurrentItem, Amount, LastItem, Inventory, Items, State;
        internal object Idle;
    }

    internal static class TabDragShape
    {
        internal const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags
            .DeclaredOnly;
        private static bool Field(FieldInfo field, Type owner, Type value, bool readOnly = false) => field != null
            && field.DeclaringType == owner && field.IsPrivate && !field.IsStatic && field.FieldType == value
            && field.IsInitOnly == readOnly;

        internal static bool Method(MethodInfo method, Type result, bool isPublic, bool isStatic, params Type[] args) =>
            GameShape.Method(method, result, isPublic, isStatic, args);
        private static bool End(TabDragApi api, params Type[] args) => api.End?.DeclaringType == api.Owner
            && Method(api.End, typeof(void), false, false, args);
        internal static bool SingleFits(TabDragApi api) => End(api, typeof(bool))
            && Field(api.CurrentItem, api.Owner, typeof(GameItemElement))
            && Field(api.Amount, api.Owner, typeof(int)) && Field(api.LastItem, api.Owner, typeof(GameItem))
            && Field(api.Inventory, api.Owner, typeof(GameInventory));
        internal static bool GroupFits(TabDragApi api) => End(api)
            && Field(api.Items, api.Owner, typeof(List<GameItemElement>), true)
            && api.State != null && api.State.FieldType.IsEnum && api.State.FieldType.IsNestedPrivate
            && api.State.FieldType.DeclaringType == api.Owner && Field(api.State, api.Owner, api.State.FieldType)
            && api.Idle != null && api.State.FieldType.IsInstanceOfType(api.Idle) && Convert.ToInt64(api.Idle) == 0
            && Enum.GetName(api.State.FieldType, api.Idle) == "Idle"
            && api.Restore?.DeclaringType == api.Owner && Method(api.Restore, typeof(void), false, false)
            && api.ClearTarget?.DeclaringType == api.Owner && Method(api.ClearTarget, typeof(void), false, false)
            && api.ClearSelection?.DeclaringType == api.Owner && Method(api.ClearSelection, typeof(void), false, false);
        internal static TabDragApi SingleApi() => new TabDragApi
        {
            Owner = typeof(ItemMouseDragHandler),
            End = typeof(ItemMouseDragHandler).GetMethod("EndDrag", Private, null, new[] { typeof(bool) }, null),
            CurrentItem = typeof(ItemMouseDragHandler).GetField("currentItem", Private),
            Amount = typeof(ItemMouseDragHandler).GetField("currentRemove", Private),
            LastItem = typeof(ItemMouseDragHandler).GetField("lastItem", Private),
            Inventory = typeof(ItemMouseDragHandler).GetField("lastInventory", Private)
        };
        internal static TabDragApi GroupApi()
        {
            FieldInfo state = typeof(ItemMultiSelectHandler).GetField("state", Private);
            Type stateType = state?.FieldType;
            return new TabDragApi
            {
                Owner = typeof(ItemMultiSelectHandler),
                End = typeof(ItemMultiSelectHandler).GetMethod("EndGroupDrag", Private, null, Type.EmptyTypes, null),
                Items = typeof(ItemMultiSelectHandler).GetField("selectedItems", Private),
                State = state,
                Idle = stateType != null && stateType.IsEnum && Enum.IsDefined(stateType,
                    "Idle") ? Enum.Parse(stateType, "Idle") : null,
                Restore = typeof(ItemMultiSelectHandler).GetMethod("RestoreGhosts", Private, null, Type.EmptyTypes,
                    null),
                ClearTarget = typeof(ItemMultiSelectHandler).GetMethod("ClearDropTarget", Private, null,
                    Type.EmptyTypes, null),
                ClearSelection = typeof(ItemMultiSelectHandler).GetMethod("ClearSelection", Private, null,
                    Type.EmptyTypes, null)
            };
        }
        internal static bool TransferFits() =>
            Method(typeof(GameItemElement).GetMethod("MayRemove", Type.EmptyTypes), typeof(bool), true, false)
            && Method(typeof(GameItemElement).GetMethod("MaxNumRemove", Type.EmptyTypes), typeof(int), true, false)
            && Method(typeof(GameItemElement).GetMethod("IsDestroyed", Type.EmptyTypes), typeof(bool), true, false)
            && Method(typeof(GeneralHelper).GetMethod("MayPlayerInsertInto", new[] { typeof(GameInventory) }),
                typeof(bool), true, true, typeof(GameInventory))
            && Method(typeof(GraphUtils).GetMethod("TryAcceptAll", new[] { typeof(GraphNodeStorage), typeof(GameItem),
                typeof(int) }),
                typeof(int), true, true, typeof(GraphNodeStorage), typeof(GameItem), typeof(int))
            && Readable((MemberInfo)typeof(GameItemElement).GetField("parentInventory",
                BindingFlags.Public | BindingFlags.Instance)
                ?? typeof(GameItemElement).GetProperty("parentInventory", BindingFlags.Public | BindingFlags.Instance),
                    typeof(GameInventory));

        private static bool Readable(MemberInfo member, Type value) => GameShape.Readable(member, value);
    }
}
