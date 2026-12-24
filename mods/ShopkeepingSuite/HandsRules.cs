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
        internal bool Observe(int slot, object key, string name, float now)
        {
            Seen last = previous[slot];
            if (key == null)
            {
                previous[slot] = null;
                return false;
            }

            if (last == null || !ReferenceEquals(last.Key, key))
            {
                previous[slot] = new Seen
                {
                    Key = key,
                    Name = name
                };
                return false;
            }

            last.Name = name;
            return !last.Finished && now >= last.NextTry;
        }

        internal string Result(int slot, int unitsLeft, int unitsBefore, float now)
        {
            Seen last = previous[slot];
            if (last == null || last.Finished || unitsBefore <= 0)
                return null;
            if (unitsLeft == 0)
            {
                last.Finished = true;
                return slot == 2 ? TextKeys.HandsBackpackBrought : TextKeys.HandsBrought;
            }

            last.NextTry = now + 5;
            if (last.Warned)
                return null;
            last.Warned = true;
            return slot == 2 ? TextKeys.HandsBackpack : TextKeys.HandsFull;
        }

        internal string Name(int slot) => previous[slot]?.Name;
        internal bool Pending(int slot) => previous[slot] != null && !previous[slot].Finished;
        internal void Reset()
        {
            Array.Clear(previous, 0, previous.Length);
        }
    }
}
