using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    [HarmonyPatch]
    internal static class BottlePrinterCreatedPatch
    {
        internal static bool Available;
        private const string OtherMod = "better_bottle_printer";
        private const string ConflictMessage = "[Machine Upgrades] incompatible mod " + OtherMod;
        private static bool logged;
        private static bool? compatible;

        internal static bool Active => MachineUpgradesMod.Running && compatible == true;

        // The first assets-loaded event follows discovery of all local and Workshop mods.
        internal static void ModsLoaded(LoadedMod _)
        {
            if (compatible.HasValue)
                return;
            compatible = false;
            try
            {
                compatible = !Incompatible.Running(OtherMod);
                if (compatible == false)
                    ReportConflict(ConflictMessage);
            }
            catch (Exception error) { Storage.Fault("looking for Better Bottle Printer", error); }
        }

        // The counter note may notice the same conflict before or after the printer does.
        internal static void ReportConflict(string message)
        {
            if (message == ConflictMessage)
            {
                if (logged)
                    return;
                logged = true;
                message = Storage.Prefix + " Bottle Printer switched off: incompatible mod " + OtherMod;
            }
            Storage.Log?.Invoke(message);
        }

        internal static Func<MethodInfo> FindFactory = () =>
            AccessTools.DeclaredMethod(typeof(MachineBottlePrinter), "BottlePrinter", Type.EmptyTypes);
        internal static Func<MethodInfo> FindGate = () =>
            AccessTools.DeclaredMethod(typeof(MachineBottlePrinter), "CanUpgradePrinter", new[] { typeof(GameItem) });

        // A changed gate must not prevent the early restore from reading a saved count.
        internal static Func<GameItem, int> NativeCount = SavedCount;
        internal static Func<GameItem, bool> GameCanUpgrade;

        private static int SavedCount(GameItem printer) =>
            printer.GetTagReadonly("BOTTLE_PRINTER_UPGRADE_COUNT_TAG").GetInt();

        private static bool Prepare()
        {
            NativeCount = SavedCount;
            GameCanUpgrade = null;
            Available = ChargingShape.Prepare(Upgrades.BottlePrinter, Matches);
            if (Available)
                NativeBottleButtons.Prepare();
            return Available;
        }

        private static bool Matches()
        {
            Type owner = typeof(MachineBottlePrinter);
            MethodInfo gate = FindGate();
            MethodInfo count = AccessTools.DeclaredMethod(owner, "GetUpgradeCount", new[] { typeof(GameItem) });
            if (!MachineFactoryShape.Matches(owner, FindFactory(), "BottlePrinter")
                || !BottlePrinterOutputShapePatch.ResizeMatches()
                || !PrinterMethod(gate, "CanUpgradePrinter", typeof(bool))
                || !PrinterMethod(count, "GetUpgradeCount", typeof(int))
                || !ChargingShape.Callback("onLoaded", typeof(Action<GameItem>))
                || !ChargingShape.Callback("onItemTargetThisFunc", typeof(Action<GameItem, GameItem>))
                || !ControlsMatch())
                return false;
            GameCanUpgrade = (Func<GameItem, bool>)gate.CreateDelegate(typeof(Func<GameItem, bool>));
            NativeCount = (Func<GameItem, int>)count.CreateDelegate(typeof(Func<GameItem, int>));
            return true;
        }

        // We use the completed window, not a patch on the tuple-returning builder.
        private static bool ControlsMatch()
        {
            Type button = typeof(MachineryButton);
            Type rule = typeof(Func<GameItem, GameInventory, bool>);
            PropertyInfo acceptance = typeof(GameGridInventory).GetProperty("mayInventoryAddItemFunc");
            PropertyInfo open = typeof(PixelWindow).GetProperty("openCallback");
            return MemberShape.Property(acceptance, rule, false, true, true)
                && MemberShape.Method(acceptance.GetSetMethod(), typeof(void), false, true, rule)
                && MemberShape.Property(open, typeof(Action), false, true, true)
                && MemberShape.Method(open.GetSetMethod(), typeof(void), false, true, typeof(Action))
                && MemberShape.Method(typeof(MachineryStack).GetMethod("Detach", new[] { typeof(PixelElement) }),
                    typeof(bool), false, true, typeof(PixelElement))
                && MemberShape.Method(typeof(MachineryStack).GetMethod("Add", new[] { typeof(PixelElement) }),
                    typeof(MachineryStack), false, true, typeof(PixelElement))
                && button.GetConstructor(new[] { typeof(string), typeof(Action), typeof(int), typeof(int) }) != null
                && MemberShape.Method(button.GetMethod("SetDescription", new[] { typeof(string) }),
                    button, false, true, typeof(string))
                && button.GetMethod("Enable", Type.EmptyTypes) is { IsStatic: false, IsGenericMethod: false }
                && button.GetMethod("Disable", Type.EmptyTypes) is { IsStatic: false, IsGenericMethod: false };
        }

        private static bool PrinterMethod(MethodInfo method, string name, Type result) =>
            MemberShape.DeclaredMethod(method, typeof(MachineBottlePrinter), name, true, result, typeof(GameItem))
            && !method.IsGenericMethod;

        private static MethodBase TargetMethod() => FindFactory();

        private static readonly Action<GameItem> Attach = PrinterPanel.Attach;

        private static void Postfix(GameItem __result) =>
            PatchGuard.Run("preparing Bottle Printer", __result, Attach);
    }
}
