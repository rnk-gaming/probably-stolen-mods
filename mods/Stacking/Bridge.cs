using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Stacking
{
    // Live answers for Station Economy's holder, capacity and refusal patches.
    internal static partial class Bridge
    {
        internal const string EconomyId = "suoer.stationeconomy";
        // Other mods of ours set this tag on grids that use machine bay stacking.
        internal const string StackPlaceTag = "RNK_STACK_PLACE_TAG";
        internal static string HarmonyId = "mod.rnk.stacking";
        internal static bool Active, Installed;
        private static bool gaveUp, running;
        [ThreadStatic] private static int sweepDepth;
        private static readonly HashSet<string> reported = new HashSet<string>();

        // Test boundaries are delegates so hot paths need no reflection or mod lookup.
        internal static Action<string> Log = text => Debug.LogWarning(text);
        internal static Func<bool> Running = () => ModHelper.IsModRunning(EconomyId);
        internal static Func<string, bool> Switch = key =>
            StackingMod.Switches.TryGetValue(key, out ConfigEntry<bool> entry)
                ? entry.Value : key != "item_ids_in_tooltips";
        internal static Func<string, int> Setting = key =>
            StackingMod.Limits.TryGetValue(key, out ConfigEntry<int> entry)
                ? entry.Value : key == "backpack_max" ? 5 : Rules.DefaultLimit(key);
        internal static Func<GameInventory, GameItem> Parent = inv => GraphUtils.FindParentType<GameItem>(inv);
        internal static Func<GameItem, bool> Owned = item => GeneralHelper.IsItemOwned(item);
        internal static Func<GameItem, bool> Backpack = item => item.IsTag("BACKPACK_TAG");
        internal static Func<GameItem, int> Upgrade = item =>
            item.GetTagReadonly("MACHINE_UPGRADES_STACKING_INT").GetInt();
        internal static Func<GameInventory, bool> Restricted = inv =>
            inv.maxSlotAmountItemFunc != null || inv.maxSlotAddItemFunc != null;
        internal static Func<bool> EconomyOn;
        internal static Func<GameInventory, bool> OkHolder;
        internal static Func<GameItem, bool> HasOwnRule;

        internal static void Reset()
        {
            UpgradeDropTargets.Reset();
            BackpackUpgrade.Reset();
            ForeignStackValue.Reset();
            EconomySwitchGuard.Reset();
            ConfirmationGuard.Reset();
            ShowcaseGuard.Reset();
            ShowcaseCountGuard.Reset();
            TypeGuard.Reset();
            AppraisalGuard.Reset();
            SplitLook.Reset();
            SortMerge.Reset();
            PackedMaterials.Reset();
            Later.Reset();
            MiddaySave.Disconnect();
            RestGuard.Reset();
            TargetGuard.Reset();
            NestedUseGuard.Reset();
            FaucetGuard.Reset();
            VarietyGuard.Reset();
            RequestGuard.Reset();
            BarterGuard.Reset();
            UnitSites.Reset();
            Active = Installed = gaveUp = running = StampInstalled = PairInstalled = false;
            sellerInstalled = false;
            sellerItems = default;
            pairA = pairB = null;
            pairKnown = false;
            pairEmpty = 0;
            sweepDepth = 0;
            EconomyOn = null;
            OkHolder = null;
            HasOwnRule = null;
            PackedUsableInstalled = packedUsableTried = false;
            gourdsInstalled = false;
            reported.Clear();
        }

        internal static void Report(string key, string message) =>
            PatchSupport.Report(reported, key, message, Log);

        internal static void Fault(string where, Exception error)
            => Fault(where, error, false);

        internal static void Fault(string where, Exception error, bool details, string consequence = null)
        {
            try
            {
                string outcome = consequence == null ? "; leaving the original answer." : ". " + consequence;
                Report(where, "a fault in " + where + outcome + " "
                    + (details ? error.ToString() : error.GetType().Name));
            }
            catch (Exception) { }
        }

        // Mod discovery happens during startup; slot questions read the cached decision.
        internal static bool On() => Active && Installed && running && Switch("enabled") && EconomyOn();

        // The harness creates bare inventories without initialising their tag dictionary.
        internal static bool IsTaggedPlace(GameInventory inventory) =>
            inventory.dict != null && inventory.IsTag(StackPlaceTag);

        internal static bool IsBackpack(GameInventory inventory)
        {
            if (!(inventory is GameGridInventory) || IsTaggedPlace(inventory))
                return false;
            GameItem parent = Parent(inventory);
            return parent != null && Backpack(parent);
        }

        internal static bool Extra(GameInventory inventory)
        {
            if (sweepDepth > 0 || !(inventory is GameGridInventory) || Restricted(inventory))
                return false;
            GameItem parent = Parent(inventory);
            if (parent == null || !Owned(parent))
                return false;
            if (PackedUsableInstalled
                && PackedMaterials.ToolHoldsPack(inventory, parent, MaxNumAddPatch.ItemFor(inventory)))
                return true;
            if (IsTaggedPlace(inventory))
                return Switch("machine_bays");
            if (Backpack(parent))
                return Switch("backpacks") && (!BackpackUpgrade.Needs(parent) || Upgrade(parent) >= 1);
            string group = Rules.ExtraPlace(parent.identifier);
            return group != null && Switch(group);
        }

        internal static void HolderPostfix(GameInventory __0, ref bool __result)
        {
            try
            {
                if (!__result && On() && Extra(__0))
                    __result = true;
            }
            catch (Exception error)
            {
                Fault("checking a holder", error);
            }
        }

        internal static void SweepPrefix(out int __state)
        {
            __state = sweepDepth;
            try
            {
                sweepDepth++;
            }
            catch (Exception error)
            {
                Fault("starting the sweep", error);
            }
        }

        // A void finalizer passes Economy's own exception on and restores nested sweeps.
        internal static void SweepFinalizer(int __state)
        {
            try
            {
                sweepDepth = __state;
            }
            catch (Exception error)
            {
                Fault("ending the sweep", error);
            }
        }

        internal static void Clamp(GameItem item, SlotMarker slot, ref int result)
        {
            try
            {
                bool? economyHolder = PackedMaterials.Capacity(item, slot, ref result);
                if (economyHolder == false || !On() || item == null || slot == null || slot.inventory == null
                    || HasOwnRule(item) || !(economyHolder ?? OkHolder(slot.inventory)))
                    return;
                GameItem target = slot.targetItem;
                if (target != null && HasOwnRule(target))
                    return;
                string category = PackedMaterials.LimitCategory(item);
                bool backpack = IsBackpack(slot.inventory);
                bool needsUpgrade = backpack && BackpackUpgrade.Needs(Parent(slot.inventory));
                int limit = backpack
                    ? Rules.BackpackLimit(Setting(category), Setting("backpack_max"),
                        needsUpgrade ? Upgrade(Parent(slot.inventory)) : 0, needsUpgrade)
                    : Rules.Limit(Setting(category), false, Setting("backpack_max"));
                result = Rules.Clamp(result, limit, target == null ? 0 : target.unitCount, target == null);
            }
            catch (Exception error)
            {
                Fault("limiting a stack", error);
            }
        }

        internal static void Refuse(GameItem item, ref bool result, bool request = false)
        {
            try
            {
                if (!request && BarterGuard.PaymentRefuses(item))
                {
                    result = false;
                    return;
                }
                if (request && RequestGuard.Bypass)
                    return;
                if (!request && BarterGuard.Bypass)
                    return;
                if (Runtime.Own)
                {
                    if (result && Switch("requests_refuse_stacks") && item != null && item.unitCount > 1)
                        result = false;
                    return;
                }
                if (result && On() && Switch("requests_refuse_stacks")
                    && item != null && item.unitCount > 1 && !HasOwnRule(item))
                    result = false;
            }
            catch (Exception error)
            {
                Fault("checking a request or barter", error);
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MaxNumAdd), new[] { typeof(SlotMarker) })]
    [HarmonyPriority(Priority.Last)]
    internal static class MaxNumAddPatch
    {
        [ThreadStatic] private static (GameInventory Inventory, GameItem Item) capacity;

        // Capacity knows the item being checked. The drag scope supplies it to Economy's feed.
        internal static GameItem ItemFor(GameInventory inventory) => capacity.Item == null
            ? ContainerTargetDrop.DragItem : ReferenceEquals(capacity.Inventory, inventory) ? capacity.Item : null;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(GameItem __instance, SlotMarker slot,
            out (GameInventory, GameItem) __state)
        {
            __state = capacity;
            capacity = (slot?.inventory, __instance);
        }

        private static void Finalizer((GameInventory, GameItem) __state) => capacity = __state;

        private static void Postfix(GameItem __instance, SlotMarker slot, ref int __result) =>
            Bridge.Clamp(__instance, slot, ref __result);
    }

    [HarmonyPatch(typeof(StoreRequest), nameof(StoreRequest.CanThisItemFillRequest))]
    internal static class RequestPatch
    {
        private static void Postfix(GameItem item, ref bool __result) => Bridge.Refuse(item, ref __result, true);
    }

    [HarmonyPatch(typeof(BarterCondition), nameof(BarterCondition.IsItemValid))]
    internal static class BarterPatch
    {
        private static void Postfix(GameItem gameItem, ref bool __result) => Bridge.Refuse(gameItem, ref __result);
    }
}
