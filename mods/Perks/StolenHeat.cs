using System;

namespace Perks
{
    internal static class StolenPatch
    {
        internal static void Prefix(GameItem __0, out bool? __state)
        {
            __state = null;
            try
            {
                if (Runtime.Active("marked_shop") && __0 != null)
                    __state = CoolingPatch.IsStolen(__0);
            }
            catch (Exception error) { Runtime.Fault("reading stolen status", error); }
        }

        internal static void Postfix(GameItem __0, bool? __state)
        {
            try
            {
                if (__state != false || !Runtime.Active("marked_shop")
                    || __0 == null || !CoolingPatch.IsStolen(__0))
                    return;
                int heat = CoolingPatch.Heat(__0);
                if (heat > 0)
                    CoolingPatch.SetHeat(__0, Rules.Heat(heat));
            }
            catch (Exception error) { Runtime.Fault("initial stolen heat", error); }
        }
    }

    internal static class CoolingPatch
    {
        internal const string Cooled = "RNK_PERKS_COOLED", HeatTag = "STOLEN_VALUE_INT";
        internal static Func<GameItem, bool> IsStolen = item => StolenHelper.IsStolenItem(item);
        internal static Func<GameItem, bool> HasTag = item => item.IsTag(Cooled);
        internal static Func<GameItem, int> Heat = ReadHeat;
        internal static Action<GameItem, int> SetHeat = (item, heat) => StolenHelper.SetHeat(item, heat);
        internal static Action<GameItem> Tag = item => item.EnableTag(Cooled);

        private static int ReadHeat(GameItem item)
        {
            TagState heat = item.GetTagReadonly(HeatTag);
            return heat == null ? 0 : heat.GetInt();
        }

        internal static void Postfix(GameItem __0)
        {
            try
            {
                if (!Runtime.Active("cooling_off_deal") || __0 == null || !IsStolen(__0) || HasTag(__0))
                    return;
                int heat = Heat(__0);
                // No heat tag is written for an item without heat; every stolen purchase
                // is marked so that the same item cannot be cooled twice.
                if (heat > 0)
                    SetHeat(__0, Rules.Cool(heat));
                Tag(__0);
            }
            catch (Exception error) { Runtime.Fault("cooling stolen goods", error); }
        }
    }
}
