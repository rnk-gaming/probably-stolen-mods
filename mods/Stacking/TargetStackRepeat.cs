using System;

namespace Stacking
{
    // Repeat only after one unit of a target stack was taken or separated. A still
    // usable upgrade target belongs to the existing whole-source loops.
    internal static class TargetStackRepeat
    {
        internal static Func<GameItem, bool> Gone = ItemAccess.Gone;
        internal static Func<GameItem, GameItem, bool> Allowed =
            (source, target) => source.MayTarget(target) && source.CanTarget(target);
        internal static Action<GameItem, GameItem> Drop = (source, target) => source.Target(target);
        [ThreadStatic] private static bool running;
        [ThreadStatic] private static TargetFrames.Frame completed;

        internal static long Units(GameItem item)
        {
            if (ReferenceEquals(item, null) || Gone(item) || item.unitCount < 1)
                return 0;
            return PackedMaterials.IsPack(item)
                ? (long)item.unitCount
                    * (EngineRules.ComparisonTag(item.state, PackedMaterials.CountTag)?.GetInt() ?? 0)
                : item.unitCount;
        }

        internal static void Observe(TargetFrames.Frame frame)
        {
            if (!running)
                return;
            completed = frame;
        }

        internal static Exception Run(TargetFrames.Frame first)
        {
            if (running || first.TargetCount < 2 || first.PlayerUnits <= 0 || !Bridge.Switch("target_stack_repeat")
                || !(Runtime.Own ? EngineRules.On : NestedUseGuard.On()))
                return null;
            running = true;
            try
            {
                GameItem reserve = first.Source;
                TargetFrames.Frame previous = first;
                int rounds = first.TargetCount - 1;
                long budget = first.PlayerUnits;
                for (int round = 0; round < rounds; round++)
                {
                    GameItem rest = Remainder(previous, previous.Target);
                    long left = SourceLeft(previous, out GameItem source);
                    if (source == null && Units(reserve) > 0 && reserve.parentInventory != null)
                        source = reserve;
                    long used = Math.Max(0, previous.Supply - left);
                    budget -= used;
                    if (!TookOne(previous, rest) || source == null || used <= 0 || budget <= 0
                        || UnplacedResult(previous) || !Bridge.Switch("target_stack_repeat")
                        || !Allowed(source, rest))
                        break;
                    completed = null;
                    // An exception from the game's new use is passed back by the finalizer.
                    try
                    { Drop(source, rest); }
                    catch (Exception error) { return error; }
                    if (completed == null)
                        break;
                    previous = completed;
                }
            }
            catch (Exception error) { Bridge.Fault("using the rest of a target stack", error); }
            finally
            {
                running = false;
                completed = null;
            }
            return null;
        }

        private static bool UnplacedResult(TargetFrames.Frame frame)
        {
            if (frame.Created == null)
                return false;
            foreach (GameItem item in frame.Created)
                // A discarded live-count result also stops us. A normal merge has
                // transferred its count to another item and left this object empty.
                if (item.unitCount > 0 && item.parentInventory == null)
                    return true;
            return false;
        }

        private static GameItem Remainder(TargetFrames.Frame frame, GameItem item)
        {
            if (ReferenceEquals(item, frame.Target) && frame.OwnTarget != null)
            {
                Use use = frame.OwnTarget;
                return use.Rest ?? (use.Consumed && !use.Changed ? use.Stack : null);
            }
            if (frame.Snapshots != null)
                foreach (var snapshot in frame.Snapshots)
                    if (ReferenceEquals(snapshot.Item, item))
                        return snapshot.Settled ? snapshot.Rest : null;
            return null;
        }

        private static bool TookOne(TargetFrames.Frame frame, GameItem rest) => rest != null && !Gone(rest)
            && rest.parentInventory != null && rest.identifier == frame.Target.identifier
            && rest.unitCount == frame.TargetCount - 1;

        // Account for each source object once, and follow the first one placed by its owner.
        private static long SourceLeft(TargetFrames.Frame frame, out GameItem next)
        {
            GameItem source = frame.ActualSource ?? frame.Source;
            long left = Units(source);
            next = left > 0 && source.parentInventory != null ? source : null;
            if (frame.ActualSource != null && !ReferenceEquals(frame.ActualSource, frame.Source))
                left += Units(frame.Source);
            GameItem rest = Remainder(frame, frame.Source);
            if (rest != null && !ReferenceEquals(rest, frame.Source) && !ReferenceEquals(rest, source))
            {
                long units = Units(rest);
                left += units;
                if (next == null && units > 0 && rest.parentInventory != null)
                    next = rest;
            }
            return left;
        }
    }
}
