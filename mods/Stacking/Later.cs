using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Stacking
{
    // A drop can destroy its input in the next update.
    internal static class Later
    {
        private sealed class Debt
        {
            internal int Units;
            internal int Frame;
            internal int TakenIn = -1;
        }

        private static ConditionalWeakTable<GameItem, Debt> owed =
            new ConditionalWeakTable<GameItem, Debt>();
        private static readonly List<Debt> pending = new List<Debt>();
        private const string ModId = "rnk.stacking";
        private static bool blocked;
        internal static Func<int> Frame = () => Time.frameCount;
        // The next update is in this frame or the next; keep one further frame too.
        internal const int Frames = 2;

        internal static void Reset()
        {
            owed = new ConditionalWeakTable<GameItem, Debt>();
            pending.Clear();
            UpdateBlock();
        }

        private static void UpdateBlock() =>
            MiddaySave.Update(ModId, TextKeys.SaveWaitingForUpgrade, pending.Count != 0, ref blocked);

        internal static void Expire()
        {
            if (!blocked && pending.Count == 0)
                return;
            try
            {
                int frame = Frame();
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    Debt debt = pending[i];
                    if (debt.Units > 0 && Fresh(debt, frame))
                        continue;
                    debt.Units = 0;
                    pending.RemoveAt(i);
                }
                UpdateBlock();
            }
            catch (Exception error)
            {
                Reset();
                Bridge.Fault("expiring deferred payments", error);
            }
        }

        private static bool Fresh(Debt debt, int frame)
        {
            int age = frame - debt.Frame;
            return age >= 0 && age <= Frames;
        }

        internal static void Note(GameItem stack)
        {
            int frame = Frame();
            Debt debt = owed.GetOrCreateValue(stack);
            if (debt.Units == 0 && MiddaySave.Connected)
                pending.Add(debt);
            if (!Fresh(debt, frame))
            {
                debt.Units = 0;
                debt.TakenIn = -1;
            }
            debt.Frame = frame;
            debt.Units++;
            UpdateBlock();
        }

        internal static bool Pending(GameItem item)
        {
            if (item == null || !owed.TryGetValue(item, out Debt debt))
                return false;
            int frame = Frame();
            if ((debt.Units > 0 && Fresh(debt, frame)) || debt.TakenIn == frame)
                return true;
            owed.Remove(item);
            return false;
        }

        // Repeated destruction in the same frame still pays only the drop debt.
        internal static bool Take(GameItem item)
        {
            if (item == null || !owed.TryGetValue(item, out Debt debt))
                return false;
            int frame = Frame();
            if (debt.Units < 1 || !Fresh(debt, frame))
            {
                bool again = debt.TakenIn == frame && item.unitCount > 1;
                if (!again)
                    owed.Remove(item);
                return again;
            }
            debt.Units--;
            if (item.unitCount <= 1)
            {
                // The original Destroy still has to run. The next tick releases the block.
                debt.Units = 0;
                owed.Remove(item);
                return false;
            }
            debt.TakenIn = frame;
            TakeUnit(item);
            if (debt.Units == 0)
            {
                pending.Remove(debt);
                UpdateBlock();
            }
            return true;
        }

        private static void TakeUnit(GameItem item)
        {
            item.unitCount--;
            try
            {
                Runtime.Redraw(item);
            }
            catch (Exception error)
            {
                EngineRules.Fault("redrawing a stack after a later use", error);
            }
        }
    }
}
