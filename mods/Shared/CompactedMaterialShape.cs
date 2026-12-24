using System;
using System.Reflection;
using HarmonyLib;

namespace LocalMods
{
    internal static partial class CompactedMaterial
    {
        internal static Func<Type> FindType = () => AccessTools.TypeByName("MaterialCompactorHelper");
        internal static Func<PropertyInfo> FindTargetUseProperty = () => typeof(GameItem)
            .GetProperty("onThisTargetItemFunc");
        internal static Func<MethodInfo[]> FindMethods = () => new[]
        {
            AccessTools.Method("MaterialCompactorHelper:CanUseUnitOn", new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:UseUnitOn", new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:GetCount", new[] { typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:KindOfCompacted", new[] { typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:IsUsableOnTargets",
                new[] { typeof(MaterialCompactorHelper.Kind) })
        };
        private static Type compactorType;
        private static bool installed;
        private static bool tried;
        private static string patchOwner;
        internal static Action<string> RemovePatches = owner => new Harmony(owner).UnpatchAll(owner);

        private static bool Routine(Type type, MethodInfo method, string name, Type result, params Type[] args) =>
            method != null && !method.IsGenericMethod
            && MemberShape.DeclaredMethod(method, type, name, true, result, args);

        internal static bool Fits(Type type, MethodInfo[] methods) =>
            type != null && (type.IsPublic || type.IsNestedPublic) && type.IsAbstract && type.IsSealed
            && !type.IsGenericType && !type.ContainsGenericParameters
            && methods?.Length == 5
            && Routine(type, methods[0], "CanUseUnitOn", typeof(bool), typeof(GameItem), typeof(GameItem))
            && Routine(type, methods[1], "UseUnitOn", typeof(void), typeof(GameItem), typeof(GameItem))
            && Routine(type, methods[2], "GetCount", typeof(int), typeof(GameItem))
            && Routine(type, methods[3], "KindOfCompacted", typeof(MaterialCompactorHelper.Kind), typeof(GameItem))
            && Routine(type, methods[4], "IsUsableOnTargets", typeof(bool), typeof(MaterialCompactorHelper.Kind))
            && MemberShape.Property(FindTargetUseProperty(),
                typeof(Action<GameItem, GameItem>), false, publicGetter: true, noIndex: true);

        internal static void Install(string owner, Func<GameItem, GameItem, bool> accepts, Func<bool> stackSteps,
            Func<GameItem, int[]> readProgress = null)
        {
            if (tried)
                return;
            tried = true;
            Harmony harmony = null;
            MethodInfo can = null, apply = null;
            try
            {
                Type type = FindType();
                MethodInfo[] methods = FindMethods();
                if (!Fits(type, methods))
                    throw new InvalidOperationException("Material compactor shape differs; keeping one-unit drops.");
                can = methods[0];
                apply = methods[1];
                compactorType = type;
                ready = accepts;
                repeat = stackSteps;
                progress = readProgress;
                count = Bind<Func<GameItem, int>>(methods[2]);
                gameKind = Bind<Func<GameItem, MaterialCompactorHelper.Kind>>(methods[3]);
                nativeUse = Bind<Func<MaterialCompactorHelper.Kind, bool>>(methods[4]);
                patchOwner = owner + ".compacted";
                harmony = new Harmony(patchOwner);
                // A failed removal may leave our old callbacks installed.
                Remove(harmony, can, apply);
                harmony.Patch(can, postfix: new HarmonyMethod(typeof(CompactedMaterial), nameof(CanUsePostfix)));
                harmony.Patch(apply,
                    prefix: new HarmonyMethod(typeof(CompactedMaterial), nameof(UsePrefix))
                    { priority = Priority.First + 2 },
                    postfix: new HarmonyMethod(typeof(CompactedMaterial), nameof(UsePostfix))
                    { priority = Priority.Last },
                    finalizer: new HarmonyMethod(typeof(CompactedMaterial), nameof(UseFinalizer)));
                harmony.Patch(apply,
                    prefix: new HarmonyMethod(typeof(NativeUse), "Prefix") { priority = Priority.First + 1 },
                    postfix: new HarmonyMethod(typeof(NativeUse), "Postfix") { priority = Priority.Last },
                    finalizer: new HarmonyMethod(typeof(NativeUse), "Finalizer"));
                use = Bind<Action<GameItem, GameItem>>(apply);
                canUse = Bind<Func<GameItem, GameItem, bool>>(can);
                installed = true;
            }
            catch (Exception error)
            {
                Storage.Guard("removing compacted upgrade patches", () => Remove(harmony, can, apply));
                Storage.Fault("connecting compacted upgrade materials", error);
            }
        }

        private static T Bind<T>(MethodInfo method) where T : Delegate => (T)method.CreateDelegate(typeof(T));

        internal static void Uninstall()
        {
            installed = false;
            try
            {
                if (patchOwner != null)
                    RemovePatches(patchOwner);
            }
            catch (Exception error) { Storage.Fault("removing compacted upgrade patches", error); }
            finally
            {
                patchOwner = null;
                tried = false;
                ready = null;
                repeat = null;
                count = null;
                use = null;
                canUse = null;
                gameKind = null;
                nativeUse = null;
                compactorType = null;
                progress = null;
                NativeRepeat = () => false;
                Stage = (source, target) => 0;
                FaultCount = () => Storage.Faults;
            }
        }

        private static void Remove(Harmony harmony, MethodInfo can, MethodInfo apply)
        {
            if (harmony == null)
                return;
            if (can != null)
                harmony.Unpatch(can, AccessTools.Method(typeof(CompactedMaterial), nameof(CanUsePostfix)));
            if (apply == null)
                return;
            foreach (string name in new[] { nameof(UsePrefix), nameof(UsePostfix), nameof(UseFinalizer) })
                harmony.Unpatch(apply, AccessTools.Method(typeof(CompactedMaterial), name));
            foreach (string name in new[] { "Prefix", "Postfix", "Finalizer" })
                harmony.Unpatch(apply, AccessTools.Method(typeof(NativeUse), name));
        }
    }
}
