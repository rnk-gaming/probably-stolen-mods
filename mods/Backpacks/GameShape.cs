using System;
using System.Reflection;
using LocalMods;

namespace Backpacks
{
    // Reflection belongs to patch preparation; live callbacks use the checked members.
    internal static class GameShape
    {
        internal static bool Readable(MemberInfo member, Type value)
        {
            if (member is FieldInfo field)
                return field.IsPublic && MemberShape.Field(field, value, false);
            PropertyInfo property = member as PropertyInfo;
            return MemberShape.Property(property, value, false, publicGetter: true, noIndex: true);
        }

        internal static bool Method(MethodInfo method, Type result, bool isPublic, bool isStatic, params Type[] args)
        {
            return MemberShape.Method(method, result, isStatic, isPublic, args)
                && method.IsPublic == isPublic && (isPublic || method.IsPrivate);
        }
    }
}
