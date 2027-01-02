using System;
using System.Collections.Generic;
using System.Reflection;

namespace Stacking
{
    // Counts belong to the item object, not to each member of a stack.
    internal static partial class PackedMaterials
    {
        internal const string Tag = "COMPACTED_MATERIAL_TAG";
        internal const string CountTag = "COMPACTED_MATERIAL_COUNT_INT";
        internal const string Category = "packed_materials";
        internal static bool Installed;
        internal static Func<GameInventory, GameItem, bool> Place = PlaceSeparate;
        internal static Func<GameInventory, GameItem, bool> PlaceInTool = (home, item) =>
            GraphUtils.TryAcceptAll(home, item) == 0 && item.parentInventory == home;
        [ThreadStatic] private static GameItem placing;
        [ThreadStatic] private static int extractionDepth;
        [ThreadStatic] private static PackChange current;
        private static readonly List<HeldPack> held = new List<HeldPack>();
        private static bool returning;
        private static Func<GameItem, GameItem, bool> canMerge;
        internal static bool Extracting => extractionDepth > 0;

        private sealed class HeldPack
        {
            internal GameItem Item;
            internal GameInventory Home;
        }

        internal sealed class PackChange
        {
            internal int ExtractionDepth;
            internal GameItem Original, Changed;
            internal GameItem Destination, ChangedDestination;
            internal GameGridInventory Intake;
            internal int OriginalCount, OriginalPieces;
            internal bool Separated, Detached;
            internal PackChange Outer;
        }

        private static bool Busy(GameItem item)
        {
            if (item == null)
                return false;
            for (PackChange change = current; change != null; change = change.Outer)
            {
                // TakeIn may move a whole full pack through the normal stack path.
                if (ReferenceEquals(item, change.Changed) && change.Intake != null && Full(item))
                    continue;
                if (ReferenceEquals(item, change.Original) || ReferenceEquals(item, change.Changed)
                    || ReferenceEquals(item, change.Destination) || ReferenceEquals(item, change.ChangedDestination))
                    return true;
            }
            return false;
        }

        internal static bool IsPack(GameItem item) => item != null && Bridge.TagOn(item.state, Tag);

        internal static int Pieces(GameItem item) => EngineRules.ComparisonTag(item.state, CountTag)?.GetInt() ?? 0;

        private static bool Full(GameItem item) => IsPack(item) && Pieces(item) == 20;

        internal static bool CanStack(GameItem item) => !IsPack(item)
            || (Installed && Bridge.Active && Bridge.Switch("enabled") && Bridge.Switch(Category) && Full(item));

        internal static string LimitCategory(GameItem item) => IsPack(item) ? Category : Rules.Category(item.itemTypes);

        internal static bool Changing(GameItem item) => Extracting || Busy(item)
            || (placing != null && ReferenceEquals(item, placing));

        internal static bool Pair(GameItem a, GameItem b)
        {
            if (Changing(a) || Changing(b) || Rules.NightRunSpends(a) || Rules.NightRunSpends(b))
                return false;
            if (Runtime.Mode == StackMode.Economy && !WeaponStacks.Pair(a, b))
                return false;
            if (!IsPack(a) && !IsPack(b))
                return true;
            return CanStack(a) && CanStack(b) && Full(a) && Full(b)
                && EngineRules.Difference(a, b) == null;
        }

        // The game's MayStack is also where Economy adds its stacking answer.
        internal static void MayStackPostfix(GameItem __instance, GameItem __0, ref bool __result)
        {
            try
            {
                if (__result && Bridge.Active
                    && (!Pair(__instance, __0) || AppraisalGuard.KeepsApart(__instance, __0)))
                    __result = false;
                if (__result && Bridge.Active && FurnaceOutputPatch.Defer(__instance, __0))
                {
                    __result = false;
                    return;
                }
                if (__result && UseCountTransfer.FullGroupPair(__0, __instance))
                {
                    if (ContainerTargetDrop.GroupSource(__0))
                        StackRefusals.Full(__instance);
                    else
                        __result = false;
                    return;
                }
            }
            catch (Exception error)
            {
                Bridge.Fault("checking material packs", error);
            }
            if (!__result)
                StackRefusals.Observe(__instance, __0);
        }

        // Return any Economy holder decision so the bridge can reuse it for the same slot.
        internal static bool? Capacity(GameItem item, SlotMarker slot, ref int result)
        {
            ReturnHeld();
            if (!Bridge.Active || item == null || slot?.inventory == null)
                return null;
            int singleRoom = slot.targetItem == null ? 1 : 0;
            if (Extracting)
                result = Math.Min(result, singleRoom);
            if (!IsPack(item))
                return null;

            bool canStack = CanStack(item);
            bool? economyHolder = null;
            if (canStack && !EngineRules.HoldsStacks(slot.inventory, Runtime.Own ? item : null))
                economyHolder = EconomyHoldsStacks(slot.inventory);
            if (!canStack || economyHolder == false)
                result = Math.Min(result, singleRoom);
            else
                result = Rules.Clamp(result, Bridge.Setting(Category),
                    slot.targetItem?.unitCount ?? 0, slot.targetItem == null);
            return economyHolder;
        }

        private static bool EconomyHoldsStacks(GameInventory inventory)
        {
            try
            {
                return Bridge.On() && (Bridge.OkHolder?.Invoke(inventory) ?? false);
            }
            catch (Exception error)
            {
                Bridge.Fault("asking Station Economy where packs stack", error, true);
                return false;
            }
        }

        private static bool ChangePrefix(MethodBase __originalMethod, object[] __args, out PackChange __state)
        {
            __state = null;
            try
            {
                __state = new PackChange { ExtractionDepth = extractionDepth, Outer = current };
                if (!Installed)
                    return true;
                ReturnHeld();
                if (__originalMethod.Name == "TakeOneOut")
                {
                    if (Extracting)
                        return false;
                    extractionDepth++;
                }
                int index = __originalMethod.Name == "TakeIn" || __originalMethod.Name == "AddLooseTo" ? 1 : 0;
                GameItem pack = __args[index] as GameItem;
                if (!IsPack(pack))
                    return true;
                if (__originalMethod.Name == "AddLooseTo" && Full(pack))
                    return true;
                __state.Original = __state.Changed = pack;
                current = __state;
                GameGridInventory intake = __originalMethod.Name == "TakeIn" && __args[0] is GameItem tool
                    && KindForPack?.Invoke(tool, pack) != null ? CompactorGrid(tool) : null;
                if (intake != null && ReferenceEquals(pack.parentInventory, intake) && pack.unitCount > 1)
                    return false;
                if (!PrepareChange(__state, intake, __originalMethod.Name == "ConsumeUnit"))
                    return false;
                __args[index] = __state.Changed;
                TargetFrames.ChangedSource(pack, __state.Changed);
                return true;
            }
            catch (Exception error)
            {
                Bridge.Fault("separating a material pack before use", error);
                // Continuing here would apply the change to the shared count.
                return false;
            }
        }

        private static bool PrepareChange(PackChange change, GameGridInventory intake, bool consume)
        {
            GameItem pack = change.Original;
            change.OriginalCount = pack.unitCount;
            if (change.OriginalCount > 1)
            {
                change.OriginalPieces = Pieces(pack);
                change.Detached = MovesFullPack(intake, pack, change.OriginalPieces);
                if (change.Detached && !CanDetach(pack))
                    return false;
                GameItem single = Separate(pack, consume, ref change.Separated,
                    extractInTool: Extracting && OwnedToolGrid(pack.parentInventory), detached: change.Detached);
                if (single == null)
                    return false;
                change.Changed = single;
            }
            change.Intake = intake;
            return true;
        }

        private static bool MergePrefix(ref GameItem __0, ref GameItem __1, out PackChange __state)
        {
            __state = null;
            if (!Installed || __0 == null || __1 == null || (__0.unitCount <= 1 && __1.unitCount <= 1))
                return true;

            // Use the game's ownership, kind and capacity questions before moving either pack.
            if (!canMerge(__0, __1))
                return false;

            try
            {
                if (Busy(__0) || Busy(__1))
                    return false;
                __state = new PackChange
                {
                    ExtractionDepth = extractionDepth,
                    Outer = current,
                    Original = __0,
                    Destination = __1
                };
                current = __state;
                if (!SplitMergePack(ref __0, ref __state.Changed, ref __state.Separated)
                    || !SplitMergePack(ref __1, ref __state.ChangedDestination, ref __state.Separated))
                    return false;
                TargetFrames.ChangedSource(__state.Original, __0);
                return true;
            }
            catch (Exception error)
            {
                bool separated = __state?.Separated == true;
                Bridge.Fault("separating compacted materials for a merge", error, separated,
                    separated ? "Merge stopped and placed materials retained." : null);
                return !separated;
            }
        }

        private static bool SplitMergePack(ref GameItem pack, ref GameItem changed, ref bool separated)
        {
            changed = pack.unitCount > 1 ? Separate(pack, false, ref separated) : pack;
            if (changed == null)
                return false;
            pack = changed;
            return true;
        }

        // A void finalizer restores nested state and leaves the game's exception intact.
        private static void ChangeFinalizer(PackChange __state)
        {
            if (__state == null)
                return;
            extractionDepth = __state.ExtractionDepth;
            current = __state.Outer;
            try
            {
                if (__state.Intake != null && __state.Separated)
                    FinishTakeIn(__state);
            }
            catch (Exception error)
            {
                Bridge.Fault("finishing a compacted pack transfer", error, true, "The transfer has stopped.");
            }
            if (IsHeld(__state.Changed))
                RememberHeld();
        }

        private static GameItem Separate(GameItem stack, bool consume, ref bool separated, bool extractInTool = false,
            bool detached = false)
        {
            int count = stack.unitCount;
            var before = new UnitState(stack, true);
            GameItem single = null, outer = placing;
            try
            {
                single = OneUnit.Split(stack, 1);
                if (single == null || ReferenceEquals(single, stack) || single.parentInventory != null
                    || single.unitCount != 1 || stack.unitCount != count - 1 || single.identifier != stack.identifier)
                    throw new InvalidOperationException("A material pack split did not preserve its units.");
                before.Apply(single);
                if (detached)
                {
                    separated = true;
                    return single;
                }
                placing = single;
                var place = extractInTool ? PlaceInTool : Place;
                if (place(stack.parentInventory, single) && single.parentInventory != null)
                {
                    Runtime.Redraw(stack);
                    return single;
                }
                if (consume)
                {
                    // ConsumeInput has already credited the machine. It ignores the
                    // ConsumeUnit result, so refusing here would give a free unit.
                    held.Add(new HeldPack { Item = single, Home = stack.parentInventory });
                    ReportHeld(stack);
                    return single;
                }
                return null;
            }
            finally
            {
                placing = outer;
                // Placement is non-destructive. No room means no change, with the
                // untouched unit returned rather than discarded by the shop spill.
                if (detached && separated || single != null && !ReferenceEquals(single, stack)
                    && (single.parentInventory != null || IsHeld(single)))
                    separated = true;
                else
                {
                    if (single != null && !ReferenceEquals(single, stack))
                        single.unitCount = 0;
                    stack.unitCount = count;
                }
            }
        }

        private static bool DestroyPrefix(GameItemElement __instance) =>
            (!ReferenceEquals(__instance, placing) && !IsHeld(__instance)) || __instance.parentInventory != null;

        private static bool IsHeld(GameItem item)
        {
            foreach (HeldPack pack in held)
                if (ReferenceEquals(pack.Item, item))
                    return true;
            return false;
        }

        private static void ReportHeld(GameItem stack)
        {
            try
            {
                Bridge.Report("held material pack", "a machine used one unit from a stack of packs with no room "
                    + "for the changed pack; its remaining units are held until a place is available.");
            }
            catch (Exception error) { Bridge.Fault("reporting a held material pack", error); }
            try
            { Runtime.Redraw(stack); }
            catch (Exception error) { Bridge.Fault("redrawing a stack after machine input", error); }
        }

        private static void ReturnHeld()
        {
            if (returning || archiving || held.Count == 0)
                return;
            GameItem outer = placing;
            int before = held.Count;
            returning = true;
            try
            {
                for (int i = held.Count - 1; i >= 0; i--)
                {
                    HeldPack pack = held[i];
                    placing = pack.Item;
                    if (pack.Item.parentInventory != null || (Place(pack.Home, pack.Item)
                        && pack.Item.parentInventory != null))
                        held.RemoveAt(i);
                }
            }
            catch (Exception error) { Bridge.Fault("placing a held material pack", error); }
            finally
            {
                placing = outer;
                returning = false;
                if (held.Count != before)
                    RememberHeld();
            }
        }

        private static bool PlaceSeparate(GameInventory home, GameItem item)
        {
            // Use the game's own spill, including hoppers. DestroyPrefix keeps an
            // unplaced split alive so Separate can return it when every place is full.
            if (home == null)
                GraphUtils.EmporiumTryAdd(item);
            else
                GraphUtils.EmporiumTryAdd(home, item);
            return item.parentInventory != null;
        }
    }
}
