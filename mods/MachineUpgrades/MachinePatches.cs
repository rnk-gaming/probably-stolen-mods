using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    // Priority.Last makes our wrapper outermost, so other mods' cycle wrappers run
    // once per batch too. Factory results do not have their identifiers yet.
    [HarmonyPatch(typeof(MachineFurnace), nameof(MachineFurnace.Furnace), new Type[0])]
    [HarmonyPriority(Priority.Last)]
    internal static class FurnaceCreatedUpgradePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineFurnace), nameof(MachineFurnace.Furnace), Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = PrepareFurnace;

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachineFurnace), FindFactory, nameof(MachineFurnace.Furnace), Upgrades.Furnace);

        private static void Postfix(GameItem __result) => PatchGuard.Run("preparing furnace", __result, Attach);

        private static void PrepareFurnace(GameItem item)
        {
            Upgrades.Attach(item);
            Upgrades.AttachBatches(item);
        }
    }

    [HarmonyPatch]
    internal static class FurnaceProductionPatch
    {
        private const string MethodName = nameof(MachineHelper.OnMachineActioned);
        private const string FaultLocation = "furnace production marker";
        private static readonly Type[] Arguments = { typeof(GameItem), typeof(GameInventory) };

        private static MethodInfo TargetMethod() => AccessTools.DeclaredMethod(typeof(MachineHelper),
            MethodName, Arguments);

        private static bool Prepare()
        {
            try
            {
                MethodInfo method = TargetMethod();
                if (MemberShape.DeclaredMethod(method, typeof(MachineHelper), MethodName, true, typeof(void), Arguments))
                    return true;
                throw ReportNotes.Mismatch("Furnace production marker changed; checking input for batch progress.");
            }
            catch (Exception error)
            {
                Storage.Fault(FaultLocation, error);
                return false;
            }
        }

        // An optional marker must not abort the game's PatchAll and remove the batch wrapper.
        private static Exception Cleanup(Exception error)
        {
            if (error != null)
                Storage.Fault(FaultLocation, error);
            return null;
        }

        // Both recipes spend power and consume input before calling the module-effect hook.
        private static void Postfix(GameItem __0) => Upgrades.RecordProduction(__0);
    }

    [HarmonyPatch(typeof(MachinePrinter), nameof(MachinePrinter.Printer), new Type[0])]
    internal static class PrinterCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachinePrinter), nameof(MachinePrinter.Printer), Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachinePrinter), FindFactory, nameof(MachinePrinter.Printer), Upgrades.Printer);

        private static void Postfix(GameItem __result) => PatchGuard.Run("preparing printer", __result, Attach);
    }

    // The Old Hydroponic System uses the same factory.
    [HarmonyPatch(typeof(MachineHydroponic), nameof(MachineHydroponic.Hydroponic), new Type[0])]
    internal static class HydroponicCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () => AccessTools.DeclaredMethod(
            typeof(MachineHydroponic), nameof(MachineHydroponic.Hydroponic), Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachineHydroponic), FindFactory, nameof(MachineHydroponic.Hydroponic), Upgrades.Hydroponic);

        private static void Postfix(GameItem __result) =>
            PatchGuard.Run("preparing hydroponic system", __result, Attach);
    }

    [HarmonyPatch(typeof(MachineChemFinisher), nameof(MachineChemFinisher.ChemFinisher), new Type[0])]
    internal static class ChemFinisherCreatedStorageRestorePatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindFactory = () => AccessTools.DeclaredMethod(
            typeof(MachineChemFinisher), nameof(MachineChemFinisher.ChemFinisher), Type.EmptyTypes);
        private static readonly Action<GameItem> Attach = Upgrades.Attach;

        private static bool Prepare() => Available = MachineFactoryShape.Prepare(
            typeof(MachineChemFinisher), FindFactory, nameof(MachineChemFinisher.ChemFinisher), Upgrades.ChemFinisher);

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
