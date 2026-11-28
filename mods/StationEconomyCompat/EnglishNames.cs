using System;
using System.Reflection;
using HarmonyLib;

namespace StationEconomyCompat
{
    internal static class EnglishNames
    {
        internal const string LocType = "StationEconomy.Loc", MeType = "StationEconomy.Me";
        internal const string TranslateName = "T", EnglishName = "En", SurName = "Sur", GivName = "Giv",
            FullName = "Full";
        internal static bool Active, Installed;
        private static bool shapeSaid;
        internal static Func<MethodInfo> FindTranslate = () =>
            AccessTools.Method(AccessTools.TypeByName(LocType), TranslateName, new[] { typeof(string) });
        internal static Func<MethodInfo> FindEnglish = () =>
            AccessTools.PropertyGetter(AccessTools.TypeByName(LocType), EnglishName);
        internal static Func<MethodInfo> FindSur = () =>
            AccessTools.PropertyGetter(AccessTools.TypeByName(MeType), SurName);
        internal static Func<MethodInfo> FindGiv = () =>
            AccessTools.PropertyGetter(AccessTools.TypeByName(MeType), GivName);
        internal static Func<MethodInfo> FindFull = () =>
            AccessTools.PropertyGetter(AccessTools.TypeByName(MeType), FullName);
        internal static Func<bool> On = () =>
            StationEconomyCompatMod.Names == null || StationEconomyCompatMod.Names.Value;
        internal static Func<double> Clock = () =>
            System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
        private static Func<bool> inEnglish;
        private static ShopkeeperNameCache cache;

        private static bool GetterFits(MethodInfo getter, string name, Type result) =>
            getter != null && getter.IsPublic && getter.IsStatic && !getter.ContainsGenericParameters
            && getter.IsSpecialName && getter.Name == "get_" + name && getter.ReturnType == result
            && getter.GetParameters().Length == 0;

        // Inspect metadata without initialising Station Economy's translator or name providers.
        internal static bool Fits(MethodInfo translate, MethodInfo english,
            MethodInfo sur, MethodInfo giv, MethodInfo full)
            => PatchShape.TranslatorFits(translate) && GetterFits(english, EnglishName, typeof(bool))
                && GetterFits(sur, SurName, typeof(string)) && GetterFits(giv, GivName, typeof(string))
                && GetterFits(full, FullName, typeof(string));

        internal static void TryInstall()
        {
            MethodInfo translate = null;
            try
            {
                if (!Active || Installed)
                    return;
                translate = FindTranslate();
                MethodInfo english = FindEnglish(), sur = FindSur(), giv = FindGiv(), full = FindFull();
                if (translate == null && english == null && sur == null && giv == null && full == null)
                    return;
                if (!Fits(translate, english, sur, giv, full))
                {
                    Bridge.SayShape(ref shapeSaid,
                        "[Station Economy Compat] Station Economy's name translation has changed shape; "
                        + "this part is left off.");
                    return;
                }
                inEnglish = (Func<bool>)english.CreateDelegate(typeof(Func<bool>));
                cache = new ShopkeeperNameCache((Func<string>)sur.CreateDelegate(typeof(Func<string>)),
                    (Func<string>)giv.CreateDelegate(typeof(Func<string>)),
                    (Func<string>)full.CreateDelegate(typeof(Func<string>)), () => Clock());
                new Harmony(Bridge.HarmonyId).Patch(translate,
                    prefix: new HarmonyMethod(typeof(EnglishNames), nameof(Prefix)),
                    postfix: new HarmonyMethod(typeof(EnglishNames), nameof(Postfix)));
                Installed = true;
                Bridge.Log("[Station Economy Compat] keeping Station Economy's English with your own shopkeeper name.");
            }
            catch (Exception error)
            {
                Installed = false;
                cache = null;
                inEnglish = null;
                Bridge.Guard("removing English name patches", () =>
                {
                    Bridge.RemovePatch(translate, AccessTools.Method(typeof(EnglishNames), nameof(Prefix)));
                    Bridge.RemovePatch(translate, AccessTools.Method(typeof(EnglishNames), nameof(Postfix)));
                });
                Bridge.Fault("installing English names", error);
            }
        }

        internal static void Disable()
        {
            Active = false;
            Installed = false;
            cache = null;
            inEnglish = null;
        }

        internal static void Prefix(ref string __0, out NameTranslationState __state)
        {
            __state = null;
            try
            {
                if (__0 == null || __0.Length < 2 || !Active || !Installed || !EnglishPreviewRules.HasChinese(__0)
                    || !On() || !inEnglish())
                    return;
                ShopkeeperNames names = cache.Read();
                if (names == null)
                    return;
                string normal = EnglishNameRules.ToDefault(__0, names);
                if (normal == null)
                    return;
                __state = new NameTranslationState(names, __0, normal);
                __0 = normal;
            }
            catch (Exception error) { Bridge.Fault("normalising English names", error); }
        }

        internal static void Postfix(ref string __result, NameTranslationState __state)
        {
            if (__state == null)
                return;
            try
            {
                __result = string.Equals(__result, __state.Normalised, StringComparison.Ordinal) ? __state.Original
                    : EnglishNameRules.RestoreChinese(
                        EnglishNameRules.ToPlayer(__result, __state.Names), __state.Names);
            }
            catch (Exception error) { Bridge.Fault("restoring English names", error); }
        }
    }
}
