using System;
using System.Collections.Generic;

namespace ScavengingPool
{
    // Only references from the current search and scene are owned here. No items are cloned.
    internal static class HeldFinds
    {
        internal static Func<object> Context = FindProtection.Context;
        internal static Func<bool> On = () => PoolMod.ProtectFinds == null || PoolMod.ProtectFinds.Value;
        internal static Func<bool> Pockets = () => PoolMod.FindPockets == null || PoolMod.FindPockets.Value;
        internal static Func<bool> CanSearch = FindProtection.CanSearch;
        internal static Func<object, bool> Unplaced = item =>
            item is GameItem find && find.parentInventory == null && find.unitCount > 0
            && (!(find is GameItemElement element) || !element.IsDestroyed());
        internal static Action<object> Ground = FindProtection.Ground;
        internal static Action<object> Backpack = FindProtection.Backpack;
        internal static Action<object> Pocket = FindProtection.Pocket;
        internal static Action<object> Mark = FindProtection.Mark;
        internal static Action<object> Destroy = item =>
            GraphUtils.DestroyIfUnplaced((GameItem)item, "Scavenging Pool: find left at dumping ground");
        internal static Action Notice = FindProtection.Notice;
        internal static Action<string> Say = message => Pool.Log(message);
        private static object scene, current;
        private static List<object> captured;
        private static readonly List<object> held = new List<object>();
        private static bool failed;

        internal static bool Start(out object attempt)
        {
            // Even a refused/skipped search invalidates the previous capture.
            attempt = null;
            current = null;
            captured = null;
            try
            {
                if (BlocksSearch())
                {
                    Notice();
                    return false;
                }
                if (!CurrentScene() || failed || !On())
                    return true;
                current = attempt = new object();
            }
            catch (Exception error)
            {
                Fault(error);
            }
            return true;
        }

        // Also asked by the pool prefix: a higher-priority pool must not catch up a
        // counter on a refused press. Retry before deciding, whichever prefix is first.
        internal static bool BlocksSearch()
        {
            if (held.Count == 0)
                return false;
            try
            {
                if (!CurrentScene() || failed)
                    return false;
                if (held.Count != 0)
                    Retry();
                return held.Count != 0 && On() && CanSearch();
            }
            catch (Exception error)
            {
                Fault(error);
                return false;
            }
        }

        // The game places exactly this list next, so it replaces the copy taken after the roll:
        // a find another mod took out of the list is not held.
        internal static void CaptureFinal(IEnumerable<object> items)
        {
            if (current != null && items != null && !failed)
                captured = null;
            Capture(items);
        }

        internal static void Capture(IEnumerable<object> items)
        {
            try
            {
                if (current == null || items == null || failed)
                    return;
                // Copy the list handed in; keep object identity, and never use item equality.
                if (captured == null)
                    captured = new List<object>();
                // The game supplies a List<GameItem>; indexed access avoids boxing its enumerator.
                if (items is List<GameItem> list)
                {
                    for (int i = 0; i < list.Count; i++)
                        CaptureItem(list[i]);
                }
                else
                {
                    foreach (object item in items)
                        CaptureItem(item);
                }
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }

        private static void CaptureItem(object item)
        {
            if (item != null && !Contains(captured, item))
                captured.Add(item);
        }

        internal static void Finish(object attempt, bool ran)
        {
            if (attempt == null || !ReferenceEquals(current, attempt))
                return;
            var items = captured;
            object searchScene = scene;
            // Consume the snapshot before any callback: a second postfix cannot repeat it.
            current = null;
            captured = null;
            try
            {
                if (!ran || items == null || !CurrentScene()
                    || !ReferenceEquals(searchScene, scene) || failed || !On())
                    return;
                // Own every orphan before placement callbacks, so a fault still leaves
                // all unplaced items available to leave/load cleanup.
                foreach (object item in items)
                    if (Unplaced(item) && !Contains(held, item))
                        held.Add(item);
                int toBackpack = 0, toPocket = 0, noRoom = 0;
                foreach (object item in items)
                {
                    if (!Unplaced(item))
                        continue;
                    Backpack(item);
                    if (!Unplaced(item))
                        toBackpack++;
                    else if (Pockets())
                    {
                        Pocket(item);
                        if (!Unplaced(item))
                            toPocket++;
                    }
                    Mark(item);
                    if (!Unplaced(item))
                        RemoveHeld(item);
                    else
                        noRoom++;
                }
                TellSearch(toBackpack, toPocket, noRoom);
                if (held.Count != 0)
                    Notice();
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }

        internal static void End(object attempt)
        {
            if (!ReferenceEquals(current, attempt))
                return;
            current = null;
            captured = null;
        }

        internal static void Tick()
        {
            try
            {
                // Never retry inside a search: its ground placement has not finished yet.
                if (current == null && CurrentScene() && !failed && held.Count != 0)
                    Retry();
            }
            catch (Exception error)
            {
                Fault(error);
            }
        }

        private static void Retry()
        {
            int placed = 0;
            for (int i = held.Count - 1; i >= 0; i--)
            {
                object item = held[i];
                PlaceHeld(item, false);
                if (!Unplaced(item))
                {
                    held.RemoveAt(i);
                    placed++;
                }
            }
            if (placed != 0)
                Tell(placed, " waiting finds found room; ", held.Count, " still wait.");
        }

        // A stack placed in part still waits with what is left of it, and is counted as waiting.
        private static void TellSearch(int toBackpack, int toPocket, int waiting)
        {
            int all = toBackpack + toPocket + waiting;
            if (all == 0)
                return;
            try
            {
                Say("[Scavenging Pool] the ground had no room for " + all + " finds of this search: " + toBackpack
                    + " went whole to the backpack, " + toPocket + " to a pocket, " + waiting
                    + " wait for room, whole or in part.");
            }
            catch (Exception) { }
        }

        // A line in the log must never stop a find from being placed or cleaned up: the text is built inside.
        private static void Tell(int first, string middle, int second, string end)
        {
            try
            { Say("[Scavenging Pool] " + first + middle + (second < 0 ? "" : second.ToString()) + end); }
            catch (Exception) { }
        }

        private static void PlaceHeld(object item, bool pockets)
        {
            if (Unplaced(item))
                Ground(item);
            if (Unplaced(item))
                Backpack(item);
            if (pockets && Unplaced(item))
                Pocket(item);
            Mark(item);
        }

        internal static void Leave()
        {
            current = null;
            captured = null;
            try
            {
                // Detach first; a failure or re-entry must not repeat destruction.
                object[] abandoned = held.ToArray();
                held.Clear();
                int left = 0;
                foreach (object item in abandoned)
                {
                    try
                    {
                        if (Unplaced(item))
                        {
                            left++;
                            Destroy(item);
                        }
                    }
                    catch (Exception error)
                    {
                        Pool.Fault("discarding a held find", error);
                    }
                }
                if (left != 0)
                    Tell(left, " waiting finds were left behind.", -1, "");
            }
            catch (Exception error)
            {
                Pool.Fault("leaving held finds", error);
            }
        }

        internal static void Disable()
        {
            try
            {
                if (!CurrentScene())
                    return;
                foreach (object item in held.ToArray())
                {
                    try
                    {
                        PlaceHeld(item, true);
                    }
                    catch (Exception error)
                    {
                        Pool.Fault("placing a held find before disabling", error);
                    }
                }
            }
            catch (Exception error)
            {
                Pool.Fault("disabling held finds", error);
            }
            finally
            {
                Reset();
            }
        }

        private static bool CurrentScene()
        {
            object now = Context();
            if (!ReferenceEquals(scene, now))
            {
                Reset();
                scene = now;
            }
            return now != null;
        }

        // A load, new game or arrival ends ownership just as leaving does.
        internal static void NewGame(string _) => Reset();
        internal static void Reset()
        {
            Leave();
            scene = null;
            failed = false;
        }

        private static bool Contains(List<object> items, object item)
        {
            foreach (object other in items)
                if (ReferenceEquals(other, item))
                    return true;
            return false;
        }

        private static void RemoveHeld(object item)
        {
            for (int i = held.Count - 1; i >= 0; i--)
                if (ReferenceEquals(held[i], item))
                    held.RemoveAt(i);
        }
        private static void Fault(Exception error)
        {
            failed = true;
            current = null;
            captured = null;
            // Stop rescuing/blocking for this scene; already held finds are still cleaned on leave.
            Pool.Fault("protecting scavenge finds", error);
        }
    }
}
