using System;
using System.Collections.Generic;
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

        internal static bool DeclaredMethod(MethodInfo method, Type owner, string name, params Type[] args) =>
            DeclaredWithResult(method, owner, name, false, typeof(void), args);

        private static bool DeclaredWithResult(MethodInfo method, Type owner, string name, bool isStatic,
            Type result, params Type[] args) =>
            MemberShape.DeclaredMethod(method, owner, name, isStatic, result, args) && !method.IsGenericMethod;

        internal static MethodInfo WindowLayoutTarget()
        {
            const BindingFlags members = BindingFlags.Public | BindingFlags.Instance;
            if (!Readable(typeof(MachineryPanelRow).GetProperty(nameof(MachineryPanelRow.Panels), members),
                    typeof(IReadOnlyList<MachineryPanel>))
                || !Readable(typeof(MachineryPanel).GetProperty(nameof(MachineryPanel.content), members),
                    typeof(PixelElement)))
                return null;

            var dimensions = new[] { typeof(int), typeof(int) };
            return CheckedLayoutTarget(
                typeof(MachineryPanelRow).GetMethod(nameof(MachineryPanelRow.Validate), Type.EmptyTypes),
                typeof(MachineryPanel).GetMethod(nameof(MachineryPanel.ResizePixels), dimensions),
                typeof(MachineryTabs).GetMethod(nameof(MachineryTabs.ResizePixels), dimensions),
                typeof(MachineryTabs).GetProperty(nameof(MachineryTabs.count), members),
                typeof(MachineryTabs).GetMethod(nameof(MachineryTabs.GetPage), new[] { typeof(int) }),
                typeof(MachineryContainerUtils).GetMethod(nameof(MachineryContainerUtils.TryResize),
                    new[] { typeof(PixelElement), typeof(int), typeof(int) }));
        }

        internal static MethodInfo CheckedLayoutTarget(MethodInfo validate, MethodInfo resizePanel,
            MethodInfo resizeTabs, PropertyInfo count, MethodInfo getPage, MethodInfo tryResize)
        {
            if (DeclaredMethod(validate, typeof(MachineryPanelRow), nameof(MachineryPanelRow.Validate))
                && DeclaredMethod(resizePanel, typeof(MachineryPanel), nameof(MachineryPanel.ResizePixels),
                    typeof(int), typeof(int))
                && DeclaredMethod(resizeTabs, typeof(MachineryTabs), nameof(MachineryTabs.ResizePixels),
                    typeof(int), typeof(int))
                && HasTabMembers(typeof(MachineryTabs), count, getPage)
                && HasResizeMethod(typeof(MachineryContainerUtils), tryResize))
                return validate;
            return null;
        }

        internal static bool HasTabMembers(Type owner, PropertyInfo count, MethodInfo getPage) =>
            Readable(count, typeof(int)) && count.DeclaringType == owner && count.Name == nameof(MachineryTabs.count)
            && DeclaredWithResult(getPage, owner, nameof(MachineryTabs.GetPage), false,
                typeof(PixelElement), typeof(int));

        internal static bool HasResizeMethod(Type owner, MethodInfo tryResize) =>
            DeclaredWithResult(tryResize, owner, nameof(MachineryContainerUtils.TryResize), true,
                typeof(void), typeof(PixelElement), typeof(int), typeof(int));
    }
}
