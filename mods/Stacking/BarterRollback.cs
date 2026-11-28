using System;
using System.Collections.Generic;

namespace Stacking
{
    // Account for every detached unit when a barter cannot finish.
    internal static partial class BarterGuard
    {
        private static bool SetSafely(GameItem item, int count)
        {
            for (int retry = 0; retry < 2; retry++)
                try
                {
                    if (Count(item) != count)
                        SetCount(item, count);
                    if (Count(item) == count)
                        return true;
                }
                catch (Exception) { }
            return false;
        }

        private static bool DestroySafely(GameItem item)
        {
            for (int retry = 0; retry < 2; retry++)
                try
                {
                    if (!Gone(item))
                        OneUnit.Destroy(item);
                    if (Gone(item))
                        return true;
                }
                catch (Exception) { }
            return false;
        }

        private sealed class Detached
        {
            internal GameItem Item;
            internal int Source;
        }

        private static void Rescue(Snapshot s, Detached split)
        {
            try
            {
                GameItem unit = split.Item;
                GameInventory home = s.Parents[split.Source];
                if (home == null || unit.parentInventory != null || Count(unit) <= 0 || Gone(unit))
                    return;
                for (int retry = 0; retry < 2; retry++)
                {
                    try
                    {
                        OneUnit.Accept(home, unit);
                    }
                    catch (Exception) { }
                    if (unit.parentInventory != null || Count(unit) <= 0 || Gone(unit))
                        return;
                }
            }
            catch (Exception) { }
        }

        private static bool RollBack(Snapshot s, List<Detached> splits)
        {
            int[] targets = (int[])s.Counts.Clone();
            bool[] restored = new bool[s.Items.Length];
            for (int i = 0; i < s.Items.Length; i++)
            {
                restored[i] = SetSafely(s.Items[i], targets[i]);
                if (restored[i])
                    continue;
                try
                {
                    targets[i] = Count(s.Items[i]);
                }
                catch (Exception) { }
            }
            foreach (Detached split in splits)
                UndoSplit(s, split, targets, restored);
            foreach (GameItem item in s.Items)
                try
                {
                    Redraw(item);
                }
                catch (Exception) { }
            // Redraw must not undo a successful restore or compensation.
            for (int i = 0; i < s.Items.Length; i++)
                SetSafely(s.Items[i], targets[i]);
            try
            {
                for (int i = 0; i < s.Items.Length; i++)
                    if (Count(s.Items[i]) != s.Counts[i])
                        return false;
                foreach (Detached split in splits)
                    if (Array.IndexOf(s.Items, split.Item) < 0 && !Gone(split.Item))
                        return false;
                return true;
            }
            catch (Exception) { return false; }
        }

        private static void UndoSplit(Snapshot s, Detached split, int[] targets, bool[] restored)
        {
            GameItem unit = split.Item;
            if (Array.IndexOf(s.Items, unit) >= 0)
                return;
            // Never destroy a detached unit if its source could not be restored.
            if (!restored[split.Source])
            {
                Rescue(s, split);
                try
                {
                    targets[split.Source] = Count(s.Items[split.Source]);
                }
                catch (Exception) { }
                return;
            }
            if (SetSafely(unit, 0))
            {
                DestroySafely(unit);
                return;
            }
            if (DestroySafely(unit))
                return;
            // Both failed: remove the source credit before rescuing the same units.
            try
            {
                targets[split.Source] = Math.Max(1, targets[split.Source] - Math.Max(0, Count(unit)));
                if (SetSafely(s.Items[split.Source], targets[split.Source]))
                {
                    Rescue(s, split);
                    targets[split.Source] = Count(s.Items[split.Source]);
                }
            }
            catch (Exception) { }
        }

        private static string Taken(Snapshot s, List<Detached> splits, bool handed)
        {
            if (s == null)
                return "0";
            long taken = 0;
            try
            {
                for (int i = 0; i < s.Items.Length; i++)
                {
                    GameItem source = s.Items[i];
                    bool moved = !ReferenceEquals(source.parentInventory, s.Parents[i]);
                    taken += Gone(source) || moved ? s.Counts[i] : Math.Max(0L, (long)s.Counts[i] - Count(source));
                }
                if (!handed)
                    foreach (Detached split in splits)
                        if (Array.IndexOf(s.Items, split.Item) < 0 && s.Parents[split.Source] != null
                            && ReferenceEquals(split.Item.parentInventory, s.Parents[split.Source])
                            && !Gone(split.Item))
                            taken -= Math.Max(0, Count(split.Item));
                return Math.Max(0L, taken).ToString();
            }
            catch (Exception) { return "an unknown number of"; }
        }
    }
}
