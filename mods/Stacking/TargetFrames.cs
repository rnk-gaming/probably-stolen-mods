using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Stacking
{
    // One scope for the nested game calls, the Economy snapshots and the repeat.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.Target), new[] { typeof(GameItem) })]
    internal static class TargetFrames
    {
        [ThreadStatic] internal static Frame Current;

        internal sealed class Snapshot
        {
            internal object Value;
            internal GameItem Item, Rest;
            internal long UnitValue;
            internal List<ItemFeature> Features;
            internal bool Settled, Deferred, Suppress;
        }

        internal sealed class Frame
        {
            internal Frame Outer;
            internal GameItem Source, Target, ActualSource;
            internal int TargetCount, UsesBefore;
            internal bool Unknown, Compactor, TookPack, Refurbish, Pour, BulkSource;
            internal bool UsesSupply => Pour || BulkSource;
            internal long Supply, PlayerUnits;
            internal Use OwnSource, OwnTarget;
            internal int Fill;
            internal List<Snapshot> Snapshots, Withheld;
            internal List<GameItem> Created;
            internal List<(GameItem From, GameItem Part)> PourSplits;
        }

        private static bool Prepare() => GameShape.Ready;

        // Before Economy's prefix, including when this mod was registered first.
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First + 100)]
        internal static void Enter(GameItem __instance, GameItem targetItem, out Frame __state)
        {
            __state = null;
            try
            {
                bool follow = Runtime.Own || NestedUseGuard.On();
                if (!follow && !PackedMaterialFill.Enabled && !NestedUseGuard.TrackWeapon(targetItem)
                    && !NestedUseGuard.TrackWeapon(__instance))
                    return;
                __state = new Frame
                {
                    Outer = Current,
                    Source = __instance,
                    Target = targetItem,
                    Unknown = !follow || Current?.Unknown == true,
                    Fill = PackedMaterialFill.Begin()
                };
                __state.TargetCount = targetItem?.unitCount ?? 0;
                __state.Refurbish = follow && !Runtime.Own && __state.TargetCount == 1
                    && WholeStack.IsRefurbishing(__instance, targetItem);
                if (follow && __state.TargetCount == 1 && WholeStack.Pourable(__instance, targetItem))
                {
                    __state.Pour = true;
                    __state.UsesBefore = Rules.UsesLeft(targetItem);
                }
                __state.BulkSource = follow && !Runtime.Own && __state.TargetCount == 1 && !__state.Pour
                    && NestedUseGuard.RepeatMaterial(__instance, targetItem);
                if (follow && (__state.TargetCount > 1 || __state.Refurbish || __state.UsesSupply))
                {
                    __state.Supply = TargetStackRepeat.Units(__instance);
                    if (Current == null && __state.Supply > 0 && (__state.UsesSupply || !ContainerTargetDrop.GroupDrop))
                    {
                        // A group or direct use on a single target offers the whole supply.
                        int held = ContainerTargetDrop.GroupDrop ? WholeStack.NotDragged : WholeStack.Held(__instance);
                        if (held > 0)
                            __state.PlayerUnits = __state.Supply / __instance.unitCount
                                * Math.Min(held, __instance.unitCount);
                        else if (held == WholeStack.NotDragged
                            && (__state.UsesSupply || WholeStack.Selected(__instance)))
                            __state.PlayerUnits = __state.Supply;
                        if (__state.TargetCount > 1 && __state.PlayerUnits > 0)
                            __state.Compactor = PackedMaterials.CompactorTarget(__instance, targetItem);
                    }
                }
                // A temporary unit created by UseUnitOn is an input, not an unplaced result.
                for (Frame frame = Current; frame != null; frame = frame.Outer)
                    frame.Created?.Remove(__instance);
                Current = __state;
            }
            catch (Exception error)
            {
                __state ??= new Frame { Outer = Current };
                __state.Unknown = true;
                Current = __state;
                Bridge.Fault("following a target use", error);
            }
        }

        // After own-engine settlement. Preserve the original exception, including on a repeated use.
        [HarmonyFinalizer]
        [HarmonyPriority(Priority.Last)]
        internal static Exception Leave(Frame __state, Exception __exception)
        {
            if (__state == null)
                return __exception;
            try
            {
                __exception = NestedUseGuard.Finish(__state, __exception);
                if (__state.Outer != null && __state.Created != null)
                    (__state.Outer.Created ??= new List<GameItem>()).AddRange(__state.Created);
            }
            catch (Exception error) { Bridge.Fault("following a target use", error); }
            finally { Current = __state.Outer; }
            PackedMaterialFill.Leave(__state.Fill, __exception);
            if (__state.Unknown)
                return __exception;
            try
            {
                TargetStackRepeat.Observe(__state);
                if (__exception == null && __state.Outer == null)
                    return TargetStackRepeat.Run(__state);
            }
            catch (Exception error) { Bridge.Fault("following a target use", error); }
            return __exception;
        }

        internal static void Created(GameItem item)
        {
            if (Current != null && item != null)
                (Current.Created ??= new List<GameItem>()).Add(item);
        }

        internal static void OwnTarget(GameItem target, Use use)
        {
            if (Current != null && ReferenceEquals(Current.Target, target))
                Current.OwnTarget = use;
        }

        internal static void ChangedSource(GameItem original, GameItem changed)
        {
            for (Frame frame = Current; frame != null; frame = frame.Outer)
                if (ReferenceEquals(frame.Source, original))
                {
                    frame.ActualSource = changed;
                    return;
                }
        }

        internal static void PackTaken(GameItem original, GameItem pack, bool taken, bool spent)
        {
            Frame frame = Current;
            if (frame == null || !ReferenceEquals(frame.Target, original))
                return;
            frame.TookPack = taken;
            if (spent)
                frame.Created?.Remove(pack);
            ForgetConsumedStack(original);
        }

        internal static Snapshot Find(object value)
        {
            for (Frame frame = Current; frame != null; frame = frame.Outer)
            {
                if (frame.Snapshots == null)
                    continue;
                foreach (Snapshot snapshot in frame.Snapshots)
                    if (ReferenceEquals(snapshot.Value, value))
                        return snapshot;
            }
            return null;
        }

        // Economy must not replace units we already credited or placed ourselves.
        internal static void ForgetConsumedStack(GameItem item)
        {
            for (Frame frame = Current; frame != null; frame = frame.Outer)
            {
                if (frame.Snapshots == null)
                    continue;
                foreach (Snapshot snapshot in frame.Snapshots)
                {
                    if (!ReferenceEquals(snapshot.Item, item) || snapshot.Settled)
                        continue;
                    snapshot.Settled = true;
                    snapshot.Suppress = true;
                }
            }
        }
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.ActivateSlotItem))]
    internal static class ActivationFrames
    {
        private static bool Prepare() => GameShape.Ready;

        [HarmonyPriority(Priority.First + 100)]
        private static void Prefix(GameItem __instance, out TargetFrames.Frame __state)
        {
            __state = null;
            try
            {
                if (!NestedUseGuard.On() || __instance.unitCount < 2 || !Rules.HasUseCount(__instance))
                    return;
                __state = new TargetFrames.Frame { Outer = TargetFrames.Current, Source = __instance };
                TargetFrames.Current = __state;
            }
            catch (Exception error) { Bridge.Fault("following activation of a stack", error); }
        }

        [HarmonyPriority(Priority.Last)]
        private static Exception Finalizer(TargetFrames.Frame __state, Exception __exception)
        {
            if (__state == null)
                return __exception;
            try
            { return NestedUseGuard.Finish(__state, __exception); }
            catch (Exception error) { Bridge.Fault("following activation of a stack", error); }
            finally { TargetFrames.Current = __state.Outer; }
            return __exception;
        }
    }
}
