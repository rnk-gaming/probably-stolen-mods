using System;
using System.Collections.Generic;
using System.Reflection;

namespace LocalMods
{
    // Lookup stays with literal game types in each mod, as required by the game's scanner.
    internal static class MemberShape
    {
        private static readonly Dictionary<MethodInfo, Type[]> parameters = new Dictionary<MethodInfo, Type[]>();

        internal static bool Parameters(MethodInfo method, params Type[] expected)
        {
            Type[] actual;
            // Shape checks run at install on the main thread; the lock keeps the cache sound if one ever does not.
            lock (parameters)
            {
                if (!parameters.TryGetValue(method, out actual))
                {
                    ParameterInfo[] found = method.GetParameters();
                    actual = new Type[found.Length];
                    for (int i = 0; i < found.Length; i++)
                        actual[i] = found[i].ParameterType;
                    parameters.Add(method, actual);
                }
            }
            if (actual.Length != expected.Length)
                return false;
            for (int i = 0; i < actual.Length; i++)
                if (actual[i] != expected[i])
                    return false;
            return true;
        }

        internal static bool Method(MethodInfo method, Type result, bool isStatic) =>
            method != null && method.ReturnType == result && method.IsStatic == isStatic
            && !method.ContainsGenericParameters;

        internal static bool Method(MethodInfo method, Type result, bool isStatic, bool requirePublic,
            params Type[] arguments) => Method(method, result, isStatic)
            && (!requirePublic || method.IsPublic) && Parameters(method, arguments);

        internal static bool DeclaredMethod(MethodInfo method, Type owner, string name, bool isStatic,
            Type result, params Type[] arguments) =>
            Method(method, result, isStatic, true, arguments) && method.DeclaringType == owner && method.Name == name;

        // A null staticness constraint deliberately preserves callers that checked only the type.
        internal static bool Field(FieldInfo field, Type value, bool? isStatic = null) =>
            field != null && field.FieldType == value && (!isStatic.HasValue || field.IsStatic == isStatic.Value);

        internal static bool Property(PropertyInfo property, Type value, bool? isStatic = null,
            bool publicGetter = false, bool noIndex = false) =>
            property != null && property.PropertyType == value
            && (!noIndex || property.GetIndexParameters().Length == 0)
            && (!isStatic.HasValue || property.GetGetMethod(!publicGetter)?.IsStatic == isStatic.Value);

        internal static bool Member(MemberInfo member, Type value, bool isStatic) =>
            member is FieldInfo field ? Field(field, value, isStatic)
            : member is PropertyInfo property && Property(property, value, isStatic);

        internal static bool Event(EventInfo hook, Type handler) => hook != null && hook.EventHandlerType == handler;
    }
}
