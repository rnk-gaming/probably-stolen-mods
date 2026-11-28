using System;
using System.Collections.Generic;
using System.Reflection;
using LocalMods;
using UnityEngine;
using Material = LocalMods.Material;

namespace Backpacks
{
    internal static class Drops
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

        internal static Exception Finish(Drop drop, Exception error)
        {
            if (drop == null || drop.Finished)
                return error;
            drop.Finished = true;
            try
            {
                // A failed original remains failed, unchanged, and pays nothing.
                if (error == null && drop.Target != null && Alive(drop.Target))
                {
                    bool Usable(GameItem item) => Alive(item) && !Material.Spent(item) && Material.Units(item) > 0
                        && Storage.Owned(item);
                    if (drop.StackUnits > 1 && Backpacks.Switch("stack_steps"))
                    {
                        PayStack(drop, Usable);
                        return error;
                    }
                    DropRules.Run(drop.Items, drop.Ids,
                        id => MatchingContents(drop.Target, id), Usable,
                        item => Backpacks.Needed(item, drop.Target),
                        item => Backpacks.Apply(item, drop.Target), () => Backpacks.StepOpen, Backpacks.Supported);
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
            }
            return error;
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
                    if (!Material.Step(source, drop.Target, Backpacks.CanApply, Backpacks.Apply))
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

        internal static bool Shape(MethodInfo method, params Type[] parameters) =>
            GameShape.Method(method, typeof(void), false, false, parameters);
    }
}
