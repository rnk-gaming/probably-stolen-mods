using System;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Read one item's estimate without changing the stack or bypassing other value mods.
    internal static class TooltipValue
    {
        [ThreadStatic] private static GameItem unitItem;
        private static readonly Lazy<bool> ready = new Lazy<bool>(ShapeFits);
        internal static Func<MethodInfo> FindBase = () =>
            AccessTools.Method(typeof(GameItem), "GetBaseValue", Type.EmptyTypes);
        internal static Func<MethodInfo> FindMechanic = () =>
            AccessTools.Method(typeof(LocHelper), "GetLocalizedMechanic", new[] { typeof(string), typeof(object[]) });
        internal static Func<bool> ReadersReady = () => ready.Value;
        internal static Func<GameItem, long> ReadCurrentValue = GameValue.ReadCurrentValue;
        internal static Func<GameItem, long> BaseValue = ReadBaseValue;
        internal static Func<string, object[], string> Mechanic = ReadMechanic;

        internal static bool ReadingUnit(GameItem item) => ReferenceEquals(unitItem, item);

        internal static bool ShapeFits() =>
            PatchSupport.MethodFits(FindBase(), typeof(long), false, true)
                && PatchSupport.MethodFits(FindMechanic(), typeof(string), true, true,
                    typeof(string), typeof(object[]))
                && GameValue.FindCurrentValueMethod() != null;

        internal static void Add(RichTextBuilder builder, GameItem item)
        {
            try
            {
                StackMode mode = Runtime.Mode;
                if (!Bridge.Active || builder == null || (mode != StackMode.Own && mode != StackMode.Economy)
                    || !EngineRules.IsStack(item))
                    return;
                // Station Economy multiplies sale values only for items without a stacking callback.
                if (mode == StackMode.Economy && StackCallbackOwners.HasCallbacks(item))
                    return;
                if (!ReadersReady())
                {
                    Bridge.Report("tooltip value shape",
                        "the game's value readers have an unexpected shape; stack tooltip values were not added.");
                    return;
                }
                if (mode == StackMode.Own
                    && (!ForeignStackValue.TryHandles(item, GameValue.FindCurrentValueMethod(), out bool foreign)
                        || foreign))
                    return;
                long unit = ReadUnit(item);
                if (unit <= 0)
                    return;
                // Finish every read and format before appending either value line.
                string single = Mechanic("mech_tooltip_est_value", new object[] { unit, BaseValue(item) });
                string total = string.Format(CultureInfo.InvariantCulture, TextTable.Get(TextKeys.TooltipStackValue),
                    EngineRules.Times(unit, item.unitCount));
                EngineRules.Line(builder, single);
                EngineRules.Line(builder, total);
            }
            catch (Exception error)
            {
                Bridge.Fault("showing a stack's estimated value", error);
            }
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

        // Separate bodies keep missing game members inside Add's exception guard, including JIT binding faults.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long ReadBaseValue(GameItem item) => item.GetBaseValue();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string ReadMechanic(string key, object[] args) => LocHelper.GetLocalizedMechanic(key, args);
    }
}
