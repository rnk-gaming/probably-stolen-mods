using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class StorageTabsAddedPatch
    {
        private static readonly Lazy<MethodInfo> gameTarget = new Lazy<MethodInfo>(() =>
            typeof(StorageExpansionHelper).GetMethod("AddTabs",
            BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance
                | BindingFlags.DeclaredOnly,
            null, new[] { typeof(GameItem), typeof(int) }, null));
        internal static Func<MethodInfo> Find = () => gameTarget.Value;
        private static MethodInfo target;

        internal static bool Fits(MethodInfo method)
        {
            if (method == null || method.DeclaringType != typeof(StorageExpansionHelper) || method.Name != "AddTabs"
                || !method.IsPrivate || !method.IsStatic || method.IsGenericMethod || method.ReturnType != typeof(void))
                return false;
            return MemberShape.Parameters(method, typeof(GameItem), typeof(int));
        }

        private static bool Prepare()
        {
            target = null;
            Storage.Guard("storage tab allowance patch", () =>
            {
                MethodInfo candidate = Find();
                if (!Fits(candidate))
                    throw new InvalidOperationException(
                        "AddTabs has a different shape; no tab allowance patch applied");
                target = candidate;
            });
            return target != null;
        }

        private static MethodBase TargetMethod() => target;

        private static void Postfix(GameItem __0)
        {
            // Expansion kits and save loading can add pages after the creation hook has run.
            MachineBayAllowance.Prepare(__0, __0?.identifier);
        }
    }
}
