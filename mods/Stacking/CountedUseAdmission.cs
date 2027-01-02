using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Stacking
{
    internal static class CountedUseAdmission
    {
        [ThreadStatic] private static bool checkingUpgrade;

        internal static void Check(GameItem source, GameItem target, ref bool result)
        {
            if (!result || checkingUpgrade)
                return;
            bool counted = false;
            try
            {
                // Disassembly places the other weapons itself, even with new stacking switched off.
                if (WeaponStacks.Installed && Bridge.Active && UnitCandidate.IsStack(target)
                    && target.parentInventory != null && (source?.identifier == "screwdriver"
                        || source?.modifiedState?.IsTag(PrecisionToolHelper.PRECISION_TOOL_TAG) == true)
                    && WeaponStacks.IsWeapon(target))
                {
                    result = ContainerTargetDrop.RoomForDisassembly(source, target);
                    return;
                }
                if (!EngineRules.On && !NestedUseGuard.On())
                    return;
                bool fromStack = CountedStack(source), toStack = CountedStack(target);
                counted = fromStack || toStack;
                int sourceRest = fromStack ? RoomNeeded(source, target) : 0;
                // BeginTarget can split a plain target too. EndTarget places its rest before the source's.
                bool intoStack = toStack
                    || (UnitCandidate.IsStack(target) && WholeStack.IsRefurbishing(source, target))
                    || (sourceRest > 0 && target != source && (Runtime.Own || Bridge.SkipsUse(target))
                        && OneUnit.CanBegin(target)
                        && KeycardAbsorption.Disposable(source, target) != target);
                if (sourceRest <= 0 && !intoStack)
                    return;
                // A main-grid search can find the same cells in the stack's own container.
                var reserved = new List<SlotMarker>();
                GameItem refused;
                if (intoStack && !RestGuard.HasRoom(target, source, target.unitCount - 1, reserved))
                    refused = target;
                else if (sourceRest > 0 && !RestGuard.HasRoom(source, target, sourceRest, reserved)
                    && !PaysForUpgrade(source, target))
                    refused = source;
                else
                    return;
                result = false;
                StackRefusals.NoRoom(refused);
            }
            catch (Exception error)
            {
                if (counted)
                    result = false;
                Bridge.Fault("checking room for unused items", error, true, counted ? "Use refused." : null);
            }
        }

        private static bool CountedStack(GameItem item) => item != null && item.unitCount > 1
            && Rules.HasUseCount(item) && EngineRules.HasState(item);

        private static int RoomNeeded(GameItem source, GameItem target)
        {
            int unused = source.unitCount - 1;
            if (!ConsumesUnit(source, target))
                return unused;
            if (Runtime.Own || Bridge.SkipsUse(source))
                return 0; // OneUnit leaves the unused units in place.
            // Economy recreates them. Ask for the whole stack so the grid treats its current cells as
            // vacant. A lower limit since the stack was made can leave some units needing another place.
            var freed = source.parentInventory?.TryInventorySlot(source, source.unitCount,
                source.modifiedShape, source.modifiedState);
            return unused - Math.Clamp(freed?.numTransfer ?? 0, 0, unused);
        }

        private static bool ConsumesUnit(GameItem source, GameItem target)
        {
            TagSystem tags = source.modifiedState;
            if (Rules.StoredTag(tags, UseCountHelper.USE_COUNT_DESTROY_ON_EMPTY_BOOL)?.GetBool() != true)
                return false;
            int uses = source.ReadTagInt(Rules.UsesLeftTag);
            if (uses == 1)
                return true;
            // InitUseCountItem pours as many uses as fit and destroys the source if it empties.
            return uses > 1 && target != null && GameShape.PourReady
                && Rules.StoredTag(tags, UseCountHelper.USE_COUNT_TRANSFERABLE_BOOL)?.GetBool() == true
                && UseCountHelper.CanPourInto(source, target) && GeneralHelper.IsItemOwned(source, target)
                && uses <= target.ReadTagInt(UseCountHelper.MAX_USE_COUNT_INT) - target.ReadTagInt(Rules.UsesLeftTag);
        }

        private static bool PaysForUpgrade(GameItem source, GameItem target)
        {
            if (target == null)
                return false;
            checkingUpgrade = true;
            try
            {
                UpgradeDropTargets.Route route = UpgradeDropTargets.Find(source, target);
                // The mod's planner can accept a pair whose native handler takes precedence.
                return route != null && (route.OtherAllows == null || !route.OtherAllows()(source, target));
            }
            finally { checkingUpgrade = false; }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanTarget), new[] { typeof(GameItem) })]
    [HarmonyPriority(Priority.Last)]
    internal static class CountedTargetPatch
    {
        private static bool Prepare() => GameShape.CountedUseReady;
        private static void Postfix(GameItem __instance, GameItem __0, ref bool __result) =>
            CountedUseAdmission.Check(__instance, __0, ref __result);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.CanActivateSlotItem))]
    [HarmonyPriority(Priority.Last)]
    internal static class CountedActivationPatch
    {
        private static bool Prepare() => GameShape.CountedUseReady;
        private static void Postfix(GameItem __instance, ref bool __result) =>
            CountedUseAdmission.Check(__instance, null, ref __result);
    }
}
