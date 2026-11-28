using System;

namespace Perks
{
    internal static class AppraisalPatch
    {
        internal static void Prefix(out int? __state)
        {
            __state = null;
            try
            {
                if (Runtime.Active("master_valuer"))
                    __state = Runtime.Cash();
            }
            catch (Exception error) { Runtime.Fault("reading an appraisal fee", error); }
        }

        internal static void Postfix(int? __state)
        {
            try
            {
                if (!__state.HasValue || !Runtime.Active("master_valuer"))
                    return;
                // Measure the cash actually paid, after the game's own fee modifiers.
                long gain = (long)Runtime.Cash() - __state.Value;
                if (gain > 0)
                    Runtime.AppraisalCash(Rules.Appraisal((int)Math.Min(int.MaxValue, gain)));
            }
            catch (Exception error) { Runtime.Fault("appraisal fees", error); }
        }
    }
}
