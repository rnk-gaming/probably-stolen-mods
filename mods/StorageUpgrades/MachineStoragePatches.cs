using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace StorageUpgrades
{
    // These game methods are static void actions taking one item. Cache both lookup and shape;
    // postfix calls do no reflection, and target resolution retains its existing failure messages.
    internal sealed class MachineStoragePatchTarget
    {
        private readonly Lazy<MethodInfo> method;
        private readonly Lazy<bool> fits;

        internal MachineStoragePatchTarget(Func<MethodInfo> find)
        {
            method = new Lazy<MethodInfo>(find);
            fits = new Lazy<bool>(() =>
            {
                MethodInfo target = method.Value;
                if (target == null || !target.IsStatic || target.ReturnType != typeof(void))
                    return false;
                return MemberShape.Parameters(target, typeof(GameItem));
            });
        }

        internal MethodBase Find(string where)
        {
            try
            { return method.Value; }
            catch (Exception error)
            {
                Storage.Fault(where, error);
                return null;
            }
        }

        internal bool Fits(string where)
        {
            try
            { return ReportNotes.Fits(fits.Value, where + " has a different signature."); }
            catch (Exception error)
            {
                Storage.Fault(where, error);
                return false;
            }
        }
    }

    [HarmonyPatch]
    internal static class FridgeStoragePatch
    {
        private static readonly MachineStoragePatchTarget target =
            new MachineStoragePatchTarget(() => AccessTools.Method(typeof(MachineFridge),
                "ApplyStorageSize", new[] { typeof(GameItem) }));

        internal static MethodBase TargetMethod() => target.Find("fridge storage patch target");
        internal static bool Prepare() => target.Fits("fridge storage patch target");
        internal static void Postfix(GameItem __0) => MachineStorage.Restore(__0);
    }

    [HarmonyPatch]
    internal static class TankStoragePatch
    {
        private static readonly MachineStoragePatchTarget target =
            new MachineStoragePatchTarget(() => AccessTools.Method(typeof(MachineRAS),
                "ApplyTankSize", new[] { typeof(GameItem) }));

        internal static MethodBase TargetMethod() => target.Find("tank storage patch target");
        internal static bool Prepare() => target.Fits("tank storage patch target");
        internal static void Postfix(GameItem __0) => MachineStorage.Restore(__0);
    }
}
