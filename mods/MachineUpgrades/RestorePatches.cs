using System;
using HarmonyLib;

namespace MachineUpgrades
{
    [HarmonyPatch(typeof(StorageExpansionHelper), "RestoreTabs", new[] { typeof(GameItem) })]
    [HarmonyPriority(Priority.Last)]
    internal static class MachineDecodedStorageRestorePatch
    {
        private static readonly Action<GameItem> Restore = Upgrades.RestoreDecodedStorage;

        private static void Postfix(GameItem item) =>
            PatchGuard.Run("restoring machine storage before its contents", item, Restore);
    }
}
