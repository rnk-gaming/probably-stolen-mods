using System;
using System.Collections.Generic;

namespace Perks
{
    internal static class SearchPatch
    {
        internal static Func<GameItem> Spawn = () => ScavHelper.SpawnDumpingGroundLoot();
        internal static void Postfix(ref List<GameItem> __result)
        {
            try
            {
                if (!Runtime.Active("thorough_search") || __result == null || __result.Count == 0)
                    return;
                if (!Runtime.Roll(Rules.SearchChance))
                    return;
                GameItem extra = Spawn();
                if (extra == null)
                    return;
                // Publish the replacement only after all fallible work has completed.
                __result = new List<GameItem>(__result) { extra };
            }
            catch (Exception error) { Runtime.Fault("thorough search", error); }
        }
    }

    internal static class WoundPatch
    {
        internal static void Postfix(ref float __result)
        {
            try
            {
                if (Runtime.Active("careless_digger"))
                    __result = Rules.Wound(__result);
            }
            catch (Exception error) { Runtime.Fault("scavenging wounds", error); }
        }
    }
}
