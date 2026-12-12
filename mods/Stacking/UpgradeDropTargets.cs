using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // Ask our optional upgrade mods' live planners, rather than claiming every game
    // target pair. Bind after mod discovery; drops only read the cached delegates.
    internal static class UpgradeDropTargets
    {
        internal sealed class Route
        {
            internal Func<bool> Running;
            internal Func<GameItem, GameItem, bool>[] Ready;
            internal Func<GameItem, GameItem, int, bool> KeepSource;
            internal Func<GameItem, GameItem, int, bool> KeepGroupSource;
            internal Func<Func<GameItem, GameItem, bool>> OtherAllows;
        }

        private static readonly List<Route> routes = new List<Route>();
        internal static Func<GameItem, GameItem, Route> Find = FindRoute;
        internal static void Reset() => routes.Clear();

        internal static void Install()
        {
            Reset();
            InstallMod("Storage Upgrades", Storage);
            InstallMod("Machine Upgrades", Machines);
            InstallMod("Backpacks", Backpacks);
        }

        private static void InstallMod(string name, Action bind)
        {
            try
            { bind(); }
            catch (Exception error) { EngineRules.Fault("binding " + name + " container drops", error); }
        }

        private static void Storage()
        {
            Type type = AccessTools.TypeByName("StorageUpgrades.StorageUpgradesMod");
            if (type == null)
                return;
            FieldInfo running = AccessTools.Field(type, "Running");
            MethodInfo storage = AccessTools.Method(type.Assembly.GetType("LocalMods.Storage"), "CanApply");
            Add("Storage Upgrades storage", () => Bind(running, new[] { storage }));
            Add("Storage Upgrades machine storage", () => Bind(running,
                new[] { AccessTools.Method("StorageUpgrades.MachineStorage:CanApply") }));
        }

        private static void Machines()
        {
            Type type = AccessTools.TypeByName("MachineUpgrades.MachineUpgradesMod");
            if (type == null)
                return;
            FieldInfo running = AccessTools.Field(type, "Running");
            FieldInfo other = AccessTools.Field(AccessTools.TypeByName("MachineUpgrades.MachineTargetUpgradePatch"),
                "OtherAllows");
            Add("Machine Upgrades", () => Bind(running,
                new[] { AccessTools.Method("MachineUpgrades.Upgrades:CanApplySafely") }, other:
                other, checkOther: true));
            Add("Machine Upgrades compacted material", () => CompactedRoute(running,
                AccessTools.Method("MachineUpgrades.Upgrades:CanApplyCompacted"), other));
        }

        private static void Backpacks()
        {
            Type type = AccessTools.TypeByName("Backpacks.BackpacksMod");
            if (type == null)
                return;
            FieldInfo running = AccessTools.Field(type, "Running");
            Add("Backpacks", () => BackpackRoute(running));
            // Compacted material is paid by the game's use and the mod's compactor
            // bridge; the loose-stack finalizer must not pay for its contents again.
            Add("Backpacks compacted material", () => CompactedRoute(running,
                AccessTools.Method("Backpacks.Backpacks:CanApplyCompacted"),
                AccessTools.Field(AccessTools.TypeByName("Backpacks.BackpackTargetUpgradePatch"), "GameAllows")));
        }

        private static Route CompactedRoute(FieldInfo running, MethodInfo planner, FieldInfo other)
        {
            Route route = Bind(running, new[] { planner }, other: other, checkOther: true);
            var read = route.OtherAllows;
            var ask = (Func<GameItem, GameItem, Func<GameItem, GameItem, bool>, bool>)Checked(
                AccessTools.Method(running.DeclaringType.Assembly.GetType("LocalMods.CompactedMaterial"),
                    "OtherAllows"), typeof(GameItem), typeof(GameItem), typeof(Func<GameItem, GameItem, bool>))
                .CreateDelegate(typeof(Func<GameItem, GameItem, Func<GameItem, GameItem, bool>, bool>));
            Func<GameItem, GameItem, bool> question = (source, target) => ask(source, target, read());
            route.OtherAllows = () => question;
            return route;
        }

        private static Route BackpackRoute(FieldInfo running)
        {
            Route route = Bind(running, new[] { AccessTools.Method("Backpacks.Backpacks:CanApply") },
                AccessTools.Method("Backpacks.Drops:KeepAtSource"), keepSource: true);
            Add("Backpacks group", () =>
            {
                route.KeepGroupSource = (Func<GameItem, GameItem, int, bool>)Checked(
                    AccessTools.Method("Backpacks.Drops:KeepGroupAtSource"), typeof(GameItem), typeof(GameItem),
                    typeof(int)).CreateDelegate(typeof(Func<GameItem, GameItem, int, bool>));
                return null;
            });
            return route;
        }

        private static void Add(string name, Func<Route> bind)
        {
            try
            {
                Route route = bind();
                if (route != null)
                    routes.Add(route);
            }
            catch (MissingMemberException)
            {
                EngineRules.Report(name + " container drops version",
                    name + " drop route is not used with this version.");
            }
            catch (Exception error)
            {
                EngineRules.Fault("binding " + name + " container drops", error);
            }
        }

        private static Route FindRoute(GameItem source, GameItem target)
        {
            foreach (Route route in routes)
            {
                if (!route.Running())
                    continue;
                foreach (var ready in route.Ready)
                    if (ready(source, target))
                        return route;
            }
            return null;
        }

        private static Route Bind(FieldInfo running, MethodInfo[] planners, MethodInfo keep = null,
            FieldInfo other = null, bool keepSource = false, bool checkOther = false)
        {
            var route = new Route { Running = Reader<bool>(running) };
            route.Ready = Array.ConvertAll(planners, method =>
                (Func<GameItem, GameItem, bool>)Checked(method, typeof(GameItem), typeof(GameItem))
                    .CreateDelegate(typeof(Func<GameItem, GameItem, bool>)));
            if (keepSource)
                route.KeepSource = (Func<GameItem, GameItem, int, bool>)Checked(keep,
                    typeof(GameItem), typeof(GameItem), typeof(int))
                    .CreateDelegate(typeof(Func<GameItem, GameItem, int, bool>));
            if (checkOther)
                route.OtherAllows = Reader<Func<GameItem, GameItem, bool>>(other);
            return route;
        }

        private static Func<T> Reader<T>(FieldInfo field)
        {
            if (field == null)
                throw new MissingMemberException();
            if (!MemberShape.Field(field, typeof(T), true))
                throw new InvalidOperationException("Upgrade field differs");
            var read = CachedFieldReader.Static<T>(field);
            return () => read();
        }

        private static MethodInfo Checked(MethodInfo method, params Type[] parameters)
        {
            if (method == null)
                throw new MissingMemberException();
            if (!Fits(method, method?.DeclaringType, parameters))
                throw new InvalidOperationException("Upgrade method differs");
            return method;
        }

        internal static bool Fits(MethodInfo method, Type owner, params Type[] parameters) =>
            method != null && method.DeclaringType == owner && !method.IsGenericMethod
                && MemberShape.Method(method, typeof(bool), true, false, parameters);
    }
}
