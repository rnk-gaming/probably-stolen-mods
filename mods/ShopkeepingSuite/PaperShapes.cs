using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ShopkeepingSuite
{
    internal static partial class PaperWindow
    {
        private const BindingFlags Public = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        internal static Action Verify = CheckShape;
        internal static Func<MethodInfo> ElementGet = () => typeof(PaperUI).GetMethod("Get", Public, null, new[] {
            typeof(string) }, null);
        internal static Func<PropertyInfo> ElementRect = () => typeof(CustomUIElement).GetProperty("Rect", Public);
        internal static Func<MethodInfo> ElementHas = () => typeof(PaperUI).GetMethod("Has", Public, null, new[] {
            typeof(string) }, null);
        private static bool canRotate;
        internal static bool rotationFailed;
        private static Func<PaperUI, string, CustomUIElement> getElement;
        private static Func<CustomUIElement, UnityEngine.RectTransform> getRect;
        private static Func<PaperUI, string, bool> hasElement;
        internal static bool RotationShape(MethodInfo get, PropertyInfo rect) => Method(get,
            typeof(CustomUIElement), false, typeof(string)) && get.DeclaringType == typeof(PaperUI) && rect != null
            && rect.DeclaringType == typeof(CustomUIElement) && rect.GetIndexParameters().Length == 0
                && rect.PropertyType == typeof(UnityEngine.RectTransform) && Method(rect.GetGetMethod(),
                typeof(UnityEngine.RectTransform), false) && Method(ElementHas(), typeof(bool), false,
                    typeof(string)) && ElementHas().DeclaringType == typeof(PaperUI);
        private static void RotationFault(Exception error)
        {
            if (rotationFailed)
                return;
            rotationFailed = true;
            canRotate = false;
            SuiteMod.Fault("paper stamp turn", error);
        }

        private static void BindRotation()
        {
            canRotate = false;
            if (rotationFailed)
                return;
            try
            {
                MethodInfo get = ElementGet();
                PropertyInfo rect = ElementRect();
                if (!RotationShape(get, rect))
                    return;
                getElement = (Func<PaperUI, string, CustomUIElement>)Delegate.CreateDelegate(typeof(Func<PaperUI,
                    string, CustomUIElement>), get);
                getRect = (Func<CustomUIElement,
                    UnityEngine.RectTransform>)Delegate.CreateDelegate(typeof(Func<CustomUIElement,
                    UnityEngine.RectTransform>), rect.GetGetMethod());
                hasElement = (Func<PaperUI, string, bool>)Delegate.CreateDelegate(typeof(Func<PaperUI, string,
                    bool>), ElementHas());
                canRotate = true;
            }
            catch (Exception error)
            {
                RotationFault(error);
            }
        }

        internal static Func<MethodInfo> PageSelector = () => AccessTools.Method(typeof(PaperUI), "FlipTo", new[] {
            typeof(int) });
        private static void Require(bool yes, string name)
        {
            if (!yes)
                throw new InvalidOperationException("PaperUI " + name + " is laid out differently");
        }

        internal static bool Method(MethodInfo method, Type returns, bool isStatic, params Type[] args)
            => method != null && method.IsPublic && !method.ContainsGenericParameters
            && method.IsStatic == isStatic && method.ReturnType == returns && method.GetParameters().Select(p
                => p.ParameterType).SequenceEqual(args);
        private static void Property(PropertyInfo property, Type type) => Require(property != null
            && property.GetIndexParameters().Length == 0 && property.PropertyType == type
            && Method(property.GetGetMethod(), type, false), property?.Name ?? "property");
        internal static void CheckShape()
        {
            Type p = typeof(PaperUI);
            Require(p.IsClass && !p.ContainsGenericParameters, "type");
            Require(Method(typeof(PaperUI).GetMethod("Create", Public, null, new[] { typeof(string), typeof(string),
                typeof(float), typeof(float), typeof(string) }, null), p, true, typeof(string), typeof(string),
                typeof(float), typeof(float), typeof(string)), "Create");
            Require(Method(typeof(PaperUI).GetMethod("AddPage", Public), p, false, typeof(string), typeof(string)),
                "AddPage");
            Require(Method(typeof(PaperUI).GetMethod("AddText", Public), p, false, typeof(float), typeof(float),
                typeof(float), typeof(float), typeof(string), typeof(string), typeof(string), typeof(string),
                typeof(float)), "AddText");
            Require(Method(typeof(PaperUI).GetMethod("AddLine", Public), p, false, typeof(float), typeof(float),
                typeof(float), typeof(float), typeof(float), typeof(string), typeof(string), typeof(string)),
                "AddLine");
            Require(Method(typeof(PaperUI).GetMethod("SetChrome", Public), p, false, typeof(bool), typeof(bool),
                typeof(bool), typeof(bool)), "SetChrome");
            Require(Method(p.GetMethod("AddIconButton", Public), p, false, typeof(float), typeof(float),
                typeof(float), typeof(float), typeof(string), typeof(Action), typeof(string), typeof(string),
                typeof(string)), "AddIconButton");
            Require(Method(p.GetMethod("AddImage", Public), p, false, typeof(float), typeof(float), typeof(float),
                typeof(float), typeof(string), typeof(string), typeof(string)), "AddImage");
            Require(Method(p.GetMethod("SetVisible", Public), p, false, typeof(string), typeof(bool)), "SetVisible");
            BindRotation(); // Optional: missing members leave an upright stamp.
            Require(Method(typeof(PaperAssets).GetMethod("FromMod", Public), typeof(UnityEngine.Sprite), true,
                typeof(string), typeof(string)), "PaperAssets.FromMod");
            EventInfo closed = p.GetEvent("Closed", Public);
            Require(closed != null && closed.EventHandlerType == typeof(Action<PaperUI>)
                && Method(closed.GetAddMethod(), typeof(void), false, typeof(Action<PaperUI>)), "Closed");
            Require(Method(typeof(PaperUI).GetMethod("Show", Public), p, false), "Show");
            Require(Method(typeof(PaperUI).GetMethod("Close", Public), typeof(void), false), "Close");
            Require(Method(typeof(PaperUI).GetMethod("SetText", Public), p, false, typeof(string), typeof(string)),
                "SetText");
            Property(typeof(PaperUI).GetProperty("IsAlive", Public), typeof(bool));
            Property(typeof(PaperUI).GetProperty("IsVisible", Public), typeof(bool));
            Property(typeof(PaperUI).GetProperty("CurrentPage", Public), typeof(int));
            MethodInfo select = NavigationMethod();
            Require(Method(select, typeof(void), false, typeof(int)) && select.DeclaringType == p, "FlipTo");
            EventInfo shown = typeof(PaperUI).GetEvent("PageShown", Public);
            Require(shown != null && shown.EventHandlerType == typeof(Action<PaperUI, int>)
                && Method(shown.GetAddMethod(), typeof(void), false, typeof(Action<PaperUI, int>)), "PageShown");
        }

        internal static Action<int> Navigation(object paper, MethodInfo select, Func<int> current)
        {
            Require(Method(select, typeof(void), false, typeof(int))
            && select.DeclaringType.IsInstanceOfType(paper), "FlipTo");
            var navigate = (Action<int>)Delegate.CreateDelegate(typeof(Action<int>), paper, select);
            return index =>
            {
                if (current() != index)
                    navigate(index);
            };
        }

        private static MethodInfo navigationMethod;
        private static Func<MethodInfo> navigationLookup;
        private static MethodInfo NavigationMethod()
        {
            if (navigationLookup != PageSelector)
            {
                navigationMethod = PageSelector();
                navigationLookup = PageSelector;
            }
            return navigationMethod;
        }

        private static Action verifiedShape;
        private static void EnsureShape()
        {
            if (verifiedShape == Verify)
                return;
            Verify();
            verifiedShape = Verify;
        }
    }
}
