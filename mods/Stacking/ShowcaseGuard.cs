using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Stacking
{
    internal static class ShowcaseGuard
    {
        internal static bool Installed;
        private static bool gaveUp;
        internal static Func<MethodInfo> FindTotal = () =>
            AccessTools.Method(typeof(ShowcaseHelper), "GetTypeTotalValue", new[] { typeof(string) });
        internal static Func<MethodInfo> FindWater = () =>
            AccessTools.Method(typeof(ShowcaseHelper), "GetMostCommonWaterTypeInDisplay", Type.EmptyTypes);
        internal static Action<Harmony, MethodInfo, HarmonyMethod> Patch =
            (harmony, target, postfix) => harmony.Patch(target, postfix: postfix);
        internal static Action<Harmony, MethodInfo, HarmonyMethod> Reverse = (harmony, target, standin) =>
            harmony.CreateReversePatcher(target, standin).Patch(HarmonyReversePatchType.Original);
        internal static Func<List<GameItem>> Items = () => EmporiumEntry.Instance?.showcaseElement?.childItems;
        internal static Func<GameItem, List<string>> Types = item => item.GetGameItemType();
        internal static Func<GameItem, long> UnitValue = item => OriginalValue(item, false, true, true, false, 0);
        internal static Func<GameItem, long> CurrentValue = GameValue.ReadCurrentValue;

        // Harmony supplies the original body in memory, without other mods' prefixes,
        // transpilers or postfixes. Never change a live stack's count to price one unit.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long OriginalValue(GameItem item,
            bool retail, bool children, bool events, bool force, long extra)
            => throw new InvalidOperationException("The showcase's one-unit reader is not connected.");

        internal static bool Fits(MethodInfo method, Type result, bool isStatic, params Type[] arguments) =>
            PatchSupport.MethodFits(method, result, isStatic, true, arguments);

        internal static bool Readable(PropertyInfo property, Type value, bool isStatic)
        {
            MethodInfo getter = property?.GetGetMethod();
            return property != null && property.PropertyType == value && property.GetIndexParameters().Length == 0
                && Fits(getter, value, isStatic);
        }

        internal static bool ReadersFit() =>
            Readable(AccessTools.Property(typeof(EmporiumEntry), "Instance"), typeof(EmporiumEntry), true)
            && Readable(AccessTools.Property(typeof(EmporiumEntry), "showcaseElement"),
                typeof(GameGridInventory), false)
            && Readable(AccessTools.Property(typeof(GameGridInventory), "childItems"), typeof(List<GameItem>), false)
            && Readable(AccessTools.Property(typeof(GameItem), "unitCount"), typeof(int), false)
            && Fits(AccessTools.Method(typeof(GameItem), "GetGameItemType", Type.EmptyTypes),
                typeof(List<string>), false)
            && GameValue.FindCurrentValueMethod() != null;

        internal static void TryInstall()
        {
            Harmony harmony = null;
            MethodInfo total = null, postfix = null;
            try
            {
                if (!Bridge.Active || Runtime.Mode != StackMode.Economy || Installed || gaveUp)
                    return;
                total = FindTotal();
                if (!Fits(total, typeof(int), true, typeof(string)) || !ReadersFit())
                {
                    gaveUp = true;
                    Bridge.Report("showcase shape",
                        "the showcase has an unexpected shape; its buyer values were not patched.");
                    return;
                }
                // This routine is neither patched nor read. Its shape is only a note
                // and must not prevent the independent buyer-tier patch connecting.
                try
                {
                    if (!Fits(FindWater(), typeof(string), true))
                        Bridge.Report("showcase water shape", "the showcase water routine has an unexpected shape; "
                            + "it is not patched and buyer-tier values are unaffected.");
                }
                catch (Exception)
                {
                    Bridge.Report("showcase water shape", "the showcase water routine could not be checked; "
                        + "it is not patched and buyer-tier values are unaffected.");
                }
                harmony = new Harmony(Bridge.HarmonyId);
                Reverse(harmony, GameValue.FindCurrentValueMethod(),
                    new HarmonyMethod(AccessTools.Method(typeof(ShowcaseGuard), nameof(OriginalValue))));
                postfix = AccessTools.Method(typeof(ShowcaseGuard), nameof(Postfix));
                Patch(harmony, total, new HarmonyMethod(postfix) { priority = Priority.Last });
                Installed = true;
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                PatchSupport.Remove(harmony, total, postfix, "removing an incomplete showcase patch", Bridge.Fault);
                Bridge.Fault("connecting the showcase values", error);
            }
        }

        internal static void Reset() { Installed = gaveUp = false; }

        private static void Mismatch() => Bridge.Report("showcase value mismatch",
            "showcase values differ from the game's one-unit sum; leaving the original buyer value. "
                + "Check other value mods; showcase_stack_value can be switched off.");

        internal static void Postfix(string __0, ref int __result)
        {
            try
            {
                if (!Installed || !Bridge.Active || Runtime.Mode != StackMode.Economy
                    || !Bridge.On() || !Bridge.Switch("showcase_stack_value") || string.IsNullOrEmpty(__0))
                    return;
                List<GameItem> items = Items();
                if (items == null)
                    return;
                decimal original = 0, extra = 0;
                foreach (GameItem item in items)
                {
                    if (ReferenceEquals(item, null))
                    {
                        Mismatch();
                        return;
                    }
                    List<string> types = Types(item);
                    if (types == null)
                    {
                        Mismatch();
                        return;
                    }
                    if (!types.Contains(__0) && !(__0 == "MATERIAL" && types.Contains("ENERGY_CELL")))
                        continue;
                    int count = item.unitCount;
                    if (count < 1)
                    {
                        Bridge.Report("showcase invalid count",
                            "a showcase item has an invalid unit count; leaving the original buyer value.");
                        return;
                    }
                    long unit = UnitValue(item);
                    // A rival may multiply CurrentValue generally, including during a
                    // vending night. Comparing to the unpatched reader detects that.
                    if (unit < 0 || unit > int.MaxValue || CurrentValue(item) != unit)
                    {
                        Mismatch();
                        return;
                    }
                    original += unit;
                    extra += (decimal)unit * (count - 1);
                }
                // Also protects against changes to the type test or showcase routine.
                // If an int overflow would have occurred in the game, leave it alone.
                if (original != __result)
                {
                    Mismatch();
                    return;
                }
                if (extra > 0)
                    __result = (int)Math.Min(int.MaxValue, original + extra);
            }
            catch (Exception error) { Bridge.Fault("counting showcase stack values", error); }
        }
    }

    internal static class ShowcaseCountGuard
    {
        internal static bool Installed;
        private static bool gaveUp;
        // The game multiplies the count by a per-cent step; stay far below an int's overflow.
        internal const int Most = 1000000;
        internal static Func<MethodInfo> FindCount = () =>
            AccessTools.Method(typeof(ShowcaseHelper), "GetShowCaseContainItemCount", new[] { typeof(string) });
        internal static Func<bool> ReadersFit = () => ShowcaseGuard.ReadersFit()
            && ShowcaseGuard.Readable(AccessTools.Property(typeof(GameItem), "identifier"), typeof(string), false);
        internal static Action<Harmony, MethodInfo, HarmonyMethod> Patch =
            (harmony, target, postfix) => harmony.Patch(target, postfix: postfix);

        internal static void Reset() { Installed = gaveUp = false; }

        internal static void TryInstall()
        {
            Harmony harmony = null;
            MethodInfo target = null, postfix = null;
            try
            {
                if (!Bridge.Active || (Runtime.Mode != StackMode.Own && Runtime.Mode != StackMode.Economy)
                    || Installed || gaveUp)
                    return;
                target = FindCount();
                if (!ShowcaseGuard.Fits(target, typeof(int), true, typeof(string)) || !ReadersFit())
                {
                    gaveUp = true;
                    Bridge.Report("showcase count shape",
                        "the showcase item count has an unexpected shape; its stack counts were not patched.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                postfix = AccessTools.Method(typeof(ShowcaseCountGuard), nameof(Postfix));
                Patch(harmony, target, new HarmonyMethod(postfix) { priority = Priority.Last });
                Installed = true;
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                PatchSupport.Remove(harmony, target, postfix,
                    "removing an incomplete showcase count patch", Bridge.Fault);
                Bridge.Fault("connecting the showcase item count", error);
            }
        }

        internal static void Postfix(string __0, ref int __result)
        {
            try
            {
                if (!Installed || !Bridge.Active
                    || (Runtime.Mode != StackMode.Own && Runtime.Mode != StackMode.Economy)
                    || !(Runtime.Mode == StackMode.Own ? EngineRules.On : Bridge.On())
                    || !Bridge.Switch("showcase_stack_value"))
                    return;
                List<GameItem> items = ShowcaseGuard.Items();
                if (items == null)
                    return;
                long objects = 0, extra = 0;
                foreach (GameItem item in items)
                {
                    if (ReferenceEquals(item, null))
                    {
                        Mismatch();
                        return;
                    }
                    if (item.identifier != __0)
                        continue;
                    int count = item.unitCount;
                    if (count < 1)
                    {
                        Bridge.Report("showcase count invalid units",
                            "a showcase item has an invalid unit count; leaving the original item count.");
                        return;
                    }
                    objects++;
                    extra += count - 1;
                }
                // The game counts objects. Another mod may already count stack units.
                // Recount before changing anything, including when a later item is faulty.
                if (objects != __result)
                {
                    Mismatch();
                    return;
                }
                if (extra > 0)
                    __result = (int)Math.Min(Most, objects + extra);
            }
            catch (Exception error) { Bridge.Fault("counting showcase stack items", error); }
        }

        private static void Mismatch() => Bridge.Report("showcase count mismatch",
            "the showcase item count differs from the object count; leaving the original item count. "
                + "Check other stack mods; showcase_stack_value can be switched off.");
    }
}
