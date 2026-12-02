using System;
using HarmonyLib;

namespace Stacking
{
    [HarmonyPatch(typeof(DurabilityHelper), nameof(DurabilityHelper.ChangeDurability),
        new[] { typeof(GameItem), typeof(int) })]
    internal static class DurabilityWear
    {
        [ThreadStatic] private static GameItem separating;

        private static bool Prepare() => GameShape.Ready;

        // The remainder still has the same state until the game's method runs.
        // Do not let the inventory merge it straight back into the item being worn.
        internal static bool Separating(GameItem item) => item != null && ReferenceEquals(item, separating);

        // A void prefix always lets the game run, including on our own faults.
        private static void Prefix(GameItem __0, int __1)
        {
            try
            {
                if (!EngineRules.On || __0 == null || __1 >= 0 || Separating(__0))
                    return;
                // An open use owns the original state and settles all changes once.
                if (OneUnit.InUse(__0) || !EngineRules.IsStack(__0) || !Changes(__0, __1))
                    return;
                Separate(__0);
            }
            catch (Exception error)
            {
                EngineRules.Fault("separating a unit before wear", error);
            }
        }

        private static bool Changes(GameItem item, int amount)
        {
            if (item.state == null || !item.state.IsTag(Rules.RealWear) || !item.state.IsTag("MAX_DURABILITY_TAG"))
                return false;
            int maximum = item.GetTagReadonly("MAX_DURABILITY_TAG").GetInt();
            int real = item.GetTagReadonly(Rules.RealWear).GetInt();
            if (Clamp(real, amount, maximum) != real)
                return true;
            return item.state.IsTag(Rules.StatedWear)
                && Clamp(item.GetTagReadonly(Rules.StatedWear).GetInt(), amount, maximum)
                    != item.GetTagReadonly(Rules.StatedWear).GetInt();
        }

        private static int Clamp(int value, int amount, int maximum) =>
            (int)Math.Max(0L, Math.Min(maximum, (long)value + amount));

        private static void Separate(GameItem item)
        {
            int count = item.unitCount, placed = 0;
            GameInventory home = item.parentInventory;
            GameItem rest = null, outer = separating;
            bool placing = false;
            separating = item;
            try
            {
                rest = OneUnit.Split(item, count - 1);
                if (rest == null || ReferenceEquals(rest, item) || rest.parentInventory != null
                    || item.unitCount != 1 || rest.unitCount != count - 1
                    || rest.identifier != item.identifier || EngineRules.Difference(item, rest) != null)
                    throw new InvalidOperationException("The durability split did not preserve the count or state.");
                placing = true;
                int left = RestGuard.PlaceRest(home, rest, count - 1, out placed);
                if (left > 0)
                {
                    RestGuard.ReturnToStack(item, rest, left);
                    EngineRules.Report("wear no room:" + item.identifier, item.identifier + ": " + left
                        + " unused units found no room and stayed on the stack; they take the wear with it.");
                }
            }
            catch
            {
                RestGuard.RestoreSplit(item, rest, count, placed, placing, "separating wear");
                throw;
            }
            finally
            {
                try
                {
                    Runtime.Redraw(item);
                }
                catch (Exception error)
                {
                    EngineRules.Fault("redrawing a stack after separating wear", error);
                }
                finally
                {
                    separating = outer;
                }
            }
        }

    }
}
