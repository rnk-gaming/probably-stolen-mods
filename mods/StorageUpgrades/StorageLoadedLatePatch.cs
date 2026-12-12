using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class StorageLoadedLatePatch
    {
        private static readonly Lazy<MethodInfo> gameTarget = new Lazy<MethodInfo>(() =>
            typeof(ModHook).GetMethod("FireOnGameLoadedLate",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance
                    | BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null));
        internal static Func<MethodInfo> Find = () => gameTarget.Value;
        private static MethodInfo target;

        internal static bool Fits(MethodInfo method) =>
            MemberShape.Method(method, typeof(void), true, false, Type.EmptyTypes)
            && method.DeclaringType == typeof(ModHook) && !method.DeclaringType.IsGenericType
            && method.DeclaringType.IsPublic
            && method.Name == "FireOnGameLoadedLate";

        private static bool Prepare()
        {
            target = null;
            Storage.Guard("late storage restore patch", () =>
            {
                MethodInfo candidate = Find();
                if (!Fits(candidate))
                    throw new InvalidOperationException(
                        "FireOnGameLoadedLate has a different shape; no late storage restore patch applied");
                target = candidate;
            });
            return target != null;
        }

        private static MethodBase TargetMethod() => target;

        private static void Postfix()
        {
            Storage.Guard("restoring storage after loading", () =>
            {
                if (!RemovalList.RunLoaded())
                    return;
                int restored = 0;
                // The event has finished: every late handler has had its turn, regardless
                // of subscription order. Reuse the removal list's full inventory walk, read
                // to its end before any container is resized.
                foreach (GameItem item in new List<GameItem>(RemovalList.Items()))
                {
                    bool changed = Storage.Restore(item);
                    // Only a machine that already carries our tags: a size another mod set
                    // in its late handler is not taken as ours.
                    if (MachineStorage.Tagged(item) && MachineStorage.Restore(item))
                        changed = true;
                    if (changed)
                        restored++;
                }
                if (restored > 0)
                    Storage.Log?.Invoke(Storage.Prefix + " restored " + restored + " container sizes after loading.");
            });
        }
    }
}
