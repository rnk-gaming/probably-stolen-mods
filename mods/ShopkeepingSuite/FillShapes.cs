using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static class FillShapes
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        internal static Func<string, MemberInfo, MemberInfo> Lookup = (name, member) => member;
        internal static Action<MethodInfo, HarmonyMethod> Install =
            (method, prefix) => new Harmony(Shapes.Owner).Patch(method, prefix: prefix, finalizer: Finalizer);
        internal static HarmonyMethod Finalizer => new HarmonyMethod(typeof(FillDrop).GetMethod("Finalizer", Any))
        { priority = int.MinValue };
        internal static MethodInfo Target => typeof(GameItem).GetMethod("Target", new[] { typeof(GameItem) });

        internal static void Enable()
        {
            try
            {
                if (Fits())
                    Install(Target, new HarmonyMethod(typeof(FillDrop).GetMethod("Prefix", Any))
                    { priority = 900 });
            }
            catch (Exception error)
            {
                Settings.Disabled.Add("fill_from_container");
                SuiteMod.Fault("fill_from_container unavailable", error);
            }
        }

        private static void Require(bool matches, string name)
        {
            if (!matches)
                throw new InvalidOperationException(name + " shape differs; container filling is off.");
        }

        private static void Method(string name, MethodInfo method, Type result, bool isStatic, params Type[] args)
            => Require(MemberShape.Method(Lookup(name, method) as MethodInfo, result, isStatic, true, args), name);

        private static void Member(string name, MemberInfo member, Type type, bool isStatic = false, bool write = false)
        {
            MemberInfo found = Lookup(name, member);
            bool matches = found is FieldInfo field
                ? field.IsPublic && MemberShape.Field(field, type, isStatic) && (!write || !field.IsInitOnly)
                : found is PropertyInfo property && MemberShape.Property(property, type, isStatic, true, true)
                    && (!write || property.GetSetMethod()?.IsStatic == isStatic);
            Require(matches, name);
        }

        internal static bool Fits()
        {
            CheckMethods();
            Member("unitCount", typeof(GameItem).GetProperty("unitCount", Any), typeof(int), write: true);
            Member("parentInventory", typeof(GameItem).GetProperty("parentInventory", Any), typeof(GameInventory));
            Member("identifier", (MemberInfo)typeof(GameItem).GetField("identifier", Any)
                ?? typeof(GameItem).GetProperty("identifier", Any), typeof(string));
            Member("invElement", typeof(EmporiumEntry).GetProperty("invElement", Any), typeof(GameGridInventory));
            Member("backInvinvElement", (MemberInfo)typeof(EmporiumEntry).GetField("backInvinvElement", Any)
                ?? typeof(EmporiumEntry).GetProperty("backInvinvElement", Any), typeof(GameGridInventory));
            Member("Instance", (MemberInfo)typeof(EmporiumEntry).GetField("Instance", Any)
                ?? typeof(EmporiumEntry).GetProperty("Instance", Any), typeof(EmporiumEntry), true);
            Member("current", (MemberInfo)typeof(OverlayHandler).GetField("current", Any)
                ?? typeof(OverlayHandler).GetProperty("current", Any), typeof(OverlayHandler), true);
            return true;
        }

        private static void CheckMethods()
        {
            Method("Target", Target, typeof(void), false, typeof(GameItem));
            Method("GetSplitItem", typeof(GameItem).GetMethod("GetSplitItem", new[] { typeof(int) }),
                typeof(GameItem), false, typeof(int));
            Method("IsTag", typeof(GameItem).GetMethod("IsTag", new[] { typeof(string) }),
                typeof(bool), false, typeof(string));
            Method("Destroy", typeof(GameItem).GetMethod("Destroy", Type.EmptyTypes), typeof(void), false);
            Method("Validate", typeof(GameItem).GetMethod("Validate", Type.EmptyTypes), typeof(void), false);
            Method("IsDestroyed", typeof(GameItemElement).GetMethod("IsDestroyed", Type.EmptyTypes),
                typeof(bool), false);
            Method("IsItemOwned", typeof(GeneralHelper).GetMethod("IsItemOwned", new[] { typeof(GameItem) }),
                typeof(bool), true, typeof(GameItem));
            Method("TransferLiquid", typeof(WaterHelper).GetMethod("TransferLiquid", new[] {
                typeof(GameItem), typeof(GameItem) }), typeof(void), true, typeof(GameItem), typeof(GameItem));
            Method("IsEmpty", typeof(WaterHelper).GetMethod("IsEmpty", new[] { typeof(GameItem) }),
                typeof(bool), true, typeof(GameItem));
            Method("IsFaucet", typeof(WaterHelper).GetMethod("IsFaucet", new[] { typeof(GameItem) }),
                typeof(bool), true, typeof(GameItem));
            Method("IsDrain", typeof(WaterHelper).GetMethod("IsDrain", new[] { typeof(GameItem) }),
                typeof(bool), true, typeof(GameItem));
            Method("UpdateWaterBottleSound", typeof(WaterHelper).GetMethod("UpdateWaterBottleSound", new[] {
                typeof(GameItem) }), typeof(void), true, typeof(GameItem));
            Method("PourWater", typeof(AudioHelper).GetMethod("PourWater", Type.EmptyTypes), typeof(void), true);
            Method("TryAcceptAll", typeof(GraphUtils).GetMethod("TryAcceptAll", new[] {
                typeof(GraphNodeStorage), typeof(GameItem), typeof(int) }), typeof(int), true,
                typeof(GraphNodeStorage), typeof(GameItem), typeof(int));
            Method("UpdateInventoryStateUI", typeof(OverlayHandler).GetMethod("UpdateInventoryStateUI",
                Type.EmptyTypes),
                typeof(void), false);
        }
    }
}
