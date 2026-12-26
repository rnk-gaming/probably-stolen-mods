using System;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal static class TooltipValue
    {
        private const string UnitKey = "mech_tooltip_unit_barter";
        private const string TotalKey = "mech_tooltip_total_barter";
        private const string EstimateKey = "mech_tooltip_est_value";
        [ThreadStatic] private static GameItem unitItem;
        [ThreadStatic] private static (object Unit, object Total) prices;
        private static bool tried;
        internal static Func<MethodInfo> FindTooltip = () =>
            AccessTools.DeclaredMethod(typeof(GameItemElement), "GetTooltipBasic", Type.EmptyTypes);
        internal static Func<MethodInfo> FindMechanic = () => AccessTools.DeclaredMethod(typeof(LocHelper),
            "GetLocalizedMechanic", new[] { typeof(string), typeof(object[]) });
        internal static Func<GameItem, long> ReadCurrentValue = GameValue.ReadCurrentValue;

        internal static void Reset() => tried = false;

        internal static bool ReadingUnit(GameItem item) => ReferenceEquals(unitItem, item);

        internal static bool ShapeFits(MethodInfo tooltip, MethodInfo mechanic) =>
            PatchSupport.MethodFits(tooltip, typeof(RichTextBuilder), false, false)
            && !tooltip.IsGenericMethod && typeof(GameItemElement).IsAssignableFrom(tooltip.DeclaringType)
            && PatchSupport.MethodFits(mechanic, typeof(string), true, true, typeof(string), typeof(object[]))
            && !mechanic.IsGenericMethod && GameValue.FindCurrentValueMethod() != null;

        internal static void TryInstall()
        {
            if (tried)
                return;
            tried = true;
            Harmony harmony = null;
            MethodInfo tooltip = null, mechanic = null, prefix = null, finalizer = null, replace = null;
            try
            {
                tooltip = FindTooltip();
                mechanic = FindMechanic();
                if (!ShapeFits(tooltip, mechanic))
                {
                    Bridge.Report("tooltip value shape",
                        "the game's stack tooltip or value reader has an unexpected shape; leaving the game's values.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                prefix = AccessTools.DeclaredMethod(typeof(TooltipValue), nameof(TooltipPrefix));
                finalizer = AccessTools.DeclaredMethod(typeof(TooltipValue), nameof(TooltipFinalizer));
                replace = AccessTools.DeclaredMethod(typeof(TooltipValue), nameof(MechanicPrefix));
                harmony.Patch(tooltip, prefix: new HarmonyMethod(prefix), finalizer: new HarmonyMethod(finalizer));
                harmony.Patch(mechanic, prefix: new HarmonyMethod(replace));
            }
            catch (Exception error)
            {
                const string removing = "removing an incomplete stack tooltip patch";
                PatchSupport.Remove(harmony, mechanic, replace, removing, Bridge.Fault);
                PatchSupport.Remove(harmony, tooltip, prefix, removing, Bridge.Fault);
                PatchSupport.Remove(harmony, tooltip, finalizer, removing, Bridge.Fault);
                Bridge.Fault("connecting the stack tooltip values", error);
            }
        }

        [HarmonyPriority(Priority.First)]
        private static void TooltipPrefix(GameItem __instance, out (object Unit, object Total) __state)
        {
            __state = prices;
            prices = default;
            try
            {
                StackMode mode = Runtime.Mode;
                if (!Bridge.Active || (mode != StackMode.Own && mode != StackMode.Economy)
                    || !EngineRules.IsStack(__instance))
                    return;
                // Station Economy multiplies sale values only for items without a stacking callback.
                if (mode == StackMode.Economy && StackCallbackOwners.HasCallbacks(__instance))
                    return;
                if (mode == StackMode.Own
                    && (!ForeignStackValue.TryHandles(__instance, GameValue.FindCurrentValueMethod(), out bool foreign)
                        || foreign))
                    return;
                long unit = ReadUnit(__instance);
                if (unit > 0)
                    prices = (unit, EngineRules.Times(unit, __instance.unitCount));
            }
            catch (Exception error)
            {
                Bridge.Fault("showing a stack's estimated value", error);
            }
        }

        // Harmony passes through the game's own exception. Restore the outer scope even on an early exit.
        private static void TooltipFinalizer((object Unit, object Total) __state) => prices = __state;

        private static void MechanicPrefix(string __0, object[] __1)
        {
            if (prices.Unit == null)
                return;
            if (__0 != UnitKey && __0 != TotalKey && __0 != EstimateKey)
                return;

            // An exact object[] accepts the boxed replacement. The estimate also carries the base value.
            bool estimate = __0 == EstimateKey;
            bool fits = __1?.GetType() == typeof(object[]) && __1.Length == (estimate ? 2 : 1)
                && __1[0] is long && (!estimate || __1[1] is long);
            if (fits)
                __1[0] = __0 == TotalKey ? prices.Total : prices.Unit;
            // Keep the mark only after a successful unit lookup, for the paired total.
            if (!fits || __0 != UnitKey)
                prices = default;
        }

        private static long ReadUnit(GameItem item)
        {
            GameItem previous = unitItem;
            unitItem = item;
            try
            {
                return ReadCurrentValue(item);
            }
            finally
            {
                unitItem = previous;
            }
        }
    }
}
