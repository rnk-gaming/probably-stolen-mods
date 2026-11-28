using System;

namespace Perks
{
    internal static class AttractivenessPatch
    {
        internal static void Postfix(ref int __result)
        {
            try
            {
                bool shabby = Runtime.Active("shabby_front"), window = Runtime.Active("window_dresser");
                if (!shabby && !window)
                    return;
                int value = Rules.Attractiveness(__result, shabby, false, false);
                if (window)
                    value = Rules.Attractiveness(value, false, true, Night.HasGoods());
                __result = value;
            }
            catch (Exception error) { Runtime.Fault("store attractiveness", error); }
        }
    }

    internal static class RenovationPatch
    {
        internal static void Postfix(NetworkUpgrade __instance, ref int __result)
        {
            try
            {
                if (Runtime.Active("shabby_front") && __instance != null
                    && (__instance.id ?? "").StartsWith("RENOVATION", StringComparison.OrdinalIgnoreCase))
                    __result = Rules.Renovation(__result);
            }
            catch (Exception error) { Runtime.Fault("renovation costs", error); }
        }
    }
}
