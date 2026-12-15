using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal static class ForeignStackValue
    {
        internal static Func<MethodBase, Patches> ReadPatches = Harmony.GetPatchInfo;
        // Mod patches are installed at startup. Value lookups reuse both positive and negative answers.
        private static readonly ConcurrentDictionary<(Assembly Owner, MethodBase Method), bool> patches =
            new ConcurrentDictionary<(Assembly, MethodBase), bool>();

        internal static void Reset() => patches.Clear();

        internal static bool Handles(GameItem item, MethodBase method) =>
            TryHandles(item, method, out bool handles) && handles;

        // Tooltip estimates cannot assume a unit price when the ownership check itself failed.
        internal static bool TryHandles(GameItem item, MethodBase method, out bool handles)
        {
            handles = false;
            try
            {
                Assembly[] merge = StackCallbackOwners.Foreign(item.mayStackItemFunc);
                Assembly[] maximum = StackCallbackOwners.Foreign(item.maxSlotAmountItemFunc);
                // Goods of our own list are valued by us, whatever another mod has attached to them.
                if ((merge.Length == 0 && maximum.Length == 0) || EngineRules.OwnKind(item))
                    return true;
                handles = Handles(merge, method) || Handles(maximum, method);
                return true;
            }
            catch (Exception error)
            {
                EngineRules.Fault("checking another mod's stack value", error);
                return false;
            }
        }

        private static bool Handles(Assembly[] owners, MethodBase method)
        {
            foreach (Assembly owner in owners)
            {
                // Game callbacks are shared with request checks but do not own foreign stack values.
                if (owner == typeof(GameItem).Assembly)
                    continue;
                var key = (owner, method);
                if (!patches.TryGetValue(key, out bool handles))
                    handles = patches.GetOrAdd(key, FindPatch);
                if (handles)
                    return true;
            }
            return false;
        }

        private static bool FindPatch((Assembly Owner, MethodBase Method) key)
        {
            Patches info = ReadPatches(key.Method);
            return info != null && (Contains(info.Prefixes, key.Owner) || Contains(info.Postfixes, key.Owner)
                || Contains(info.Transpilers, key.Owner) || Contains(info.Finalizers, key.Owner));
        }

        private static bool Contains(IEnumerable<Patch> entries, Assembly owner)
        {
            foreach (Patch patch in entries)
                if (patch.PatchMethod.DeclaringType?.Assembly == owner)
                    return true;
            return false;
        }
    }
}
