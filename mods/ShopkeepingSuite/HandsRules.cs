using System;

namespace ShopkeepingSuite
{
    // Opaque keys are compared by reference; this class knows no game types.
    internal sealed class HandsRules
    {
        private sealed class Seen
        {
            internal object Key;
            internal string Name;
            internal bool Warned, Finished;
            internal float NextTry = float.NegativeInfinity;
        }

        private readonly Seen[] previous = new Seen[3];
        // 0: wait, 1: try the hand, 2: warn about the backpack without moving it.
        internal int Observe(int slot, object key, string name, bool atHome, float now)
        {
            if (!atHome)
            {
                Reset();
                return 0;
            }

            Seen last = previous[slot];
            if (key == null)
            {
                previous[slot] = null;
                return 0;
            }

            if (last == null || !ReferenceEquals(last.Key, key))
            {
                previous[slot] = new Seen
                {
                    Key = key,
                    Name = name
                };
                return 0;
            }

            last.Name = name;
            return last.Finished ? 0 : slot == 2 ? 2 : now < last.NextTry ? 0 : 1;
        }

        internal string Result(int slot, int unitsLeft, int unitsBefore, float now)
        {
            Seen last = previous[slot];
            if (last == null || last.Finished || unitsBefore <= 0)
                return null;
            if (slot == 2)
            {
                last.Finished = true;
                return TextKeys.HandsBackpack;
            }

            if (unitsLeft == 0)
            {
                last.Finished = true;
                return TextKeys.HandsBrought;
            }

            last.NextTry = now + 5;
            if (last.Warned)
                return null;
            last.Warned = true;
            return TextKeys.HandsFull;
        }

        internal string Name(int slot) => previous[slot]?.Name;
        internal void Reset()
        {
            Array.Clear(previous, 0, previous.Length);
        }
    }
}
