using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Stacking
{
    // Faucet Filter destroys dropped inputs in its next update. Remember drops that
    // consumed nothing, then take one unit per delayed destruction. Keep such items
    // out of merges until the handler no longer holds a pending input.
    internal static class Later
    {
        private sealed class Debt
        {
            internal int Units;
            internal int Frame;
            internal int TakenIn = -1;
        }

        private static readonly ConditionalWeakTable<GameItem, Debt> owed =
            new ConditionalWeakTable<GameItem, Debt>();
        internal static Func<int> Frame = () => Time.frameCount;
        // The next update is in this frame or the next; keep one further frame too.
        internal const int Frames = 2;

        private static bool Fresh(Debt debt, int frame)
        {
            int age = frame - debt.Frame;
            return age >= 0 && age <= Frames;
        }

        internal static void Note(GameItem stack)
        {
            int frame = Frame();
            Debt debt = owed.GetOrCreateValue(stack);
            if (!Fresh(debt, frame))
            {
                debt.Units = 0;
                debt.TakenIn = -1;
            }
            debt.Frame = frame;
            debt.Units++;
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

        // Repeated destruction in the same frame is ignored while a stack remains.
        // A final single unit and calls outside the remembered window belong to the game.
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
                owed.Remove(item);
                return false;
            }
            debt.TakenIn = frame;
            item.unitCount--;
            try
            {
                Runtime.Redraw(item);
            }
            catch (Exception error)
            {
                EngineRules.Fault("redrawing a stack after a later use", error);
            }
            return true;
        }
    }
}
