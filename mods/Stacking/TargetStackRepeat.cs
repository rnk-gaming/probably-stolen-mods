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
            return PackedMaterials.IsPack(item) ? (long)item.unitCount * PackedMaterials.Pieces(item) : item.unitCount;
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
                    if (!TookOne(previous, rest) || ResultStopsRepeat(previous, rest, first.Compactor))
                        break;
                    GameItem source = reserve;
                    if (!first.Compactor)
                    {
                        long used = Math.Max(0, previous.Supply - SourceLeft(previous, out source));
                        budget -= used;
                        if (used <= 0 || budget <= 0)
                            break;
                        source ??= reserve;
                    }
                    if (Units(source) <= 0 || source.parentInventory == null || !Bridge.Switch("target_stack_repeat"))
                        break;
                    completed = null;
                    // An exception from the game's new use is passed back by the finalizer.
                    try
                    {
                        if (!Allowed(source, rest))
                            break;
                        Drop(source, rest);
                    }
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

        private static bool ResultStopsRepeat(TargetFrames.Frame frame, GameItem rest, bool compactor)
        {
            if (frame.Created == null)
                return false;
            bool loose = compactor && !PackedMaterials.IsPack(frame.Target);
            bool discardedMaterial = false, madePack = false;
            foreach (GameItem item in frame.Created)
            {
                if (ReferenceEquals(item, rest))
                    continue;
                if (loose && item.identifier == rest.identifier)
                {
                    if (!Gone(item))
                        return true;
                    discardedMaterial = true;
                    continue;
                }
                if (item.unitCount > 0 && item.parentInventory == null)
                    return true;
                madePack |= loose && item.parentInventory != null && PackedMaterials.IsPack(item)
                    && PackedMaterials.Pieces(item) == 1 && PackedMaterials.KindForPack(frame.Source, item) != null;
            }
            // Creating the first pack can create and destroy a loose probe on a cache
            // miss. Only a successfully placed new pack distinguishes it from a failed put-back.
            return discardedMaterial && !madePack;
        }

        private static GameItem Remainder(TargetFrames.Frame frame, GameItem item)
        {
            if (ReferenceEquals(item, frame.Target) && frame.TookPack)
                return item;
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
