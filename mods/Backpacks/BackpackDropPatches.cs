using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Backpacks
{
    [HarmonyPatch]
    internal static class BackpackSingleDropUpgradePatch
    {
        private static bool report;

        private static MethodBase TargetMethod() => AccessTools.Method(typeof(ItemMouseDragHandler), "EndDrag",
            new[] { typeof(bool) });

        private static bool Prepare()
        {
            try
            {
                if (!GameShape.Method((MethodInfo)TargetMethod(), typeof(void), false, false, typeof(bool))
                    || AccessTools.Field(typeof(ItemMouseDragHandler),
                        "currentItem")?.FieldType != typeof(GameItemElement)
                    || AccessTools.Field(typeof(ItemMouseDragHandler), "lastItem")?.FieldType != typeof(GameItem)
                    || AccessTools.Field(typeof(ItemMouseDragHandler), "currentRemove")?.FieldType != typeof(int))
                    throw new InvalidOperationException("Single drag method or fields differ");
            }
            catch (Exception error)
            {
                Storage.Fault("single backpack drop shape", error);
                return false;
            }
            report = DropEnding.Prepare(DropEnding.SingleFits);
            return true;
        }

        internal static Func<GameItem, int, bool> Whole = (item, dragged) => item == null || dragged >= item.unitCount;

        private static void Prefix(bool cancelled, GameItemElement ___currentItem, GameItem ___lastItem,
            int ___currentRemove, out Drops.Drop __state)
        {
            bool whole = true;
            try
            {
                whole = Whole(___currentItem, ___currentRemove);
            }
            catch (Exception error)
            {
                Storage.Fault("reading the dragged amount", error);
            }
            __state = Drops.Begin(___lastItem, new GameItem[] { ___currentItem }, cancelled, whole);
            __state.SingleSource = ___currentItem;
            if (report)
                __state.Reporting = DropEnding.Begin(cancelled, ___currentItem, ___lastItem, ___currentRemove);
        }

        private static void Postfix(Drops.Drop __state, bool __runOriginal)
        {
            if (__state != null)
                __state.OriginalRan = __runOriginal;
        }

        private static Exception Finalizer(Drops.Drop __state, Exception __exception) => Drops.Finish(__state,
            __exception);
    }

    [HarmonyPatch]
    internal static class BackpackGroupDropUpgradePatch
    {
        private static bool report;

        private static MethodBase TargetMethod() => AccessTools.Method(typeof(ItemMultiSelectHandler), "EndGroupDrag",
            Type.EmptyTypes);

        private static bool Prepare()
        {
            try
            {
                if (!GameShape.Method((MethodInfo)TargetMethod(), typeof(void), false, false)
                    || AccessTools.Field(typeof(ItemMultiSelectHandler),
                        "selectedItems")?.FieldType != typeof(List<GameItemElement>))
                    throw new InvalidOperationException("Group drag method or fields differ");
            }
            catch (Exception error)
            {
                Storage.Fault("group backpack drop shape", error);
                return false;
            }
            report = DropEnding.Prepare(DropEnding.GroupFits);
            return true;
        }

        private static void Prefix(List<GameItemElement> ___selectedItems, out Drops.Drop __state)
        {
            // Install the frame before a raycast can fail, so a nested drag cannot
            // accidentally inherit its parent's target suppression.
            __state = Drops.Begin(null, null, false);
            try
            {
                GameItem target = Drops.GroupTarget();
                Drops.Drop captured = Drops.Begin(target, ___selectedItems, false);
                captured.Previous = __state.Previous;
                __state = captured;
                if (report)
                    captured.Reporting = DropEnding.BeginGroup(___selectedItems, () => target);
            }
            catch (Exception error)
            {
                Storage.Fault("capturing group backpack drop", error);
            }
        }

        private static void Postfix(Drops.Drop __state, bool __runOriginal)
        {
            if (__state != null)
                __state.OriginalRan = __runOriginal;
        }

        private static Exception Finalizer(Drops.Drop __state, Exception __exception) => Drops.Finish(__state,
            __exception);
    }
}
