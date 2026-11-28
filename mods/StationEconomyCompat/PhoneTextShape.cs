using System;
using System.Reflection;

namespace StationEconomyCompat
{
    internal static class PhoneTextShape
    {
        internal static bool Fits(Type type, MethodInfo target, MethodInfo translate,
            string name, params Type[] parameters)
        {
            if (type == null || type.ContainsGenericParameters || target == null || target.DeclaringType != type
                || target.Name != name || !target.IsStatic || target.IsGenericMethod || target.ContainsGenericParameters
                || target.ReturnType != typeof(string))
                return false;
            return PatchShape.ParametersFit(target, parameters) && PatchShape.TranslatorFits(translate);
        }
    }
}
