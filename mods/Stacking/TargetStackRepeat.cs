using System;
using System.Collections.Generic;

namespace Stacking
{
    // Follow the settled remainder of a target stack or the supply for a single target.
    internal static class TargetStackRepeat
    {
        internal static Func<GameItem, bool> Gone = ItemAccess.Gone;
        internal static Func<GameItem, GameItem, bool> Allowed =
            (source, target) => source.MayTarget(target) && source.CanTarget(target);
        internal static Action<GameItem, GameItem> Drop = (source, target) => source.Target(target);
        [ThreadStatic] private static bool running;
        [ThreadStatic] private static TargetFrames.Frame completed;
        internal static bool Repeating => running;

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
            if (running || first.PlayerUnits <= 0 || (!first.UsesSupply && !Bridge.Switch("target_stack_repeat"))
                || !(Runtime.Own ? EngineRules.On : NestedUseGuard.On()))
                return null;
            running = true;
            try
            {
                Stack<GameItem> splitSupply = null;
                TargetFrames.Frame previous = first;
                long rounds = first.UsesSupply ? first.PlayerUnits
                    : first.Refurbish ? WholeStack.MaxRefurbishAttempts : first.TargetCount;
                long budget = first.PlayerUnits;
                for (long round = 1; round < rounds; round++)
                {
                    GameItem target = NextTarget(first, previous);
                    if (target == null || ResultStopsRepeat(previous, target, first.Compactor))
                        break;
                    GameItem source = first.Pour ? PourSource(previous, ref splitSupply)
                        : MaterialSource(first, previous, ref budget);
                    if (Units(source) <= 0 || source.parentInventory == null || !Enabled(first))
                        break;
                    if (first.Pour)
                    {
                        GameInventory home = source.parentInventory;
                        try
                        {
                            if (!WholeStack.RunBehaviours(source, target))
                                break;
                        }
                        catch (Exception error) { return error; }
                        if (source.parentInventory != home || Units(source) <= 0
                            || Gone(target) || target.unitCount != 1)
                            break;
                    }
                    completed = null;
                    // An exception from the game's new use is passed back by the finalizer.
                    try
                    {
                        if (!Allowed(source, target))
                            break;
                        Drop(source, target);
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

        // The target-stack switch concerns a stack on the receiving side.
        private static bool Enabled(TargetFrames.Frame first) => first.UsesSupply
            ? EngineRules.On || NestedUseGuard.On() : Bridge.Switch("target_stack_repeat");

        private static GameItem MaterialSource(TargetFrames.Frame first, TargetFrames.Frame previous, ref long budget)
        {
            if (first.Compactor)
                return first.Source;
            long used = Math.Max(0, previous.Supply - SourceLeft(previous, out GameItem source));
            budget -= used;
            if (used <= 0 || budget <= 0)
                return null;
            return source ?? (first.Refurbish ? null : first.Source);
        }

        // Follow only splits of the actual settled rest. Other items made by a target handler are not held.
        private static GameItem PourSource(TargetFrames.Frame previous, ref Stack<GameItem> splitSupply)
        {
            if (previous.Supply == 1)
                return splitSupply?.Count > 0 ? splitSupply.Pop() : null;
            GameItem rest = Remainder(previous, previous.Source);
            if (rest == null || rest.identifier != previous.Source.identifier)
                return null;
            long left = rest.unitCount;
            if (previous.PourSplits != null)
                foreach (var (from, part) in previous.PourSplits)
                {
                    if (from != rest)
                        continue;
                    if (part.identifier != rest.identifier || part.parentInventory == null || Gone(part))
                        return null;
                    left += part.unitCount;
                    (splitSupply ??= new Stack<GameItem>()).Push(part);
                }
            return left == previous.Supply - 1 ? rest : null;
        }

        internal static bool CanPourAgain(TargetFrames.Frame frame)
        {
            try
            {
                GameItem target = frame.Target;
                if (!frame.Pour || frame.Unknown || Gone(target) || target.unitCount != 1)
                    return false;
                int uses = Rules.UsesLeft(target);
                return uses > frame.UsesBefore && uses < target.ReadTagInt(UseCountHelper.MAX_USE_COUNT_INT);
            }
            catch (Exception error)
            {
                // This question can run during settlement. The unused units must still be placed.
                frame.Unknown = true;
                Bridge.Fault("checking the next pour", error, true, "The pour stops here.");
                return false;
            }
        }

        private static GameItem NextTarget(TargetFrames.Frame first, TargetFrames.Frame previous)
        {
            if (first.Pour)
                return previous.Target == first.Target && CanPourAgain(previous) ? first.Target : null;
            // Do not start Economy's own whole-stack loop halfway through a partial drag
            // (for example, when an oversized stack has just fallen to 99).
            if (first.BulkSource && (previous.OwnSource is not { Consumed: true, Changed: false }
                || first.Target.unitCount != 1
                || (first.Source.unitCount > 1 && !NestedUseGuard.RepeatMaterial(first.Source, first.Target))))
                return null;
            if (first.Refurbish || first.BulkSource)
                return Gone(first.Target) ? null : first.Target;
            GameItem rest = Remainder(previous, previous.Target);
            return TookOne(previous, rest) ? rest : null;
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
            Use use = ReferenceEquals(item, frame.Target) ? frame.OwnTarget : frame.OwnSource;
            if (use != null)
                return use.Rest ?? (use.Consumed && !use.Changed ? use.Stack : null);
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
