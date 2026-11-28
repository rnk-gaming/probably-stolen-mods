using System;
using System.Collections.Generic;
using HarmonyLib;

namespace MachineUpgrades
{
    // Priority.Last makes our wrapper outermost, so other mods' cycle wrappers run
    // once per batch too. Factory results do not have their identifiers yet.
    [HarmonyPatch(typeof(MachineFurnace), nameof(MachineFurnace.Furnace))]
    [HarmonyPriority(Priority.Last)]
    internal static class FurnaceCreatedUpgradePatch
    {
        private static readonly Action<GameItem> Prepare = PrepareFurnace;

        private static void Postfix(GameItem __result) => PatchGuard.Run("preparing furnace", __result, Prepare);

        private static void PrepareFurnace(GameItem item)
        {
            Upgrades.Attach(item);
            Upgrades.AttachBatches(item);
        }
    }

    [HarmonyPatch(typeof(MachinePrinter), nameof(MachinePrinter.Printer))]
    internal static class PrinterCreatedStorageRestorePatch
    {
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static void Postfix(GameItem __result) => PatchGuard.Run("preparing printer", __result, Attach);
    }

    // The Old Hydroponic System uses the same factory.
    [HarmonyPatch(typeof(MachineHydroponic), nameof(MachineHydroponic.Hydroponic))]
    internal static class HydroponicCreatedStorageRestorePatch
    {
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static void Postfix(GameItem __result) =>
            PatchGuard.Run("preparing hydroponic system", __result, Attach);
    }

    [HarmonyPatch(typeof(MachineChemFinisher), nameof(MachineChemFinisher.ChemFinisher))]
    internal static class ChemFinisherCreatedStorageRestorePatch
    {
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static void Postfix(GameItem __result) => PatchGuard.Run("preparing chem finisher", __result, Attach);
    }

    [HarmonyPatch(typeof(MachineDesequencer), nameof(MachineDesequencer.FinishDesequencer))]
    internal static class DesequencerFinishedOutputUpgradePatch
    {
        private static readonly Action<GameItem, GameSlotInventory> AddOutput = Upgrades.AddExtraOutput;

        private static void Postfix(GameItem item, GameSlotInventory outputSlot) =>
            PatchGuard.Run("desequencer output", item, outputSlot, AddOutput);
    }

    // Upgrade bonuses ride on top of whatever the modules give.
    [HarmonyPatch(typeof(ModuleHelper), nameof(ModuleHelper.ComputeModuleEffect),
        new[] { typeof(List<GameItem>), typeof(GameItem) })]
    internal static class ModuleComputedUpgradeBonusPatch
    {
        private static readonly Action<GameItem> AddBonus = Upgrades.AddBonus;

        private static void Postfix(GameItem system) => PatchGuard.Run("machine bonus", system, AddBonus);
    }

    // ApplyModifiedPower has no lower bound, unlike ApplyBasicModuleEffect.
    [HarmonyPatch(typeof(ModuleHelper), nameof(ModuleHelper.ApplyModifiedPower))]
    internal static class ModulePowerUpgradeFloorPatch
    {
        private static readonly Action<GameItem> ClampPower = Upgrades.ClampPower;

        private static void Postfix(GameItem item) => PatchGuard.Run("machine power floor", item, ClampPower);
    }
}
