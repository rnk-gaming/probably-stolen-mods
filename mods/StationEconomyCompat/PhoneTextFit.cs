using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace StationEconomyCompat
{
    internal static partial class Bridge
    {
        // All phone texts come from one private static maker: place, line, size, colour,
        // alignment and boldness in; the created text out.
        internal static bool FitInstalled;
        internal static Func<MethodInfo> FindText = () => AccessTools.Method("StationEconomy.PhoneUI:T");
        internal static Func<bool> FitOn = () =>
            StationEconomyCompatMod.FitText == null || StationEconomyCompatMod.FitText.Value;
        internal static Func<int> FitShare = () => StationEconomyCompatMod.FitShare == null
            ? Rules.DefaultShare : StationEconomyCompatMod.FitShare.Value;
        internal static Action<TMPro.TMP_Text, float, float> Shrink = (text, most, least) =>
        {
            text.fontSizeMax = most;
            text.fontSizeMin = least;
            text.enableAutoSizing = true;
        };

        internal static bool TextFits(MethodInfo method)
        {
            if (method == null || !method.IsStatic || method.ContainsGenericParameters
                || !typeof(TMPro.TMP_Text).IsAssignableFrom(method.ReturnType))
                return false;
            return PatchShape.ParametersFit(method, typeof(RectTransform), typeof(string), typeof(float),
                typeof(Color), typeof(TMPro.TextAlignmentOptions), typeof(bool));
        }

        // Station Economy makes all phone texts here. Keep its requested size as the maximum.
        internal static void AfterText(object __result, float __2)
        {
            try
            {
                if (!FitInstalled || !FitOn() || !(__result is TMPro.TMP_Text text) || (object)text == null)
                    return;
                float least = Rules.Smallest(__2, FitShare());
                if (float.IsNaN(least) || least <= 0f || least >= __2)
                    return;
                Shrink(text, __2, least);
            }
            catch (Exception error) { Fault("fitting a phone text", error); }
        }

        internal static void TryInstallFit()
        {
            MethodInfo text = null;
            try
            {
                if (FitInstalled)
                    return;
                text = FindText();
                if (text == null)
                    return;
                if (!TextFits(text))
                {
                    if (faulted.Add("text shape"))
                    {
                        LocalMods.ReportNotes.Refused("Station Economy's phone texts are made differently.");
                        Log("[Station Economy Compat] Station Economy's phone texts are made differently; "
                            + "they are left as they are.");
                    }
                    return;
                }
                new Harmony(HarmonyId).Patch(text, postfix: new HarmonyMethod(typeof(Bridge), nameof(AfterText)));
                FitInstalled = true;
            }
            catch (Exception error)
            {
                FitInstalled = false;
                try
                { RemovePatch(text, AccessTools.Method(typeof(Bridge), nameof(AfterText))); }
                catch (Exception) { }
                Fault("installing the text fit", error);
            }
        }
    }
}
