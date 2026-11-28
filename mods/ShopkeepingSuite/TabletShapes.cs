using System;
using System.Reflection;
using UnityEngine;

namespace ShopkeepingSuite
{
    internal static partial class Shapes
    {
        internal static Func<PropertyInfo> TabletInstance = () => typeof(EmporiumEntry).GetProperty("Instance",
        BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
        internal static Func<FieldInfo> TabletInteractables = ()
            => typeof(EmporiumEntry).GetField("storeInteractables", BindingFlags.Public | BindingFlags.Instance);
        internal static Func<FieldInfo> TabletPhysical = () => typeof(EmporiumEntry).GetField("storePhysical",
            BindingFlags.Public | BindingFlags.Instance);
        internal static Func<FieldInfo> TabletDayText = () => typeof(StoreCalendar).GetField("dayTMP",
            BindingFlags.Public | BindingFlags.Instance);
        internal static Func<Type> TabletType = () => typeof(StoreTablet);
        internal static string MissingTablet()
        {
            PropertyInfo instance = TabletInstance();
            MethodInfo getter = instance?.GetGetMethod();
            if (instance == null || instance.PropertyType != typeof(EmporiumEntry) || getter == null
                || !getter.IsStatic || instance.GetIndexParameters().Length != 0)
                return "EmporiumEntry.Instance property type/public getter/static";
            string missing = MissingPublicTabletField(TabletInteractables(), typeof(GameObject));
            if (missing != null)
                return "EmporiumEntry.storeInteractables " + missing;
            missing = MissingPublicTabletField(TabletPhysical(), typeof(GameObject));
            if (missing != null)
                return "EmporiumEntry.storePhysical " + missing;
            missing = MissingPublicTabletField(TabletDayText(), typeof(TMPro.TextMeshProUGUI));
            if (missing != null)
                return "StoreCalendar.dayTMP " + missing;
            Type tablet = TabletType();
            if (tablet == null || tablet.IsAbstract || !typeof(MonoBehaviour).IsAssignableFrom(tablet))
                return "StoreTablet component type";
            return null;
        }

        private static string MissingPublicTabletField(FieldInfo field, Type expected) => MissingField(field,
            expected, false) ?? (!field.IsPublic ? "field visibility" : null);
    }
}
