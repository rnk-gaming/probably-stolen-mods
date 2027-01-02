// Compiled separately into each mod. No state crosses assembly boundaries.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace LocalMods
{
    // Using up an upgrade material. The game's own routine destroys the item it is
    // handed, including the whole stack when another mod has stacked the material.
    // Take one unit, with the game's Tinkerer chance of keeping it.
    internal static partial class Material
    {
        // Replaced by the tests; in the game they are the game's own calls.
        internal static Func<bool> Kept = () => StartingPerk.IsTinkerer() && RNG.Roll(20);
        internal static Func<GameItem, int> Units = item => item.unitCount;
        internal static Action<GameItem, int> SetUnits = (item, count) => item.SetUnitCount(count);
        internal static Action<GameItem> Destroy = item => item.Destroy();
        internal static Action<GameItem, GameItem> Stow = StowInGrid;

        // Set when the dropped item no longer exists after an upgrade.
        internal static bool Gone;
        private sealed class Payment
        {
            internal GameItem Source;
            internal bool Kept, Paid, Used;
        }
        private static Payment payment;
        internal static bool Paying(GameItem source) => payment != null && payment.Source == source;

        internal static bool Grew(int[][] before, int[][] after)
        {
            if (before == null || after == null || before.Length != after.Length)
                return false;
            for (int i = 0; i < before.Length; i++)
                if (after[i][0] > before[i][0] || after[i][1] > before[i][1])
                    return true;
            return false;
        }

        // A step reserves a unit before changing saved progress. The
        // last unit is destroyed only at the existing commit point. A failed plan
        // returns its reservation; nested drops own independent payment frames.
        internal static bool Step(GameItem source, GameItem target, Func<GameItem, GameItem, bool> ready,
            Func<GameItem, GameItem, bool> apply, bool tinkerer = true)
        {
            Payment previous = payment;
            int before = 0;
            int? price = null;
            bool committed = false;
            var pending = new Payment { Source = source };
            try
            {
                if (Spent(source) || !ready(source, target))
                    return false;
                before = Units(source);
                if (before < 1)
                    return false;
                pending.Kept = tinkerer && Kept();
                payment = pending;
                if (!pending.Kept && before > 1)
                {
                    // SetUnits can fail after changing the count. The finally
                    // block checks the real count before returning a reservation.
                    price = StackPrice(source);
                    Reduce(source, before, price);
                    pending.Paid = true;
                }
                committed = apply(source, target);
                return committed;
            }
            catch (Exception error)
            {
                Storage.Fault("paying for a stack upgrade", error);
                return false;
            }
            finally
            {
                if (!committed && before > 1 && !pending.Kept)
                    Storage.Guard("returning stack upgrade material", () => ReturnUnit(source, before, price));
                payment = previous;
            }
        }

        private static bool Reserved(GameItem item)
        {
            if (payment == null || payment.Source != item || payment.Used)
                return false;
            payment.Used = true;
            if (!payment.Paid && !payment.Kept)
                UseRawUnit(item);
            return true;
        }

        internal static void UseOne(GameItem item)
        {
            if (Reserved(item))
                return;
            if (Kept())
                return;
            UseRawUnit(item);
        }

        // Joined containers do not get the Tinkerer chance.
        internal static void UseUnit(GameItem item)
        {
            if (Reserved(item))
                return;
            UseRawUnit(item);
        }

        private static void UseRawUnit(GameItem item)
        {
            int units = Units(item);
            if (units > 1)
                Reduce(item, units, StackPrice(item));
            else
            {
                Gone = true;
                if (spent.ContainsKey(item))
                    return;
                Frame owner = holding > 0 ? frame : null;
                if (owner == null)
                    Remove(item, false);
                else
                {
                    while (owner.Previous != null)
                        owner = owner.Previous;
                    spent[item] = owner;
                }
            }
        }

        // Station Economy notes a stack before a drop and, when it finds the item
        // destroyed afterwards, puts all but one unit back. A stack that a drop uses
        // up therefore keeps its last unit until every patch on that call of the
        // game's routine has run. A nested use leaves its last unit to the outermost
        // call so an enclosing repeat still finds the source alive. A held item is
        // spent and pays for nothing more. Failed removals are retried between drops.
        internal sealed class Frame { internal Frame Previous; }
        private static readonly Frame removing = new Frame(), expired = new Frame();
        private static Frame frame;
        private static readonly Dictionary<GameItem, Frame> spent = new Dictionary<GameItem, Frame>();
        internal const string SaveBlockText = "save_block_material";
        private static readonly string saveBlock = typeof(Material).Assembly.GetName().Name + ".spent-material";
        private const double RetryWindow = 5, RetryInterval = 0.25;
        internal static Func<double> Clock = () => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
        private static double retryUntil, nextRetry;
        private static int holding;

        internal static bool Spent(GameItem item) => item != null && spent.ContainsKey(item);

        internal static Frame Enter()
        {
            frame = new Frame { Previous = frame };
            return frame;
        }

        internal static void Leave(Frame mine)
        {
            if (mine == null)
                return;
            try
            {
                bool open = false;
                for (Frame f = frame; f != null; f = f.Previous)
                    if (f == mine)
                        open = true;
                if (open)
                    frame = mine.Previous;
                Drain(mine);
            }
            catch (Exception error) { Storage.Fault("ending a drop", error); }
        }

        private static void Drain(Frame owner, bool lastAttempt = false)
        {
            if (spent.Count != 0)
            {
                var due = new List<GameItem>();
                foreach (var entry in spent)
                    if (entry.Value == owner || entry.Value == null)
                        due.Add(entry.Key);
                foreach (GameItem item in due)
                {
                    if (spent.TryGetValue(item, out Frame current) && (current == owner || current == null))
                        Remove(item, current == null);
                    if (!lastAttempt || !spent.TryGetValue(item, out current) || current != null)
                        continue;
                    spent[item] = expired;
                    Storage.Fault("removing an upgrade material before saving",
                        new InvalidOperationException("Removal timed out; the material remains spent for this run."));
                }
            }
            if (retryUntil != 0 && !spent.ContainsValue(null) && !spent.ContainsValue(removing))
                ClearBlock();
        }

        private static void Remove(GameItem item, bool retry)
        {
            var inventory = item.parentInventory;
            int before = item.unitCount;
            bool reducing = false;
            spent[item] = removing;
            try
            {
                // Destroy can mark the item destroyed before the inventory has expelled it.
                if (retry && inventory != null && item is GameItemElement element && element.IsDestroyed())
                {
                    if (!inventory.Expel(item) && item.parentInventory != null)
                        throw new InvalidOperationException("The inventory still holds the destroyed material.");
                }
                else if (retry && before > 1)
                {
                    reducing = true;
                    Reduce(item, before, StackPrice(item));
                }
                else
                    Destroy(item);
                spent.Remove(item);
            }
            catch (Exception error)
            {
                Storage.FaultWithStack("removing a used-up stack", error);
                if (reducing && item.unitCount < before || item.parentInventory == null
                    && (item.unitCount < 1 || inventory != null && item is GameItemElement removed
                        && removed.IsDestroyed()))
                {
                    spent.Remove(item);
                    return;
                }
                spent[item] = null;
                if (retryUntil == 0)
                    Storage.Guard("blocking a save during material removal", StartRetry);
            }
        }

        private static void StartRetry()
        {
            if (!RemovalTick.Available)
                return;
            double now = Clock();
            string reason = TextTable.Get(SaveBlockText);
            retryUntil = now + RetryWindow;
            nextRetry = now + RetryInterval;
            AutosaveHelper.SetModBlock(saveBlock, reason);
        }

        internal static void Enable()
        {
            ModHook.OnGameLoadedInit -= Reset;
            ModHook.OnGameLoadedInit += Reset;
        }

        internal static void Disable()
        {
            ModHook.OnGameLoadedInit -= Reset;
            Reset();
        }

        private static void Reset()
        {
            spent.Clear();
            frame = null;
            ClearBlock();
        }

        private static void ClearBlock()
        {
            if (retryUntil != 0)
                Storage.Guard("clearing the material save block", () => AutosaveHelper.ClearModBlock(saveBlock));
            retryUntil = nextRetry = 0;
        }

        // Tick runs even with automatic saving off. Set the block at the failure so
        // SaveNow also sees it if its coroutine resumes before the next tick.
        [HarmonyPatch]
        private static class RemovalTick
        {
            private static readonly MethodInfo tick = AccessTools.Method("AutosaveHelper:Tick", Type.EmptyTypes);
            internal static bool Available => tick != null && tick.IsPublic && tick.IsStatic
                && tick.ReturnType == typeof(void);
            private static MethodInfo TargetMethod() => tick;

            private static bool Prepare() => ReportNotes.Fits(Available, "AutosaveHelper.Tick has changed.");

            private static void Prefix()
            {
                if (retryUntil == 0)
                    return;
                try
                {
                    double now = Clock();
                    if (now < nextRetry)
                        return;
                    nextRetry = now + RetryInterval;
                    Drain(null, lastAttempt: now >= retryUntil);
                }
                catch (Exception error)
                {
                    ClearBlock();
                    Storage.Fault("retrying upgrade material removal", error);
                }
            }
        }

        internal static bool Held(GameItem source, Func<bool> drop)
        {
            if (Spent(source))
                return false;
            bool hold = false;
            try
            { hold = Units(source) > 1; }
            catch (Exception error) { Storage.Fault("counting a dropped stack", error); }
            if (!hold)
                return drop();
            holding++;
            try
            { return drop(); }
            finally { holding--; }
        }

        // `Many`: one drop takes one step, also with `stack_steps` off and for a
        // single item. A step that needs several units of
        // the dropped material takes them from the stack, never more than the stack
        // held; `more` says whether that step still waits. `Dropped` with `stackSteps`:
        // a stack takes every step it covers. What is left
        // stays a stack; for a backpack it is put into the backpack when there is room.
        internal static bool Many(GameItem source, GameItem target, Func<GameItem, GameItem, bool> apply,
            Func<bool> more, bool restIntoTarget)
            => Run(source, target, apply, more, restIntoTarget, false, null, true);

        internal static bool Dropped(GameItem source, GameItem target, Func<GameItem, GameItem, bool> apply,
            Func<bool> more, bool restIntoTarget,
            bool stackSteps, Func<GameItem, GameItem, bool> ready, bool tinkerer = true)
            => Run(source, target, apply, more, restIntoTarget, stackSteps, ready, tinkerer);

        private static bool Run(GameItem source, GameItem target, Func<GameItem, GameItem, bool> apply,
            Func<bool> more, bool restIntoTarget,
            bool stackSteps, Func<GameItem, GameItem, bool> ready, bool tinkerer)
        {
            bool previous = Gone, any = false, gone = false;
            try
            {
                int tries = Math.Max(1, Units(source));
                bool repeat = stackSteps && tries > 1;
                Gone = false;
                for (int i = 0; i < tries; i++)
                {
                    Gone = false;
                    long faults = Storage.Faults;
                    if (!(repeat ? Step(source, target, ready, apply, tinkerer) : apply(source, target)))
                        break;
                    any = true;
                    gone = Gone;
                    if (gone || Storage.Faults != faults || (!repeat && !more()))
                        break;
                }
            }
            catch (Exception error) { Storage.Fault("upgrading with a dropped stack", error); }
            finally
            {
                if (any && restIntoTarget && !gone)
                    Storage.Guard("putting the rest into the backpack", () => Stow(source, target));
                Gone = previous;
            }
            return any;
        }

        private static void StowInGrid(GameItem source, GameItem target)
        {
            if (source == null || target == null || target.contentWindow == null)
                return;
            int left = source.unitCount;
            foreach (GameGridInventory grid in Storage.OwnGrids(target.contentWindow))
            {
                if (left < 1)
                    return;
                left = GraphUtils.TryAcceptAll(grid, source, left);
            }
        }
    }
}
