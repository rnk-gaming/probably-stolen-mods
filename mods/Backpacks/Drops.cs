using System;
using System.Collections.Generic;
using LocalMods;
using UnityEngine;
using Material = LocalMods.Material;

namespace Backpacks
{
    internal static partial class Drops
    {
        // Unity/game boundaries, replaced by the offline harness.
        internal static Func<GameItem, bool> Alive = item => item is GameItemElement element && !element.IsDestroyed();
        internal static Func<GameItem, IEnumerable<GameItem>> Contents = PageContents;
        internal static Func<GameItem, GameItem, bool> Inside = (item, target) => Pockets.Inside(item, target);
        internal static Func<GameItem> GroupTarget = RaycastTarget;

        private static GameItem RaycastTarget()
        {
            return RenderHandler.RaycastElement<GameItem>(Input.mousePosition);
        }

        private static IEnumerable<GameItem> PageContents(GameItem target)
        {
            if (target.contentWindow == null)
                yield break;
            foreach (GraphNodeStorage node in DropRules.PageItems<GraphNodeStorage>(target.contentWindow,
                child => child.children, child => child is GameItem, child => child is GameGridInventory))
                yield return (GameItem)node;
        }

        internal sealed class Drop
        {
            internal Drop Previous;
            internal GameItem Target;
            internal GameItem[] Items = Array.Empty<GameItem>();
            internal string[] Ids = Array.Empty<string>();
            internal int StackUnits;
            internal bool Finished;
            internal bool GroupTargeted;
            internal GameItem SingleSource;
            internal GameInventory SourceHome;
            internal int SourceUnits, SourceCount;
            internal List<Drop> GroupPayments;
            internal DropEnding.Drop Reporting;
            internal bool OriginalRan;
        }

        // Each invocation owns its frame, including cancelled/no-target calls.
        // Finalizers restore it even when another patch or the game throws.
        private static Drop current;

        // `whole` is false when only part of a stack is being dragged: the dragged object
        // then still holds units that were not dropped, so it must not pay. The units
        // that were dropped are found in the backpack's contents.
        internal static Drop Begin(GameItem target, IEnumerable<GameItem> items, bool cancelled, bool whole = true)
        {
            var drop = new Drop { Previous = current };
            current = drop;
            try
            {
                if (cancelled || target == null || !Backpacks.Supported(target.identifier))
                    return drop;
                var captured = new List<GameItem>();
                var ids = new List<string>();
                if (items != null)
                    foreach (GameItem item in items)
                    {
                        // EndGroupDrag treats a selected target as no target.
                        if (item == target)
                            return drop;
                        if (item == null)
                            continue;
                        captured.Add(item);
                        ids.Add(item.identifier);
                    }
                drop.Items = whole ? captured.ToArray() : new GameItem[0];
                drop.Ids = ids.ToArray();
                drop.Target = target;
                if (whole && captured.Count == 1 && !Backpacks.Supported(ids[0]))
                    drop.StackUnits = Math.Max(0, Material.Units(captured[0]));
            }
            catch (Exception error)
            {
                Storage.Fault("capturing backpack drop", error);
            }
            return drop;
        }

        internal static bool Handles(GameItem target) => current != null && current.Target == target;

        // Stacking prepares source payment before the game's insertion stage.
        // The finalizer discounts any units inserted, including on a partial drag.
        internal static bool KeepAtSource(GameItem source, GameItem target, int held)
        {
            if (current == null || current.Finished || current.Target != target
                || current.SingleSource != source || source == null || source.parentInventory == null
                || held < 1 || source.unitCount < 1 || !Backpacks.CanApply(source, target))
                return false;
            current.SourceHome = source.parentInventory;
            current.SourceUnits = Math.Min(held, source.unitCount);
            current.SourceCount = source.unitCount;
            return true;
        }

        internal static Exception Finish(Drop drop, Exception error)
        {
            if (drop == null || drop.Finished)
                return error;
            drop.Finished = true;
            long faults = Storage.Faults;
            try
            {
                // A failed original remains failed, unchanged, and pays nothing.
                if (error == null && drop.Target != null && Alive(drop.Target))
                {
                    bool Usable(GameItem item) => Alive(item) && !Material.Spent(item) && Material.Units(item) > 0
                        && Storage.Owned(item);
                    if (drop.GroupPayments != null)
                        PayGroupAtSource(drop, Usable);
                    if (drop.SourceUnits > 0)
                    {
                        PayAtSource(drop, Usable);
                        return error;
                    }
                    if (drop.StackUnits > 1 && Backpacks.Switch("stack_steps"))
                    {
                        PayStack(drop, Usable);
                        return error;
                    }
                    DropRules.Run(drop.Items, drop.Ids,
                        id => MatchingContents(drop.Target, id), Usable,
                        item => Backpacks.Needed(item, drop.Target),
                        item => ApplyAfterDrag(item, drop.Target), () => Backpacks.StepOpen, Backpacks.Supported);
                    // Nothing is moved afterwards: the game has already put what it accepts
                    // into the backpack, and what it refused stays where the game left it.
                }
            }
            catch (Exception fault)
            {
                Storage.Fault("handling backpack drop", fault);
            }
            finally
            {
                current = drop.Previous;
                if (error == null && Storage.Faults == faults && drop.OriginalRan)
                    DropEnding.Report(drop.Reporting);
                DropEnding.End(drop.Reporting);
            }
            return error;
        }

        private static void PayAtSource(Drop drop, Func<GameItem, bool> usable)
        {
            bool previousGone = Material.Gone, previousOpen = Backpacks.StepOpen;
            try
            {
                // Insertion may have used part of the drag before targeting was allowed.
                // Units removed from the source must not also pay in this finalizer.
                int removed = Math.Max(0, drop.SourceCount - drop.SingleSource.unitCount);
                int remaining = Math.Max(0, drop.SourceUnits - removed);
                for (int n = 0; n < remaining; n++)
                {
                    GameItem source = drop.SingleSource;
                    if (!usable(source) || source.parentInventory != drop.SourceHome)
                        break;
                    Material.Gone = false;
                    long faults = Storage.Faults;
                    if (!Material.Step(source, drop.Target, Backpacks.CanApply, ApplyAfterDrag)
                        || Storage.Faults != faults || (!Backpacks.Switch("stack_steps") && !Backpacks.StepOpen))
                        break;
                }
            }
            finally
            {
                Material.Gone = previousGone;
                Backpacks.StepOpen = previousOpen;
            }
        }

        private static void PayStack(Drop drop, Func<GameItem, bool> usable)
        {
            // The game may have merged the dropped stack into an existing one.
            // Only the captured number of units may pay, regardless of that merge.
            var payers = new List<GameItem>(drop.Items);
            foreach (GameItem item in MatchingContents(drop.Target, drop.Ids[0]))
                if (!payers.Contains(item))
                    payers.Add(item);
            bool previousGone = Material.Gone, previousOpen = Backpacks.StepOpen;
            bool any = false;
            try
            {
                for (int n = 0; n < drop.StackUnits; n++)
                {
                    GameItem source = null;
                    foreach (GameItem item in payers)
                        if (usable(item))
                        {
                            source = item;
                            break;
                        }
                    if (source == null)
                        break;
                    Material.Gone = false;
                    long faults = Storage.Faults;
                    if (!Material.Step(source, drop.Target, Backpacks.CanApply, ApplyAfterDrag))
                        break;
                    any = true;
                    if (Storage.Faults != faults)
                        break;
                }
            }
            finally
            {
                Material.Gone = previousGone;
                Backpacks.StepOpen = previousOpen;
            }
            // An upgrade may have made room after the game tried to store the drop.
            // A merged source is already gone; never move its recipient as well.
            if (any && usable(drop.Items[0]) && !Inside(drop.Items[0], drop.Target))
                Storage.Guard("putting the rest into the backpack", () => Material.Stow(drop.Items[0], drop.Target));
        }

        private static IEnumerable<GameItem> MatchingContents(GameItem target, string id)
        {
            foreach (GameItem item in Contents(target))
                if (item != null && item.identifier == id)
                    yield return item;
        }

        private static bool ApplyAfterDrag(GameItem source, GameItem target)
        {
            bool applied = Backpacks.Apply(source, target);
            if (applied)
                DropEnding.Used(source, target);
            return applied;
        }
    }
}
