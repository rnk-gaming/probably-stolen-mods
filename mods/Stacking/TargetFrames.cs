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
            internal bool Settled, Deferred, Suppress;
        }

        internal sealed class Frame
        {
            internal Frame Outer;
            internal GameItem Source, Target, ActualSource;
            internal int TargetCount;
            internal bool Unknown, Compactor, TookPack;
            internal long Supply, PlayerUnits;
            internal Use OwnTarget;
            internal int Fill;
            internal List<Snapshot> Snapshots, Withheld;
            internal List<GameItem> Created;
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
                if (!follow && !PackedMaterialFill.Enabled)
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
                if (follow && __state.TargetCount > 1)
                {
                    __state.Supply = TargetStackRepeat.Units(__instance);
                    if (Current == null && __state.Supply > 0 && !ContainerTargetDrop.GroupDrop)
                    {
                        int held = WholeStack.Held(__instance);
                        if (held > 0)
                            __state.PlayerUnits = __state.Supply / __instance.unitCount
                                * Math.Min(held, __instance.unitCount);
                        else if (held == WholeStack.NotDragged && WholeStack.Selected(__instance))
                            __state.PlayerUnits = __state.Supply;
                        if (__state.PlayerUnits > 0)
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

        // Economy's snapshot would return already credited cards as unused after the game returns.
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
}
