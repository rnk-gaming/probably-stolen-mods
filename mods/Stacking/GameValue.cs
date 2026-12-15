using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Stacking
{
    internal static class GameValue
    {
        private static readonly Lazy<MethodInfo> currentValueMethod = new Lazy<MethodInfo>(LookupCurrentValueMethod);
        internal static Func<MethodInfo> FindCurrentValueMethod = () => currentValueMethod.Value;

        private static MethodInfo LookupCurrentValueMethod()
        {
            Type[] arguments = { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(long) };
            MethodInfo method = AccessTools.Method(typeof(GameItem), nameof(GameItem.GetCurrentValue), arguments);
            return PatchSupport.MethodFits(method, typeof(long), false, true, arguments) ? method : null;
        }

        // Keep binding a changed game method inside the caller's guard.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static long ReadCurrentValue(GameItem item) => item.GetCurrentValue(false, true, true, false, 0);
    }
}
