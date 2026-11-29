using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    [HarmonyPatch]
    [HarmonyPriority(Priority.Last)]
    internal static class AnimalCageCreatedWearPatch
    {
        private static readonly Action<GameItem> Attach = CageWear.Attach;
        internal static Func<bool> ShapeMatches = InstalledShape;

        private static MethodBase TargetMethod() =>
            typeof(AnimalCage).GetMethod("CreateAnimalCage", Type.EmptyTypes);

        private static bool Prepare()
        {
            CageWear.Available = false;
            try
            {
                CageWear.Available = ShapeMatches();
                if (!CageWear.Available)
                    Storage.Fault("cage shape", new InvalidOperationException(
                        "Animal Cage upgrade disabled: the game's factory, cycle or tag accessors changed."));
            }
            catch (Exception error) { Storage.Fault("cage shape", error); }
            return CageWear.Available;
        }

        private static bool InstalledShape() => Matches((MethodInfo)TargetMethod(),
            typeof(GameItem).GetProperty("onCycleEndSlotItemFunc"),
            typeof(GameItem).GetMethod("GetTagReadonly", new[] { typeof(string) }),
            typeof(GameItem).GetMethod("ModifyTag", new[] { typeof(string), typeof(Action<TagState>), typeof(bool) }),
            typeof(TagState).GetMethod("GetInt", Type.EmptyTypes),
            typeof(TagState).GetMethod("SetInt", new[] { typeof(int) }),
            typeof(TagState).GetMethod("Enable", Type.EmptyTypes));

        internal static bool Matches(MethodInfo factory, PropertyInfo cycle, MethodInfo read,
            MethodInfo modify, MethodInfo getInt, MethodInfo setInt, MethodInfo enable) =>
            MemberShape.DeclaredMethod(factory, typeof(AnimalCage), "CreateAnimalCage", true, typeof(GameItem))
            && MemberShape.Property(cycle, typeof(Action<GameItem, GameInventory, SlotMarker>), false, true, true)
            && cycle.DeclaringType.IsAssignableFrom(typeof(GameItem)) && cycle.Name == "onCycleEndSlotItemFunc"
            && MemberShape.Method(cycle.GetSetMethod(), typeof(void), false, true,
                typeof(Action<GameItem, GameInventory, SlotMarker>))
            && MemberShape.DeclaredMethod(read, typeof(GameItem), "GetTagReadonly", false,
                typeof(TagState), typeof(string))
            && MemberShape.DeclaredMethod(modify, typeof(GameItem), "ModifyTag", false,
                typeof(GameItem), typeof(string), typeof(Action<TagState>), typeof(bool))
            && MemberShape.DeclaredMethod(getInt, typeof(TagState), "GetInt", false, typeof(int))
            && MemberShape.DeclaredMethod(enable, typeof(TagState), "Enable", false, typeof(TagState))
            && MemberShape.DeclaredMethod(setInt, typeof(TagState), "SetInt", false, typeof(TagState), typeof(int));

        private static void Postfix(GameItem __result) =>
            PatchGuard.Run("preparing animal cage", __result, Attach);
    }
}
