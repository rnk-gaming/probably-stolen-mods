using System;
using HarmonyLib;
using UnityEngine;

namespace Stacking
{
    // StartDrag checks highlights before the game sets its dragging flag. Drag asks again for the tooltip.
    [HarmonyPatch(typeof(ItemMouseDragHandler), "Drag", new[] { typeof(Vector3) })]
    internal static class PourDragPreview
    {
        [ThreadStatic] internal static GameItem Item;

        internal static bool Ready(string name, params Type[] args)
        {
            try
            {
                if (!GameShape.PourReady || !ContainerTargetDrop.Ready)
                    return false;
                var method = AccessTools.DeclaredMethod(typeof(ItemMouseDragHandler), name, args);
                if (PatchSupport.MethodFits(method, typeof(void), false, false, args))
                    return true;
                Bridge.Report("pour preview", "The game's drag methods have changed. A drag may show a blocked pour.");
            }
            catch (Exception error) { Bridge.Fault("checking the drag preview", error); }
            return false;
        }

        private static bool Prepare() => Ready("Drag", typeof(Vector3));

        internal static void Prefix(GameItemElement ___currentItem, out GameItem __state)
        {
            __state = Item;
            Item = ___currentItem;
        }

        internal static void Finalizer(GameItem __state) => Item = __state;
    }

    [HarmonyPatch(typeof(ItemMouseDragHandler), "StartDrag", new Type[0])]
    internal static class PourDragStart
    {
        private static bool Prepare() => PourDragPreview.Ready("StartDrag");
        private static void Prefix(GameItemElement ___currentItem, out GameItem __state)
        {
            ContainerTargetDrop.ClearWeaponRoom();
            PourDragPreview.Prefix(___currentItem, out __state);
        }
        private static void Finalizer(GameItem __state) => PourDragPreview.Finalizer(__state);
    }

    [HarmonyPatch(typeof(UseCountHelper), "CanPourInto", new[] { typeof(GameItem), typeof(GameItem) })]
    [HarmonyPriority(Priority.Last)]
    internal static class UseCountTransfer
    {
        private static bool Prepare() => GameShape.PourReady;

        private static void Postfix(GameItem __0, GameItem __1, ref bool __result)
        {
            try
            {
                if (!Bridge.Active || Runtime.Mode is not (StackMode.Own or StackMode.Economy) || __0 == null)
                    return;
                if (__0.unitCount < 1)
                {
                    __result = false;
                    return;
                }
                // Only the first attempt has a merge step. A pour can make the next two units equal.
                if (TargetStackRepeat.Repeating)
                    return;
                bool group = ContainerTargetDrop.GroupSource(__0);
                bool dropping = __0 == ContainerTargetDrop.DragItem || group;
                if ((!dropping && __0 != PourDragPreview.Item && !ContainerTargetDrop.GroupPreview(__0))
                    || __1?.parentInventory == null
                    || (!__result && !dropping) || !MergePair(__0, __1))
                    return;
                // Both drop paths try the merge first. Single-unit places still accept a pour.
                if (__1.unitCount <= 1 && __1.MaxNumAdd() <= 0)
                    return;
                __result = false;
                if (dropping && (group || ContainerTargetDrop.Unmoved(__1))
                    && __1.unitCount > 1 && __1.MaxNumAdd() <= 0)
                    StackRefusals.Full(__1);
            }
            catch (Exception error)
            {
                Bridge.Fault("checking a pour between items with uses left", error);
            }
        }

        // The group highlight accepts MayStack alone. At drop a yes skips the targeting question entirely.
        internal static bool FullGroupPair(GameItem source, GameItem target) =>
            Bridge.Active && target?.unitCount > 1 && source != null && !TargetStackRepeat.Repeating
            && (ContainerTargetDrop.GroupSource(source) || ContainerTargetDrop.GroupPreview(source))
            && Rules.StoredTag(source.modifiedState, UseCountHelper.USE_COUNT_TRANSFERABLE_BOOL)?.GetBool() == true
            && GameShape.PourReady && MergePair(source, target) && target.MaxNumAdd() <= 0;

        // Economy's MayStack refuses a full asking item before it even compares the pair.
        private static bool MergePair(GameItem source, GameItem target) =>
            source != target && source.identifier == target.identifier && Rules.HasUseCount(source)
            && Rules.HasUseCount(target) && GeneralHelper.IsItemOwned(source, target)
            && (Runtime.Own ? EngineRules.On && EngineRules.IsStackable(source) && EngineRules.IsStackable(target)
                : Bridge.On() && Bridge.PackedUsableInstalled && Bridge.EconomyAllowsUseCount(source)
                    && Bridge.EconomyAllowsUseCount(target) && Bridge.HasOwnRule?.Invoke(source) != true
                    && Bridge.HasOwnRule?.Invoke(target) != true)
            && !AppraisalGuard.KeepsApart(source, target) && PackedMaterials.Pair(source, target)
            && EngineRules.Difference(source, target) == null;
    }
}
