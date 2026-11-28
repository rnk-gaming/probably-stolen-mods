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
    }
}
