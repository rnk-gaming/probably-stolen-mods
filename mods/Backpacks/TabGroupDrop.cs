using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;
using UnityEngine;

namespace Backpacks
{
    [HarmonyPatch]
    internal static class TabGroupDrop
    {
        internal static bool Failed;
        internal static TabDragApi Api;
        internal static Func<bool> Enabled = () => Backpacks.Switch(TabHover.SettingKey);
        internal static Func<object> Find = () => TabHover.FindTab(Input.mousePosition).Grid;
        internal static Func<object, object[]> Snapshot = handler =>
            ((List<GameItemElement>)Api.Items.GetValue(handler)).ToArray();
        internal static Func<object, object, bool> Eligible = (value, target) =>
        {
            GameItemElement item = (GameItemElement)value;
            return TabDragRules.MoveItem(() => item != null && !item.IsDestroyed(),
                () => item.parentInventory != null, () => item.MayRemove(), () => item.MaxNumRemove() >= 1,
                () => GeneralHelper.MayPlayerInsertInto((GameInventory)target),
                () => ReferenceEquals(item.parentInventory, target));
        };
        internal static Action<object, object> Move = (item, target) => GraphUtils.TryAcceptAll((GameInventory)target,
            (GameItem)item);
        internal static Action<Exception> Report = error => Storage.Fault("group tab drop", error);
        internal static MethodBase TargetMethod() => (Api ??= TabDragShape.GroupApi()).End;
        internal static bool Prepare()
        {
            try
            {
                if (Failed)
                    return false;
                Api ??= TabDragShape.GroupApi();
                if (TabDragShape.GroupFits(Api) && TabDragShape.TransferFits() && TabHover.GameSharedShape())
                    return true;
                throw new InvalidOperationException("game API shape differs; group tab drops are disabled");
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
        internal static bool Prefix(object __instance)
        {
            if (!TabHover.Active || Failed)
                return true;
            try
            {
                if (!Enabled())
                    return true;
                if (Api == null || !Api.Owner.IsInstanceOfType(__instance))
                    throw new InvalidOperationException("unexpected group drag handler");
                object target = Find();
                if (!(target is GameGridInventory))
                    return true;
                return TabDragRules.RunGroup(() => Snapshot(__instance), item => Eligible(item, target),
                    item => Move(item, target), () => Close(__instance), Fail);
            }
            catch (Exception error)
            {
                Fail(error);
                return true;
            }
        }

        private static void Close(object handler)
        {
            // A failed closing step must not prevent the remaining steps, especially Idle.
            try
            {
                Api.Restore.Invoke(handler, null);
            }
            catch (Exception error)
            {
                Fail(error);
            }
            try
            {
                Api.ClearTarget.Invoke(handler, null);
            }
            catch (Exception error)
            {
                Fail(error);
            }
            try
            {
                Api.ClearSelection.Invoke(handler, null);
            }
            catch (Exception error)
            {
                Fail(error);
            }
            try
            {
                Api.State.SetValue(handler, Api.Idle);
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }
    }
}
