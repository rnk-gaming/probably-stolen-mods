using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;
using UnityEngine;

namespace Backpacks
{
    [HarmonyPatch]
    internal static class TabSingleDrop
    {
        internal static bool Failed;
        internal static TabDragApi Api;
        internal static Func<bool> Enabled = () => Backpacks.Switch(TabHover.SettingKey);
        internal static Func<object> Find = () => TabHover.FindTab(Input.mousePosition).Grid;
        internal static Action<Exception> Report = error => Storage.Fault("single tab drop", error);
        internal static MethodBase TargetMethod() => (Api ??= TabDragShape.SingleApi()).End;
        internal static bool Prepare()
        {
            try
            {
                if (Failed)
                    return false;
                Api ??= TabDragShape.SingleApi();
                if (TabDragShape.SingleFits(Api) && TabHover.GameSharedShape())
                    return true;
                throw new InvalidOperationException("game API shape differs; single tab drops are disabled");
            }
            catch (Exception error)
            {
                Fail(error);
                return false;
            }
        }
        private static void Fail(Exception error)
        {
            if (Failed)
                return;
            Failed = true;
            TabDragRules.Report(Report, error);
        }
        internal static void Prefix(object __instance, bool __0)
        {
            if (!TabHover.Active || Failed || TabDrop.Failed || !TabDrop.SingleReady || __0)
                return;
            try
            {
                if (!Enabled())
                    return;
                if (Api == null || !Api.Owner.IsInstanceOfType(__instance))
                    throw new InvalidOperationException("unexpected single drag handler");
                bool hasItem = Api.LastItem.GetValue(__instance) != null;
                if (hasItem)
                    return;
                // IsDraggingItem stays true throughout EndDrag's tab search, so the
                // prepared postfix can supply this grid after the outer slot is cleared.
                if (TabDragRules.ClearSingle(__0, true, hasItem, Find() is GameGridInventory))
                    Api.Inventory.SetValue(__instance, null);
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }
    }
}
