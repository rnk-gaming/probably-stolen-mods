using System;

namespace Perks
{
    internal static class CooldownPatch
    {
        internal static void Postfix(ref int __0, ref int __1)
        {
            try
            {
                bool friend = Runtime.Active("friend_on_the_force"), marked = Runtime.Active("marked_shop");
                if (!friend && !marked)
                    return;
                int min = Rules.InspectionMin(__0, friend, marked), max = Rules.InspectionMax(__1, min, friend, marked);
                __0 = min;
                __1 = max;
            }
            catch (Exception error) { Runtime.Fault("inspection cooldown", error); }
        }
    }
}
