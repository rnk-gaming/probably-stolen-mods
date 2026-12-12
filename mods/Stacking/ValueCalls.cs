using System;
using System.Collections.Generic;

namespace Stacking
{
    // The game values contents through other items. Only re-entry on this same item
    // defers its multiplier to the outer call, separately for each value method.
    internal static class ValueCalls
    {
        [ThreadStatic] internal static List<GameItem> Current;
        [ThreadStatic] internal static List<GameItem> Negotiated;

        // True when this call was noted; only then does the finalizer close it.
        internal static bool Begin(ref List<GameItem> calls, GameItem item)
        {
            try
            {
                if (!Runtime.Own || item == null)
                    return false;
                if (calls == null)
                    calls = new List<GameItem>();
                calls.Add(item);
                return true;
            }
            catch (Exception error)
            {
                // A missing entry must not make an enclosing call look like this call.
                calls = null;
                EngineRules.Fault("tracking a stack's value calls", error);
                return false;
            }
        }

        internal static bool IsOnly(List<GameItem> calls, GameItem item)
        {
            if (calls == null || item == null)
                return false;
            int count = 0;
            for (int i = 0; i < calls.Count; i++)
            {
                if (ReferenceEquals(calls[i], item) && ++count > 1)
                    return false;
            }
            return count == 1;
        }

        // A void finalizer preserves the game's or another mod's exception unchanged.
        // Release even if the engine was switched off during the call.
        internal static void End(ref List<GameItem> calls, GameItem item)
        {
            try
            {
                if (calls == null)
                    return;
                for (int i = calls.Count - 1; i >= 0; i--)
                {
                    if (!ReferenceEquals(calls[i], item))
                        continue;
                    calls.RemoveAt(i);
                    return;
                }
            }
            catch (Exception error)
            {
                calls = null;
                EngineRules.Fault("closing a stack's value call", error);
            }
        }
    }
}
