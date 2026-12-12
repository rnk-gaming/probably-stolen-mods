using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class CompactorStoragePatch
    {
        private static readonly Lazy<MethodInfo[]> methods = new Lazy<MethodInfo[]>(() => new[]
        {
            AccessTools.Method(typeof(MaterialCompactorHelper), "CreateTool", new[] { typeof(string) }),
            AccessTools.Method(typeof(MaterialCompactorHelper), "GetGrid", new[] { typeof(GameItem) })
        });
        internal static Func<MethodInfo[]> Find = () => methods.Value;
        private static MethodInfo target;
        private static Func<GameItem, GameGridInventory> grid;
        internal static bool Ready => grid != null;

        internal static bool Tool(string id) => id == "scrap_compactor" || id == "parts_organizer"
            || id == "wire_spooler";

        internal static bool Fits(MethodInfo factory, MethodInfo accessor) =>
            typeof(MaterialCompactorHelper).IsPublic && !typeof(MaterialCompactorHelper).IsGenericType
            && MemberShape.DeclaredMethod(factory, typeof(MaterialCompactorHelper), "CreateTool", true,
                typeof(GameItem), typeof(string))
            && !factory.IsGenericMethod
            && MemberShape.Method(accessor, typeof(GameGridInventory), true, false, typeof(GameItem))
            && !accessor.IsGenericMethod && accessor.DeclaringType == typeof(MaterialCompactorHelper)
            && accessor.Name == "GetGrid";

        private static bool Prepare()
        {
            target = null;
            grid = null;
            Storage.Guard("compactor storage patch", () =>
            {
                MethodInfo[] found = Find();
                if (found == null || found.Length != 2 || !Fits(found[0], found[1]))
                    throw new InvalidOperationException(
                        "Material compactor shape differs; no compactor storage patch applied");
                grid = (Func<GameItem, GameGridInventory>)Delegate.CreateDelegate(
                    typeof(Func<GameItem, GameGridInventory>), found[1]);
                target = found[0];
            });
            return target != null;
        }

        private static MethodBase TargetMethod() => target;

        internal static GameGridInventory Grid(GameItem item)
        {
            if (grid != null)
                return grid(item);
            // Saved sizes and the removal report must survive a refused factory/accessor patch.
            // Walk only this item's own grids, never a tool nested in its contents.
            foreach (GameGridInventory own in Storage.OwnGrids(item?.contentWindow))
                return own;
            return null;
        }

        private static void Postfix(string __0, GameItem __result)
        {
            if (Ready && Tool(__0))
                MachineStorage.Attach(__result, __0);
        }
    }
}
