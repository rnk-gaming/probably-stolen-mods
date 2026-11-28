using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace StationEconomyCompat
{
    internal static class EnglishPreviews
    {
        internal static bool Active, Installed, shapeSaid;
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.Previews == null || StationEconomyCompatMod.Previews.Value;
        internal static Func<Type> FindType = () => AccessTools.TypeByName("StationEconomy.PhoneUI");
        internal static Func<MethodInfo> FindClip = () => AccessTools.Method("StationEconomy.PhoneUI:Clip");
        internal static Func<GUIStyle, string, float> Measure = MeasureText;
        private static Func<string, string> translate;
        private static GUIContent measuredText;

        private static float MeasureText(GUIStyle style, string text)
        {
            // CalcSize consumes the content synchronously; retain no preview text between calls.
            if (measuredText == null)
                measuredText = new GUIContent();
            measuredText.text = text;
            try
            { return style.CalcSize(measuredText).x; }
            finally { measuredText.text = null; }
        }

        internal static bool Fits(Type type, MethodInfo clip, MethodInfo translator) =>
            PhoneTextShape.Fits(type, clip, translator, "Clip", typeof(string), typeof(GUIStyle), typeof(float));

        internal static void TryInstall()
        {
            MethodInfo target = null;
            try
            {
                if (!Active || Installed)
                    return;
                Type type = FindType();
                if (type == null)
                    return; // Not loaded yet: another asset/game hook retries.
                MethodInfo clip = FindClip(), translator = EnglishNames.FindTranslate();
                if (!Fits(type, clip, translator))
                {
                    Bridge.SayShape(ref shapeSaid,
                        "[Station Economy Compat] Station Economy's preview clipping has changed shape; "
                        + "this part is left off.");
                    return;
                }
                translate = (Func<string, string>)translator.CreateDelegate(typeof(Func<string, string>));
                target = clip;
                new Harmony(Bridge.HarmonyId).Patch(target,
                    prefix: new HarmonyMethod(typeof(EnglishPreviews), nameof(Prefix)));
                Installed = true;
                Bridge.Log("[Station Economy Compat] cutting long lines after they are translated.");
            }
            catch (Exception error)
            {
                Installed = false;
                translate = null;
                Bridge.Guard("removing English preview patch",
                    () => Bridge.RemovePatch(target, AccessTools.Method(typeof(EnglishPreviews), nameof(Prefix))));
                Bridge.Fault("installing English previews", error);
            }
        }

        internal static void Disable()
        {
            Active = false;
            Installed = false;
            translate = null;
        }

        internal static bool Prefix(string __0, GUIStyle __1, float __2, ref string __result)
        {
            try
            {
                if (!Active || !Installed || string.IsNullOrEmpty(__0) || !EnglishPreviewRules.HasChinese(__0) || !On())
                    return true;
                string text = __0.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
                string marker = text.StartsWith(EnglishPreviewRules.ReplyMarker, StringComparison.Ordinal)
                    ? EnglishPreviewRules.ReplyMarker : "";
                string rest = text.Substring(marker.Length);
                string english = translate(rest);
                if (english == null || string.Equals(english, rest, StringComparison.Ordinal))
                    return true;
                string shownMarker = marker.Length == 0 ? "" : translate(marker);
                // Do all fallible work before touching the result so a fault can use the original.
                string result = marker + EnglishPreviewRules.CutMeasured(english, shownMarker, __2,
                    __1, (style, line) => Measure(style, line));
                __result = result;
                return false;
            }
            catch (Exception error)
            {
                Bridge.Fault("cutting English previews", error);
                return true;
            }
        }
    }
}
