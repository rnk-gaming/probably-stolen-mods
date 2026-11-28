using System;
using HarmonyLib;

namespace FarmStoryTweaks
{
    // Every counter offer passes here. Owned returns must pass unchanged; only sale offers roll.
    [HarmonyPatch(typeof(PlayerStore), nameof(PlayerStore.TryAddDirectSellingItemToTable),
        new Type[] { typeof(GameItem), typeof(bool), typeof(bool), typeof(bool), typeof(int) })]
    internal static class MachineStockGatePatch
    {
        private static bool Prefix(GameItem gameItem, bool isOwend, ref bool __result)
        {
            try
            {
                if (MachineStock.Placing || gameItem == null || isOwend)
                    return true;
                string id = gameItem.identifier;
                if (id == null || !MachineStock.IsManaged(id))
                    return true;

                bool offered = MachineStock.Roll(MachineStock.PlayerOwns(id));
                if (offered)
                    return true;

                // A removal fault must still withhold the offer. Other gate faults let the game run.
                // This reason reaches only the log, so it does not belong in the text table.
                try
                {
                    GraphUtils.DestroyIfUnplaced(gameItem, "Farm Story Tweaks: machine not offered this visit");
                }
                catch (Exception error)
                {
                    Faults.Report("removing a machine that is not offered", error);
                }
                __result = false;
                return false;
            }
            catch (Exception error)
            {
                Faults.Report("checking a machine offer", error);
                return true;
            }
        }
    }
}
