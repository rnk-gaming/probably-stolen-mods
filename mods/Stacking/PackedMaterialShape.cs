using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Stacking
{
    internal static partial class PackedMaterials
    {
        internal static Func<Type> FindType = () => AccessTools.TypeByName("MaterialCompactorHelper");
        internal static Func<MethodInfo> FindDestroy = () =>
            AccessTools.Method(typeof(GameItemElement), "Destroy", Type.EmptyTypes);
        internal static Func<MethodInfo> FindSave = () =>
            AccessTools.Method(typeof(PlayerStore), "SaveGame", Type.EmptyTypes);
        internal static Func<MethodInfo[]> FindMethods = () => new[]
        {
            AccessTools.Method("MaterialCompactorHelper:TakeOneOut", new[] { typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:UseUnitOn", new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:ConsumeUnit", new[] { typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:TakeIn", new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:AddLooseTo", new[] { typeof(GameItem), typeof(GameItem) })
        };
        private static bool tried;

        private static bool Routine(Type type, MethodInfo method, string name, Type result, params Type[] args) =>
            method != null && method.DeclaringType == type && method.Name == name && !method.IsGenericMethod
                && PatchSupport.MethodFits(method, result, true, true, args);

        internal static bool Fits(Type type, MethodInfo[] methods)
        {
            if (type == null || !type.IsAbstract || !type.IsSealed || type.ContainsGenericParameters
                || methods == null || methods.Length != 5)
                return false;
            var item = typeof(GameItem);
            return Routine(type, methods[0], "TakeOneOut", typeof(void), item)
                && Routine(type, methods[1], "UseUnitOn", typeof(void), item, item)
                && Routine(type, methods[2], "ConsumeUnit", typeof(long), item)
                && Routine(type, methods[3], "TakeIn", typeof(void), item, item)
                && Routine(type, methods[4], "AddLooseTo", typeof(void), item, item);
        }

        internal static void TryInstall()
        {
            if (tried)
                return;
            tried = true;
            Harmony harmony = null;
            var patches = new List<KeyValuePair<MethodInfo, MethodInfo>>();
            try
            {
                MethodInfo mayStack = AccessTools.Method(typeof(GameItem), "MayStack", new[] { typeof(GameItem) });
                if (!PatchSupport.MethodFits(mayStack, typeof(bool), false, true, typeof(GameItem)))
                    throw new InvalidOperationException("Unexpected item comparison shape.");
                harmony = new Harmony(Bridge.HarmonyId);
                // Keep the refusal guard even when a newer compactor has changed.
                // Installed stays false until every optional routine is connected.
                harmony.Patch(mayStack, postfix: new HarmonyMethod(typeof(PackedMaterials), nameof(MayStackPostfix))
                { priority = Priority.Last });
                Type type = FindType();
                if (type == null)
                    return; // 0.46D has no compactor. Never reference its types in IL.
                InstallCompactor(harmony, type, patches);
                Installed = true;
            }
            catch (Exception error)
            {
                Installed = false;
                foreach (var patch in patches)
                    PatchSupport.Remove(harmony, patch.Key, patch.Value, "removing material pack patches", Bridge.Fault);
                Bridge.Fault("connecting material packs", error);
            }
        }

        private static void InstallCompactor(Harmony harmony, Type type,
            List<KeyValuePair<MethodInfo, MethodInfo>> patches)
        {
            MethodInfo[] methods = FindMethods();
            if (!GameShape.Ready || !Fits(type, methods))
                throw new InvalidOperationException("Unexpected material compactor or item shape.");
            MethodInfo destroy = FindDestroy();
            if (!PatchSupport.MethodFits(destroy, typeof(void), false, true)
                || !typeof(GameItemElement).IsAssignableFrom(destroy.DeclaringType))
                throw new InvalidOperationException("Unexpected item destruction shape.");
            MethodInfo protect = AccessTools.Method(typeof(PackedMaterials), nameof(DestroyPrefix));
            patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(destroy, protect));
            harmony.Patch(destroy, prefix: new HarmonyMethod(protect) { priority = Priority.First });
            MethodInfo save = FindSave();
            if (!PatchSupport.MethodFits(save, typeof(void), false, true))
                throw new InvalidOperationException("Unexpected store save shape.");
            MethodInfo archive = AccessTools.Method(typeof(PackedMaterials), nameof(BeforeSave));
            patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(save, archive));
            harmony.Patch(save, prefix: new HarmonyMethod(archive) { priority = Priority.First });
            MethodInfo prefix = AccessTools.Method(typeof(PackedMaterials), nameof(ChangePrefix));
            MethodInfo finalizer = AccessTools.Method(typeof(PackedMaterials), nameof(ChangeFinalizer));
            foreach (MethodInfo method in methods)
            {
                patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(method, prefix));
                patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(method, finalizer));
                harmony.Patch(method, prefix: new HarmonyMethod(prefix) { priority = Priority.First },
                    finalizer: new HarmonyMethod(finalizer));
            }
        }

        internal static void Reset()
        {
            Installed = tried = false;
            placing = null;
            extractionDepth = 0;
            current = null;
        }
    }
}
