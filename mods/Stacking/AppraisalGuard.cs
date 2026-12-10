using System;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal static class AppraisalGuard
    {
        internal static Func<Type> FindType = () => AccessTools.TypeByName("StationEconomy.Stacking");
        internal static Func<MethodInfo> FindIdentical = () =>
            AccessTools.Method("StationEconomy.Stacking:Identical", new[] { typeof(GameItem), typeof(GameItem) });
        internal static Action<Harmony, MethodInfo, HarmonyMethod> Patch =
            (harmony, target, postfix) => harmony.Patch(target, postfix: postfix);
        internal static bool Installed;
        private static bool gaveUp;

        internal static bool Fits(Type type, MethodInfo method) =>
            type != null && method != null && method.DeclaringType == type && !method.IsGenericMethod
                && PatchSupport.MethodFits(method, typeof(bool), true, true, typeof(GameItem), typeof(GameItem));

        internal static void TryInstall()
        {
            Harmony harmony = null;
            MethodInfo target = null, postfix = null;
            try
            {
                if (!Bridge.Active || Installed || gaveUp || !Bridge.Running())
                    return;
                Type type = FindType();
                if (type == null)
                    return; // Workshop assemblies may arrive after ours.
                target = FindIdentical();
                if (!Fits(type, target))
                {
                    gaveUp = true;
                    Bridge.Report("appraisal shape", "Station Economy's item comparison is laid out differently; "
                        + "items for appraisal were not kept apart.");
                    return;
                }
                harmony = new Harmony(Bridge.HarmonyId);
                postfix = AccessTools.Method(typeof(AppraisalGuard), nameof(Postfix));
                Patch(harmony, target, new HarmonyMethod(postfix));
                Installed = true;
                Bridge.Report("appraisal installed", "items for appraisal are kept apart "
                    + "(with Station Economy's stacking).");
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                PatchSupport.Remove(harmony, target, postfix, "removing an incomplete appraisal patch", Bridge.Fault);
                Bridge.Fault("connecting items for appraisal to Station Economy", error);
            }
        }

        // As in TypeGuard: the loader removes the patches under Bridge.HarmonyId before a new install.
        internal static void Reset() => Installed = gaveUp = false;

        // Change the answer only after all reads succeed. No finalizer: Economy's
        // own exceptions must still reach its caller.
        private static void Postfix(GameItem __0, GameItem __1, ref bool __result)
        {
            try
            {
                if (!__result || !Installed || !Bridge.On())
                    return;
                if (!PackedMaterials.Pair(__0, __1))
                    __result = false;
                if (!__result || !Bridge.Switch("appraisal_items_apart"))
                    return;
                if ((!ReferenceEquals(__0, null) && Bridge.TagOn(__0.state, "APPRAISAL_ITEM"))
                    || (!ReferenceEquals(__1, null) && Bridge.TagOn(__1.state, "APPRAISAL_ITEM")))
                    __result = false;
            }
            catch (Exception error) { Bridge.Fault("keeping items for appraisal apart", error); }
        }
    }
}
