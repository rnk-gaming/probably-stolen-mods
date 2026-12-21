using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    internal static class MachineFactoryShape
    {
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        internal static void AttachStorage(GameItem machine) =>
            PatchGuard.Run("preparing machine storage", machine, Attach);

        internal static bool Matches(Type owner, MethodInfo factory, string name) =>
            owner != null && !owner.IsGenericType && !owner.ContainsGenericParameters
            && MemberShape.DeclaredMethod(factory, owner, name, true, typeof(GameItem))
            && !factory.IsGenericMethod;

        internal static bool Prepare(Type owner, Func<MethodInfo> find, string name, string id)
        {
            try
            {
                if (Matches(owner, find(), name))
                    return true;
                throw new InvalidOperationException(name + " upgrades disabled: the game's factory changed.");
            }
            catch (Exception error) { Storage.Fault(id + " factory shape", error); }
            return false;
        }
    }

    [HarmonyPatch]
    internal static class RecyclerCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineRecycler), "Recycler", Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static bool Prepare() => Available =
            MachineFactoryShape.Prepare(typeof(MachineRecycler), FindFactory, "Recycler", Upgrades.Recycler);

        private static MethodBase TargetMethod() => FindFactory();

        private static void Postfix(GameItem __result) =>
            PatchGuard.Run("preparing recycler", __result, Attach);
    }

    [HarmonyPatch]
    internal static class DeconstructorCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineDeconstructor), "Deconstructor", Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachineDeconstructor), FindFactory, "Deconstructor", Upgrades.Deconstructor);

        private static MethodBase TargetMethod() => FindFactory();

        private static void Postfix(GameItem __result) =>
            PatchGuard.Run("preparing deconstructor", __result, Attach);
    }

    [HarmonyPatch]
    internal static class AmmoPressCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineAmmoPress), "AmmoPress", Type.EmptyTypes);

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachineAmmoPress), FindFactory, "AmmoPress", Upgrades.AmmoPress);

        private static MethodBase TargetMethod() => FindFactory();

        private static void Postfix(GameItem __result) => MachineFactoryShape.AttachStorage(__result);
    }

    [HarmonyPatch]
    internal static class AutoButcherCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineAutoButcher), "CreateAutoButcher", Type.EmptyTypes);

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachineAutoButcher), FindFactory, "CreateAutoButcher", Upgrades.AutoButcher);

        private static MethodBase TargetMethod() => FindFactory();

        private static void Postfix(GameItem __result) => MachineFactoryShape.AttachStorage(__result);
    }

    [HarmonyPatch]
    internal static class FeedDispenserCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineFeedDispenser), "CreateFeedDispenser", Type.EmptyTypes);

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachineFeedDispenser), FindFactory, "CreateFeedDispenser", Upgrades.FeedDispenser);

        private static MethodBase TargetMethod() => FindFactory();

        private static void Postfix(GameItem __result) => MachineFactoryShape.AttachStorage(__result);
    }
}
