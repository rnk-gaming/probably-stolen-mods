using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    internal static class ChargingShape
    {
        internal static bool Callback(string name, Type type)
        {
            PropertyInfo property = typeof(GameItem).GetProperty(name);
            if (property != null)
                return MemberShape.Property(property, type, false, true, true)
                    && MemberShape.Method(property.GetSetMethod(), typeof(void), false, true, type);
            FieldInfo field = typeof(GameItem).GetField(name);
            return MemberShape.Field(field, type, false) && !field.IsInitOnly;
        }

        internal static bool Prepare(string id, Func<bool> check)
        {
            try
            {
                if (check())
                    return true;
                throw new InvalidOperationException(id + " upgrades disabled: factory or callback changed.");
            }
            catch (Exception error) { Storage.Fault(id + " factory shape", error); }
            return false;
        }
    }

    [HarmonyPatch]
    internal static class RechargerCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static bool ChargingAvailable = true;
        internal static bool PictureAvailable;
        internal static Func<string, Type, bool> CheckCallback = ChargingShape.Callback;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineRecharger), "Recharger", Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = MachineCharging.AttachRecharger;

        private static bool Prepare()
        {
            Available = MachineFactoryShape.Prepare(
                typeof(MachineRecharger), FindFactory, "Recharger", Upgrades.Recharger);
            ChargingAvailable = Available && ChargingShape.Prepare(Upgrades.Recharger + " Charging", () =>
                CheckCallback("onCycleEndSlotItemFunc", typeof(Action<GameItem, GameInventory, SlotMarker>)));
            PictureAvailable = Available && ChargingShape.Prepare(Upgrades.Recharger + " picture", () =>
                CheckCallback("getItemSpriteModifierForItemFunc", typeof(Func<GameItem, List<ItemSpriteModifier>>))
                && RechargerPicture.Prepare());
            return Available;
        }

        private static MethodBase TargetMethod() => FindFactory();

        private static void Postfix(GameItem __result) => PatchGuard.Run("preparing recharger", __result, Attach);
    }

    [HarmonyPatch]
    internal static class PowerBlocCreatedChargingPatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(FurnitureItemDirectory), "CreatePowerBlock", Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = MachineCharging.AttachPowerBloc;

        private static bool Prepare() => Available = ChargingShape.Prepare(Upgrades.PowerBloc, Matches);

        private static bool Matches()
        {
            MethodInfo factory = FindFactory();
            return MemberShape.Method(factory, typeof(GameItem), false, false, Type.EmptyTypes)
                && factory.DeclaringType == typeof(FurnitureItemDirectory) && !factory.DeclaringType.IsGenericType
                && factory.Name == "CreatePowerBlock" && factory.IsPrivate && !factory.IsGenericMethod
                && ChargingShape.Callback("onCycleEndEarlySlotItemFunc",
                    typeof(Action<GameItem, GameInventory, SlotMarker>));
        }

        private static MethodBase TargetMethod() => FindFactory();

        private static void Postfix(GameItem __result) => PatchGuard.Run("preparing PowerBloc", __result, Attach);
    }
}
