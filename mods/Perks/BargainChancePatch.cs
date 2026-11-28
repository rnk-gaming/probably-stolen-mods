using System;

namespace Perks
{
    internal static class BargainPatch
    {
        internal static void Postfix(BargainType __0, int __1, ref int __result)
        {
            try
            {
                if (Runtime.Active("hard_bargainer"))
                    __result = Rules.Bargain(__result, __1);
            }
            catch (Exception error) { Runtime.Fault("bargaining", error); }
        }
    }
}
