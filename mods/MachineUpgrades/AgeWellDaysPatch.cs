using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    [HarmonyPatch]
    internal static class AgeWellDaysPatch
    {
        internal static bool Available = true;
        internal static Func<MethodInfo> FindDays = () =>
            AccessTools.DeclaredMethod(typeof(MachineWineRack), "GetAgingDays", new[] { typeof(GameItem) });

        private static bool Prepare()
        {
            Available = false;
            try
            {
                MethodInfo method = FindDays();
                Available = MemberShape.DeclaredMethod(method, typeof(MachineWineRack), "GetAgingDays",
                    true, typeof(int), typeof(GameItem)) && !method.IsGenericMethod
                    && !method.DeclaringType.IsGenericType;
                if (!Available)
                    Storage.Fault("ageing days shape", new InvalidOperationException(
                        "AgeWell upgrades disabled: the game's ageing routine changed."));
            }
            catch (Exception error) { Storage.Fault("ageing days shape", error); }
            return Available;
        }

        private static MethodBase TargetMethod() => FindDays();

        private static void Postfix(GameItem __0, ref int __result)
        {
            if (!MachineUpgradesMod.Running)
                return;
            try
            {
                Track track = Upgrades.FindTrack(__0, Effect.Cycles);
                // The game's result already includes the Quality bonus for one run.
                if (track != null)
                    __result = checked(__result * (1 + track.BonusAt(Upgrades.Level(__0, track))));
            }
            catch (Exception error) { Storage.Fault("multiplying ageing days", error); }
        }
    }
}
