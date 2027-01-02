using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;

namespace StationEconomyCompat
{
    // The player's funding is scaled down before founding; make up only the missing
    // simulation capital, without changing the player's loan or stake.
    internal static partial class FundedShopFounding
    {
        internal static bool Active, Installed, shapeSaid;
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.FundedFounding == null || StationEconomyCompatMod.FundedFounding.Value;
        internal static Func<Type> FindEconomy = () => AccessTools.TypeByName("StationEconomy.Economy");
        internal static Func<Shape> FindShape = ReadShape;
        private static Shape bound;
        private static int actionLines;
        private const int ActionLogLimit = 20;

        internal sealed class Funding
        {
            internal bool Pending, Finished;
            internal int Owner, NextFirmId;
            internal object Economy;
            internal float Before;
            internal double Amount;
            internal float[] Savings;
        }

        internal static void TryInstall()
        {
            MethodInfo target = null;
            try
            {
                if (!Active || Installed)
                    return;
                Type economy = FindEconomy();
                if (economy == null)
                    return; // The common assets/game hooks retry after loading.
                Shape shape = FindShape();
                if (!Fits(shape) || shape.Economy != economy)
                {
                    Bridge.SayShape(ref shapeSaid,
                        "[Station Economy Compat] Station Economy's shop founding has changed shape; "
                        + "this part is left off.");
                    return;
                }
                target = shape.Found;
                bound = shape;
                new Harmony(Bridge.HarmonyId).Patch(target,
                    prefix: new HarmonyMethod(typeof(FundedShopFounding), nameof(Prefix))
                    { priority = Priority.Normal },
                    finalizer: new HarmonyMethod(typeof(FundedShopFounding), nameof(Finalizer)));
                Installed = true;
                Bridge.Log("[Station Economy Compat] a shop funded by the player "
                    + "receives enough capital to be founded.");
            }
            catch (Exception error)
            {
                Installed = false;
                Bridge.Guard("removing the funded shop founding patch", () =>
                {
                    Bridge.RemovePatch(target, AccessTools.Method(typeof(FundedShopFounding), nameof(Prefix)));
                    Bridge.RemovePatch(target, AccessTools.Method(typeof(FundedShopFounding), nameof(Finalizer)));
                });
                Bridge.Fault("installing funded shop founding", error);
            }
        }

        internal static void Disable()
        {
            Active = false;
            Installed = false;
        }
        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        internal static double Shortfall(float savings, double scaled, double target)
        {
            if (!Finite(savings) || !Finite(scaled) || scaled < 0 || !Finite(target))
                return 0;
            // The original adds scaled money as a float. Existing sufficient offers need none of our margin.
            return savings + (float)scaled >= target - 0.88 ? 0 : Math.Max(0, target - savings - scaled);
        }

        // The target covers rounding in both this write and PitFound's float add.
        private static float WithFunding(float savings, double scaled, double target)
        {
            if (Shortfall(savings, scaled, target) <= 0)
                return savings;
            return (float)(target - scaled);
        }

        private static void LogAction(string line)
        {
            if (actionLines < ActionLogLimit)
            {
                actionLines++;
                Bridge.Log(line);
            }
            else if (actionLines == ActionLogLimit)
            {
                actionLines++;
                Bridge.Log("[Station Economy Compat] further shop founding action lines left out this session.");
            }
        }

        private static bool MadeFirm(Funding funding)
        {
            object firm = bound.FirmById.Invoke(funding.Economy, new object[] { funding.NextFirmId });
            return firm != null && (int)bound.Founder.GetValue(firm) == funding.Owner;
        }

        private static void Undo(Funding funding)
        {
            if (funding == null || !funding.Pending)
                return;
            funding.Pending = false; // A finalizer can be called again; never subtract twice.
            funding.Savings[funding.Owner] =
                (float)Math.Max(funding.Before, funding.Savings[funding.Owner] - funding.Amount);
        }

        internal static void Prefix(object __instance, object __0, int __1, out Funding __state)
        {
            __state = null;
            try
            {
                if (!Active || !Installed || !On())
                    return;
                if (__0 == null || (__1 != 0 && __1 != 1))
                    return;
                int owner = (int)bound.Owner.GetValue(__0);
                if ((bool)bound.Done.GetValue(__0))
                    return;
                int count = (int)bound.N.GetValue(__instance);
                if (owner < 0 || owner >= count)
                    return;
                var savings = (float[])bound.Sav.GetValue(__instance);
                var alive = (bool[])bound.Alive.GetValue(__instance);
                var jobs = (byte[])bound.Job.GetValue(__instance);
                if (savings == null || alive == null || jobs == null || owner >= savings.Length
                    || owner >= alive.Length || owner >= jobs.Length)
                    return;
                if (!alive[owner] || jobs[owner] == (int)bound.FirmWorker.GetValue(null))
                    return;
                double need = (double)bound.Need.GetValue(__0), popK = (double)bound.PopK.GetValue(__instance);
                if (!Finite(need) || need <= 0 || !Finite(popK) || popK <= 0)
                    return;
                double scaled = (double)bound.Scale.Invoke(__instance, new object[] { need });
                float before = savings[owner];
                if (!Finite(before) || !Finite(scaled) || scaled < 0)
                    return;
                double target = (double)bound.RegFee.GetValue(__instance) + 1112;
                if (!Finite(target))
                    return;
                // State exists only for an eligible funded call, even if no top-up
                // is needed. Remember the next id before the original can make it.
                __state = new Funding
                {
                    Owner = owner,
                    Economy = __instance,
                    NextFirmId = (int)bound.NextFirmId.GetValue(__instance)
                };
                TopUp(__state, savings, before, scaled, target);
            }
            catch (Exception error)
            {
                try
                { Undo(__state); }
                catch (Exception rollback) { Bridge.Fault("undoing a shop funding prefix fault", rollback); }
                __state = null;
                Bridge.Fault("funding a shop", error);
            }
        }

        private static void TopUp(Funding funding, float[] savings, float before, double scaled, double target)
        {
            float funded = WithFunding(before, scaled, target);
            if (!Finite(funded) || funded <= before)
                return;
            funding.Before = before;
            funding.Savings = savings;
            funding.Amount = (double)funded - before;
            funding.Pending = true;
            savings[funding.Owner] = funded;
            LogAction(string.Format(CultureInfo.InvariantCulture,
                "[Station Economy Compat] shop founding top-up: owner={0}, savings={1:R}, "
                + "scaled={2:R}, top-up={3:R}.", funding.Owner, before, scaled, funding.Amount));
        }

        internal static Exception Finalizer(object __result, Exception __exception, Funding __state)
        {
            try
            {
                if (__state == null || __state.Finished)
                    return __exception;
                __state.Finished = true;
                // A later record, news or save can throw after the capital has been spent.
                if (__result != null || MadeFirm(__state))
                    return __exception;
                Undo(__state);
                LogAction("[Station Economy Compat] shop founding failed: owner=" + __state.Owner
                    + (__exception == null ? "." : ", original exception=" + __exception.GetType().Name + "."));
            }
            catch (Exception error) { Bridge.Fault("finishing funded shop founding", error); }
            return __exception;
        }
    }
}
