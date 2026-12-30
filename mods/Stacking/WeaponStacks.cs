using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    internal static class WeaponStacks
    {
        internal const int Limit = 5;
        internal static bool Installed;
        internal static Action<Harmony, MethodInfo, HarmonyMethod> PatchUnchecked =
            (owner, method, prefix) => owner.Patch(method, prefix: prefix);
        private static readonly ConditionalWeakTable<GameItem, Slots> slots = new();

        // The factory builds a fixed set of slots with the window. Read their live occupants
        // on every comparison, without traversing the window again on every drag frame.
        private sealed class Slots
        {
            internal PixelWindow Window;
            internal List<GameInventory> Inventories;
        }

        internal static bool IsWeapon(GameItem item) => item?.state?.IsTag(GunHelper.ADV_GUN_TAG) == true
            || item?.modifiedState?.IsTag(GunHelper.ADV_GUN_TAG) == true;

        internal static bool HasSlots(GameItem item) => item?.contentWindow != null && IsWeapon(item);

        internal static bool Service(GameItem item) => item?.state?.IsTag(GunHelper.SERVICE_GUN_TAG) == true
            || item?.modifiedState?.IsTag(GunHelper.SERVICE_GUN_TAG) == true;

        internal static string Refusal(GameItem item)
        {
            if (Service(item))
                return "a service weapon";
            if (!HasSlots(item))
                return null;
            if (!Installed || (Runtime.Mode == StackMode.Economy && !Bridge.WeaponGuardsReady))
                return "the weapon slot guard is unavailable";
            return SlotsEmpty(item) ? null : "a weapon part is fitted";
        }

        internal static bool CanStack(GameItem item) => IsWeapon(item) && Refusal(item) == null;

        internal static bool Pair(GameItem a, GameItem b)
        {
            if (!IsWeapon(a) && !IsWeapon(b))
                return !Service(a) && !Service(b);
            return CanStack(a) && CanStack(b) && EngineRules.Difference(a, b) == null;
        }

        internal static bool SlotsEmpty(GameItem item)
        {
            if (item.contentWindow == null)
                return true;
            Slots found = slots.GetOrCreateValue(item);
            if (!ReferenceEquals(found.Window, item.contentWindow))
            {
                found.Inventories = GraphUtils.FindChildrenType<GameInventory>(item);
                found.Window = item.contentWindow;
            }
            foreach (GameInventory inventory in found.Inventories)
                if (inventory is not GameSlotInventory slot || slot.childItem != null)
                    return false;
            return found.Inventories.Count > 0;
        }

        internal static void Install()
        {
            Harmony harmony = null;
            MethodInfo query = null, accept = null, direct = null, postfix = null, prefix = null, guard = null;
            Installed = false;
            try
            {
                query = AccessTools.Method(typeof(GameSlotInventory), "MayHaveValidInventorySlot",
                    new[] { typeof(GameItem) });
                accept = AccessTools.Method(typeof(SlotMarker), "TryAcceptOnce", new[] { typeof(int) });
                direct = AccessTools.Method(typeof(GameSlotInventory), "UncheckedAccept", new[] { typeof(GameItem) });
                if (!GameShape.Ready || !GameShape.CountedUseReady
                    || !MemberShape.Property(typeof(SaveManager).GetProperty("IsDecoding"), typeof(bool), true,
                        publicGetter: true, noIndex: true)
                    || !MemberShape.DeclaredMethod(direct, typeof(GameSlotInventory), "UncheckedAccept", false,
                        typeof(bool), typeof(GameItem))
                    || !MemberShape.DeclaredMethod(query, typeof(GameSlotInventory),
                        "MayHaveValidInventorySlot", false, typeof(bool), typeof(GameItem))
                    || !MemberShape.DeclaredMethod(accept, typeof(SlotMarker), "TryAcceptOnce", false,
                        typeof(int), typeof(int)))
                {
                    Bridge.Reject("weapon slots", "the game's slot checks changed. Weapons with slots stay apart.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                postfix = AccessTools.Method(typeof(WeaponStacks), nameof(QueryPostfix));
                prefix = AccessTools.Method(typeof(WeaponStacks), nameof(AcceptPrefix));
                guard = AccessTools.Method(typeof(WeaponStacks), nameof(UncheckedPrefix));
                harmony.Patch(query, postfix: new HarmonyMethod(postfix));
                harmony.Patch(accept, prefix: new HarmonyMethod(prefix) { priority = Priority.First });
                PatchUnchecked(harmony, direct, new HarmonyMethod(guard) { priority = Priority.First });
                WeaponDisassembly.Install(harmony);
                Installed = true;
            }
            catch (Exception error)
            {
                PatchSupport.Remove(harmony, direct, guard, "removing the unchecked weapon split", Bridge.Fault);
                PatchSupport.Remove(harmony, query, postfix, "removing the weapon query", Bridge.Fault);
                PatchSupport.Remove(harmony, accept, prefix, "removing the weapon split", Bridge.Fault);
                Bridge.Fault("connecting weapon slots", error, true, "Weapons with slots stay apart.");
            }
        }

        private static GameItem Stack(GameSlotInventory slot)
        {
            if (!Installed || !Bridge.Active || SaveManager.IsDecoding)
                return null;
            GameItem parent = slot.GetParentItem();
            return UnitCandidate.IsStack(parent) && IsWeapon(parent) ? parent : null;
        }

        private static void QueryPostfix(GameSlotInventory __instance, GameItem __0, ref bool __result)
        {
            try
            {
                if (__result && Stack(__instance) is GameItem weapon)
                    __result = __instance.childItem == null
                        && Reserve(weapon, __instance.GetIncompleteItemInventorySlot(__0)) != null;
            }
            catch (Exception error) { Bridge.Fault("checking room for a weapon part", error); }
        }

        // Run before the game expels the part, and before another prefix can take over the transfer.
        private static bool AcceptPrefix(SlotMarker __instance, int __0)
        {
            GameItem weapon;
            try
            {
                if (__instance.inventory is not GameSlotInventory slot || (weapon = Stack(slot)) == null)
                    return true;
                if (slot.childItem != null || __instance.targetItem != null || __instance.item == null
                    || __instance.itemGridShape == null || __instance.numTransfer <= 0 || __0 == 0
                    || __instance.item.MaxNumRemove() <= 0)
                    return false;
            }
            catch (Exception error)
            {
                Bridge.Fault("checking a weapon slot", error, true, "The part was not taken.");
                return false;
            }
            return Separate(weapon, __instance) != null;
        }

        // Editors and precise placement can bypass the marker. A refusal leaves the caller's item untouched.
        private static bool UncheckedPrefix(GameSlotInventory __instance, GameItem __0, ref bool __result)
        {
            GameItem weapon;
            SlotMarker fitting;
            __result = false;
            try
            {
                if (__0 == null || __0.parentInventory != null || (weapon = Stack(__instance)) == null)
                    return true;
                if (__instance.childItem != null)
                    return false;
                fitting = __instance.GetIncompleteItemInventorySlot(__0);
            }
            catch (Exception error)
            {
                Bridge.Fault("checking an unchecked weapon slot", error, true, "Fit refused.");
                return false;
            }
            return Separate(weapon, fitting) != null;
        }

        internal static bool RoomForDisassembly(GameItem stack) => Reserve(stack, null, report: false) != null;

        private static List<SlotMarker> Reserve(GameItem stack, SlotMarker fitting, bool report = true)
        {
            var places = new List<SlotMarker>();
            if (fitting != null)
            {
                GameItem part = fitting.item;
                var (partShape, slotShape) = part.GetParentShapeModifier(stack, fitting,
                    part.modifiedShape, part.modifiedState);
                if (partShape != null || slotShape != null)
                {
                    var (shape, _, _, _) = stack.ComputeModifiedShapeState(partShape, slotShape, null, null, part);
                    places.Add(new SlotMarker { inventory = stack.parentInventory, itemGridShape = shape });
                }
            }
            if (RestGuard.HasRoom(stack, fitting?.item, stack.unitCount - 1, places, direct: true))
                return places;
            if (report)
                StackRefusals.NoRoom(stack);
            return null;
        }

        internal sealed class Separation
        {
            internal GameItem Stack;
            internal int Total;
            internal int? Price;
            internal List<(GameItem Item, int Before, int Count, int? Price)> Moved;
        }

        internal static Separation Separate(GameItem stack, SlotMarker fitting)
        {
            bool placing = false;
            Separation split = null;
            try
            {
                var places = Reserve(stack, fitting);
                if (places == null)
                    return null;
                var use = new Use { Stack = stack, Before = new UnitState(stack, true) };
                foreach (SlotMarker place in places)
                {
                    int count = Math.Min(place.numTransfer, stack.unitCount - 1);
                    if (count <= 0)
                        continue;
                    int before = place.targetItem?.unitCount ?? 0;
                    int? price = PaidPrice.Read(place.targetItem);
                    // From the first split onwards every failure must undo the placements.
                    split ??= new Separation
                    {
                        Stack = stack,
                        Total = stack.unitCount,
                        Price = PaidPrice.Read(stack),
                        Moved = new(places.Count)
                    };
                    GameItem rest = SplitReserved(use, count);
                    // Before a merge the split itself still owns the units. Afterwards the neighbour does.
                    placing = true;
                    bool accepted;
                    try
                    { accepted = UseRest.PlaceReserved(rest, count, place); }
                    finally
                    {
                        if (place.targetItem != null && rest.unitCount == 0)
                        {
                            split.Moved.Add((place.targetItem, before, count, price));
                            DiscardEmpty(stack, rest);
                        }
                        else
                            split.Moved.Add((rest, 0, count, null));
                    }
                    placing = false;
                    if (!accepted)
                        throw new InvalidOperationException("The reserved place did not take the unused items.");
                }
                if (stack.unitCount == 1)
                    return split;
                throw new InvalidOperationException("The reserved places did not take the whole remainder.");
            }
            catch (Exception error)
            {
                if (split != null)
                    Undo(split);
                if (placing)
                    throw;
                // Even before the split, passing this known stack on would fit or equip the entire stack.
                Bridge.Fault("separating one item from a stack", error, true, "Stopped before taking the item.");
                return null;
            }
        }

        private static GameItem SplitReserved(Use use, int count)
        {
            int total = use.Stack.unitCount;
            GameItem rest = null;
            try
            {
                UseRest.Split(use, count, out rest);
                return rest;
            }
            catch
            {
                RestGuard.RestoreSplit(use.Stack, rest, total, 0, false, "weapon split");
                DiscardEmpty(use.Stack, rest);
                throw;
            }
        }

        // A merge empties the detached split without destroying its window. Preserve any placing error.
        private static void DiscardEmpty(GameItem stack, GameItem rest)
        {
            try
            {
                if (rest != null && rest != stack && rest.unitCount == 0 && rest.parentInventory == null)
                    OneUnit.Destroy(rest);
            }
            catch (Exception error) { Bridge.Fault("discarding an empty split", error, true); }
        }

        // A later offer can disappear after an earlier one was taken. Undo only the units we placed.
        internal static void Undo(Separation split)
        {
            GameItem stack = split.Stack;
            for (int i = split.Moved.Count - 1; i >= 0; i--)
            {
                var (item, before, count, price) = split.Moved[i];
                try
                {
                    if (item.unitCount != before + count)
                        throw new InvalidOperationException("The placed count changed during the split.");
                    if (before == 0)
                    {
                        try
                        { item.parentInventory?.Expel(item); }
                        finally
                        {
                            if (item.parentInventory == null)
                                OneUnit.ReturnUnused(stack, item);
                        }
                        if (item.parentInventory != null)
                            throw new InvalidOperationException("The inventory kept the split remainder.");
                    }
                    else
                    {
                        RestGuard.RestoreCount(item, before);
                        if (item.unitCount == before)
                        {
                            RestGuard.RestoreCount(stack, stack.unitCount + count);
                            PaidPrice.Set(item, price);
                        }
                        Runtime.Redraw(item);
                    }
                }
                catch (Exception error) { Bridge.Fault("undoing a weapon stack placement", error, true); }
            }
            try
            {
                if (stack.unitCount == split.Total)
                    PaidPrice.Set(stack, split.Price);
                Runtime.Redraw(stack);
            }
            catch (Exception error) { Bridge.Fault("redrawing a restored stack", error); }
        }
    }
}
