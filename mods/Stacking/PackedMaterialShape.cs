using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    internal static partial class PackedMaterials
    {
        internal static bool ComparisonInstalled;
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
            AccessTools.Method("MaterialCompactorHelper:AddLooseTo", new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:MergeInto", new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:CanMergeInto", new[] { typeof(GameItem), typeof(GameItem) })
        };
        internal static Func<MethodInfo[]> FindToolMethods = () => new[]
        {
            AccessTools.Method("MaterialCompactorHelper:KindOfToolFor", new[] { typeof(GameItem), typeof(string) }),
            AccessTools.Method("MaterialCompactorHelper:KindOfPackedTarget",
                new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:KindOfTool", new[] { typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:GetGrid", new[] { typeof(GameItem) })
        };
        internal static Func<Type, MethodInfo[]> FindFillMethods = kind => new[]
        {
            AccessTools.Method("MaterialCompactorHelper:SetCount", new[] { typeof(GameItem), typeof(int) }),
            AccessTools.Method("MaterialCompactorHelper:TryPackUnitInto",
                new[] { typeof(GameGridInventory), kind, typeof(long) }),
            AccessTools.Method("MaterialCompactorHelper:OnToolTarget", new[] { typeof(GameItem), typeof(GameItem) }),
            AccessTools.Method("MaterialCompactorHelper:TryAbsorb", new[] { typeof(GameItem), typeof(GameItem) })
        };
        private static bool tried;
        private const string ToolTag = "MATERIAL_COMPACTOR_TOOL_TAG";
        internal static Func<GameItem, string, object> KindForLoose;
        internal static Func<GameItem, GameItem, object> KindForPack;
        private static Func<GameItem, object> kindOfTool;
        internal static Func<GameItem, GameGridInventory> CompactorGrid;

        internal static bool CompactorTarget(GameItem tool, GameItem target) => Installed
            && Bridge.TagOn(tool.state, ToolTag)
            && (IsPack(target) ? Full(target) && KindForPack?.Invoke(tool, target) != null
                : KindForLoose?.Invoke(tool, target.identifier) != null);

        internal static bool OwnedToolGrid(GameInventory inventory) => Installed && inventory is GameGridInventory
            && Bridge.Parent(inventory) is GameItem tool && ToolGrid(inventory, tool) && Bridge.Owned(tool);

        internal static bool ToolGrid(GameInventory inventory, GameItem tool) => Installed
            && Bridge.TagOn(tool.state, ToolTag) && kindOfTool?.Invoke(tool) != null
            && ReferenceEquals(CompactorGrid(tool), inventory);

        internal static bool ToolHoldsPack(GameInventory inventory, GameItem tool, GameItem pack) =>
            IsPack(pack) && CanStack(pack) && ToolGrid(inventory, tool) && KindForPack(tool, pack) != null;

        internal static bool ToolKindsFit(Type type, MethodInfo loose, MethodInfo pack, MethodInfo tool,
            MethodInfo grid)
        {
            Type kind = loose?.ReturnType;
            return type != null && kind != null && kind.DeclaringType == type && kind.Name == "Kind"
                && kind.IsClass && kind.IsNestedPublic && !kind.ContainsGenericParameters
                && Routine(type, loose, "KindOfToolFor", kind, typeof(GameItem), typeof(string))
                && pack?.DeclaringType == type && pack.Name == "KindOfPackedTarget" && pack.IsPrivate
                && !pack.IsGenericMethod && PatchSupport.MethodFits(pack, kind, true, false,
                    typeof(GameItem), typeof(GameItem))
                && Routine(type, tool, "KindOfTool", kind, typeof(GameItem))
                && Routine(type, grid, "GetGrid", typeof(GameGridInventory), typeof(GameItem));
        }

        private static bool Routine(Type type, MethodInfo method, string name, Type result, params Type[] args) =>
            method != null && method.DeclaringType == type && method.Name == name && !method.IsGenericMethod
                && PatchSupport.MethodFits(method, result, true, true, args);

        internal static bool Fits(Type type, MethodInfo[] methods)
        {
            if (type == null || !type.IsAbstract || !type.IsSealed || type.ContainsGenericParameters
                || methods == null || methods.Length != 7)
                return false;
            var item = typeof(GameItem);
            return Routine(type, methods[0], "TakeOneOut", typeof(void), item)
                && Routine(type, methods[1], "UseUnitOn", typeof(void), item, item)
                && Routine(type, methods[2], "ConsumeUnit", typeof(long), item)
                && Routine(type, methods[3], "TakeIn", typeof(void), item, item)
                && Routine(type, methods[4], "AddLooseTo", typeof(void), item, item)
                && Routine(type, methods[5], "MergeInto", typeof(void), item, item)
                && Routine(type, methods[6], "CanMergeInto", typeof(bool), item, item);
        }

        internal static bool FillMethodsFit(Type type, Type kind, MethodInfo[] methods)
        {
            var item = typeof(GameItem);
            MethodInfo count = methods[0];
            return count?.DeclaringType == type && count.Name == "SetCount" && count.IsPrivate && !count.IsGenericMethod
                && PatchSupport.MethodFits(count, typeof(void), true, false, item, typeof(int))
                && Routine(type, methods[1], "TryPackUnitInto", typeof(bool),
                    typeof(GameGridInventory), kind, typeof(long))
                && Routine(type, methods[2], "OnToolTarget", typeof(void), item, item)
                && Routine(type, methods[3], "TryAbsorb", typeof(bool), item, item)
                && MemberShape.Property(typeof(GameInventory).GetProperty("childItems"), typeof(List<GameItem>),
                    false, true, true);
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
                ComparisonInstalled = true;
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
                    PatchSupport.Remove(harmony, patch.Key, patch.Value,
                        "removing material pack patches", Bridge.Fault);
                Bridge.Fault("connecting material packs", error);
            }
        }

        private static void InstallCompactor(Harmony harmony, Type type,
            List<KeyValuePair<MethodInfo, MethodInfo>> patches)
        {
            MethodInfo[] methods = FindMethods();
            if (!GameShape.Ready || !Fits(type, methods))
                throw new InvalidOperationException("Unexpected material compactor or item shape.");
            Type kind = BindToolKinds(type);
            MethodInfo[] fill = FindFillMethods(kind);
            if (!FillMethodsFit(type, kind, fill))
                throw new InvalidOperationException("Unexpected material compactor fill shape.");
            canMerge = (Func<GameItem, GameItem, bool>)methods[6]
                .CreateDelegate(typeof(Func<GameItem, GameItem, bool>));
            MethodInfo destroy = FindDestroy();
            if (!PatchSupport.MethodFits(destroy, typeof(void), false, true)
                || !typeof(GameItemElement).IsAssignableFrom(destroy.DeclaringType))
                throw new InvalidOperationException("Unexpected item destruction shape.");
            PatchCompactor(harmony, patches, destroy,
                AccessTools.Method(typeof(PackedMaterials), nameof(DestroyPrefix)));
            MethodInfo save = FindSave();
            if (!PatchSupport.MethodFits(save, typeof(void), false, true))
                throw new InvalidOperationException("Unexpected store save shape.");
            PatchCompactor(harmony, patches, save, AccessTools.Method(typeof(PackedMaterials), nameof(BeforeSave)));
            MethodInfo change = AccessTools.Method(typeof(PackedMaterials), nameof(ChangePrefix));
            MethodInfo merge = AccessTools.Method(typeof(PackedMaterials), nameof(MergePrefix));
            MethodInfo finalizer = AccessTools.Method(typeof(PackedMaterials), nameof(ChangeFinalizer));
            for (int i = 0; i < 6; i++)
                PatchCompactor(harmony, patches, methods[i], i == 5 ? merge : change, finalizer);
            PatchFills(harmony, patches, methods, fill);
        }

        private static Type BindToolKinds(Type type)
        {
            MethodInfo[] methods = FindToolMethods();
            if (methods?.Length != 4 || !ToolKindsFit(type, methods[0], methods[1], methods[2], methods[3]))
                throw new InvalidOperationException("Unexpected material compactor tool kind or grid shape.");
            KindForLoose = (Func<GameItem, string, object>)methods[0]
                .CreateDelegate(typeof(Func<GameItem, string, object>));
            KindForPack = (Func<GameItem, GameItem, object>)methods[1]
                .CreateDelegate(typeof(Func<GameItem, GameItem, object>));
            kindOfTool = (Func<GameItem, object>)methods[2].CreateDelegate(typeof(Func<GameItem, object>));
            CompactorGrid = (Func<GameItem, GameGridInventory>)methods[3]
                .CreateDelegate(typeof(Func<GameItem, GameGridInventory>));
            return methods[0].ReturnType;
        }

        // Deconstructor output and spill routing work with grids and loose yields, and
        // ruined-machine salvage gives one loose yield at a time. Neither holds a live
        // pack-grid enumeration or retains a pack across calls to the packing routines.
        private static void PatchFills(Harmony harmony, List<KeyValuePair<MethodInfo, MethodInfo>> patches,
            MethodInfo[] methods, MethodInfo[] fill)
        {
            MethodInfo enter = AccessTools.Method(typeof(PackedMaterialFill), nameof(PackedMaterialFill.Enter));
            MethodInfo leave = AccessTools.Method(typeof(PackedMaterialFill), nameof(PackedMaterialFill.Leave));
            MethodInfo countSet = AccessTools.Method(typeof(PackedMaterialFill), nameof(PackedMaterialFill.CountSet));
            PatchCompactor(harmony, patches, fill[0], null, postfix: countSet);
            for (int i = 0; i < 6; i++)
                PatchCompactor(harmony, patches, methods[i], enter, leave);
            for (int i = 1; i < fill.Length; i++)
                PatchCompactor(harmony, patches, fill[i], enter, leave);
        }

        private static void PatchCompactor(Harmony harmony, List<KeyValuePair<MethodInfo, MethodInfo>> patches,
            MethodInfo method, MethodInfo prefix, MethodInfo finalizer = null, MethodInfo postfix = null)
        {
            if (prefix != null)
                patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(method, prefix));
            if (finalizer != null)
                patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(method, finalizer));
            if (postfix != null)
                patches.Add(new KeyValuePair<MethodInfo, MethodInfo>(method, postfix));
            harmony.Patch(method,
                prefix: prefix == null ? null : new HarmonyMethod(prefix) { priority = Priority.First },
                postfix: postfix == null ? null : new HarmonyMethod(postfix),
                finalizer: finalizer == null ? null : new HarmonyMethod(finalizer));
        }

        internal static void Reset()
        {
            BlockArchive(false);
            ComparisonInstalled = Installed = tried = false;
            placing = null;
            extractionDepth = 0;
            current = null;
            canMerge = null;
            KindForLoose = null;
            KindForPack = null;
            kindOfTool = null;
            CompactorGrid = null;
        }
    }
}
