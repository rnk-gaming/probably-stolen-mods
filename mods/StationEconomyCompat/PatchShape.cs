using System;
using System.Reflection;
using LocalMods;

namespace StationEconomyCompat
{
    internal static class PatchShape
    {
        internal static bool ParametersFit(MethodInfo method, params Type[] expected) =>
            MemberShape.Parameters(method, expected);

        internal static bool TranslatorFits(MethodInfo translate) =>
            MemberShape.Method(translate, typeof(string), true, true, typeof(string));

        internal static bool HistoryFits(MethodInfo history) =>
            MemberShape.Method(history, typeof(void), false, true, typeof(string)) && !history.IsAbstract;
    }
}
