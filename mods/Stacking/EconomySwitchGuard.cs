using System;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal static class EconomySwitchGuard
    {
        internal static bool Installed;
        private static bool gaveUp;
        private static bool itemOps = true;
        internal static Func<Type> FindType = () => AccessTools.TypeByName("StationEconomy.Stacking");
        internal static Func<PropertyInfo> FindOn = () =>
            AccessTools.Property(AccessTools.TypeByName("StationEconomy.Stacking"), "On");
        internal static Func<Type> FindCompatType = () => AccessTools.TypeByName("StationEconomy.Compat");
        internal static Func<PropertyInfo> FindItemOps = () =>
            AccessTools.Property(AccessTools.TypeByName("StationEconomy.Compat"), "ItemOps");
        internal static Action<Harmony, MethodInfo, HarmonyMethod> Patch =
            (harmony, target, postfix) => harmony.Patch(target, postfix: postfix);

        private static bool TypeFits(Type type) =>
            type != null && type.IsAbstract && type.IsSealed && !type.ContainsGenericParameters
            && (type.IsPublic || type.IsNestedPublic);

        internal static bool GetterFits(MethodInfo getter) =>
            NamedGetterFits(getter, "On");

        private static bool NamedGetterFits(MethodInfo getter, string name) =>
            getter != null && getter.Name == "get_" + name && getter.IsSpecialName && TypeFits(getter.DeclaringType)
            && PatchSupport.MethodFits(getter, typeof(bool), true, true);

        internal static bool Fits(Type type, PropertyInfo property) => PropertyFits(type, property, "On");

        internal static bool ItemOpsFits(Type type, PropertyInfo property) => PropertyFits(type, property, "ItemOps");

        private static bool PropertyFits(Type type, PropertyInfo property, string name) =>
            TypeFits(type) && property != null && property.DeclaringType == type && property.Name == name
            && property.PropertyType == typeof(bool) && property.GetIndexParameters().Length == 0
            && NamedGetterFits(property.GetGetMethod(), name);

        internal static void TryInstall()
        {
            Harmony harmony = null;
            MethodInfo target = null, postfix = null;
            try
            {
                if (!Bridge.Active || Runtime.Mode != StackMode.Economy || !Bridge.Installed || Installed || gaveUp)
                    return;
                Type type = FindType();
                PropertyInfo property = FindOn();
                if (!Fits(type, property))
                {
                    gaveUp = true;
                    Bridge.Report("economy switch shape", "Station Economy's stacking switch is laid out differently; "
                        + "its switch was not patched.");
                    return;
                }
                target = property.GetGetMethod();
                postfix = AccessTools.Method(typeof(EconomySwitchGuard), nameof(Postfix));
                harmony = new Harmony(Bridge.HarmonyId);
                Patch(harmony, target, new HarmonyMethod(postfix) { priority = Priority.Last });
                Installed = true;
                ReadItemOps();
            }
            catch (Exception error)
            {
                gaveUp = true;
                Installed = false;
                PatchSupport.Remove(harmony, target, postfix,
                    "removing an incomplete stacking switch patch", Bridge.Fault);
                Bridge.Fault("connecting Station Economy's stacking switch", error);
            }
        }

        private static void ReadItemOps()
        {
            // Economy installs its stacking patches only when item operations is on at startup.
            itemOps = true;
            try
            {
                Type type = FindCompatType();
                PropertyInfo property = FindItemOps();
                if (!ItemOpsFits(type, property))
                {
                    Bridge.Report("economy item operations shape", "Station Economy's item operations switch "
                        + "was not found or is laid out differently; assuming item operations is on.");
                    return;
                }
                itemOps = ((Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), property.GetGetMethod()))();
            }
            catch (Exception error) { Bridge.Fault("reading Station Economy's item operations", error); }
        }

        internal static void Reset()
        {
            Installed = gaveUp = false;
            itemOps = true;
        }

        // A postfix leaves exceptions from Station Economy's getter untouched.
        internal static void Postfix(ref bool __result)
        {
            try
            {
                if (!Installed || !itemOps || !Bridge.Active || !Bridge.Installed || Runtime.Mode != StackMode.Economy)
                    return;
                if (__result)
                {
                    EconomyStackingNote.Cancel();
                    return;
                }
                if (!Bridge.Switch("enabled") || !Bridge.Switch("economy_stacking"))
                    return;
                __result = true;
            }
            catch (Exception error)
            {
                Bridge.Fault("keeping Station Economy's stacking on", error);
                return;
            }
            try
            { EconomyStackingNote.Observe(); }
            catch (Exception error) { Bridge.Fault("announcing Station Economy's stacking", error); }
        }
    }
}
