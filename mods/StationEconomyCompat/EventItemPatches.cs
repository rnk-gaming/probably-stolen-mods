using System;
using System.Collections.Generic;

namespace StationEconomyCompat
{
    internal static partial class EventItemPatches
    {
        internal static bool Active, Installed;
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.EventItems == null || StationEconomyCompatMod.EventItems.Value;
        internal static EventItemAccess Access = new EventItemAccess();
        internal static Func<GameItem, bool> Loose;
        internal static Func<Func<GameItem, bool>, int> TheirHave;
        [ThreadStatic] private static bool plainCount;

        internal static bool TakePrefix(Func<GameItem, bool> __1, int __2, List<string> __3,
            ref double __4, ref int __result)
        {
            List<GameItem>[] inventories;
            int objects = 0;
            try
            {
                inventories = FindGoods(__1);
                if (inventories == null)
                    return true;
                foreach (List<GameItem> inventory in inventories)
                    objects += inventory.Count;
            }
            catch (Exception error)
            {
                Bridge.Fault("finding event goods", error);
                return true;
            }

            if (!MatchesTheirCount(__1, objects) || objects == 0)
                return true;

            bool started = false;
            int taken = 0;
            double value = 0;
            try
            {
                foreach (List<GameItem> inventory in inventories)
                {
                    if (taken >= __2)
                        break;
                    if (!TakeInventory(inventory, __2, __3, ref started, ref taken, ref value))
                    {
                        if (!started)
                            return true;
                        break;
                    }
                }
            }
            catch (Exception error)
            {
                Bridge.Fault("recording event goods", error);
                if (!started)
                    return true;
            }
            __result = taken;
            __4 = value;
            return false;
        }

        private static List<GameItem>[] FindGoods(Func<GameItem, bool> pick)
        {
            try
            {
                if (!Active || !Installed || !On())
                    return null;
            }
            catch (Exception error)
            {
                Bridge.Fault("checking the event goods setting", error);
                return null;
            }

            try
            { return Access.Search(item => Eligible(item, pick)); }
            catch (Exception error)
            {
                Bridge.EventFault("searching shop inventories for event goods", error);
                return null;
            }
        }

        private static bool MatchesTheirCount(Func<GameItem, bool> pick, int objects)
        {
            int theirs;
            // Compare objects without our postfix. Station Economy handles its own faults.
            plainCount = true;
            try
            {
                theirs = TheirHave(pick);
            }
            catch (Exception error)
            {
                Bridge.EventFault("reading Station Economy's event goods count", error);
                return false;
            }
            finally { plainCount = false; }
            if (objects == theirs)
                return true;
            Bridge.Fault("matching event goods", new InvalidOperationException(
                "The goods found differ from Station Economy's count; its own routine takes them."));
            return false;
        }

        internal static void HavePostfix(Func<GameItem, bool> __0, ref int __result)
        {
            if (plainCount)
                return;
            try
            {
                int objects = 0;
                long units = 0;
                List<GameItem>[] inventories = FindGoods(__0);
                if (inventories == null)
                    return;
                foreach (List<GameItem> inventory in inventories)
                    foreach (GameItem item in inventory)
                    {
                        objects++;
                        units += Units(item);
                    }
                if (objects != __result)
                {
                    Bridge.Fault("comparing event goods", new InvalidOperationException(
                        "The object count differs from Station Economy's count; keeping its result."));
                    return;
                }
                __result = (int)Math.Min(int.MaxValue, Math.Max(__result, units));
            }
            catch (Exception error) { Bridge.EventFault("counting available event goods", error); }
        }

        private static bool Eligible(GameItem item, Func<GameItem, bool> pick)
        {
            try
            {
                return item != null && Access.Owned(item) && pick(item) && Loose(item);
            }
            catch (Exception error)
            {
                Bridge.EventFault("checking event goods eligibility", error);
                return false;
            }
        }
    }
}
