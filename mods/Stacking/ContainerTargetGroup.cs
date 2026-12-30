using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;
using UnityEngine;

namespace Stacking
{
    internal static partial class ContainerTargetDrop
    {
        internal static Func<GameItem> GroupTarget = () => RenderHandler.RaycastElement<GameItem>(Input.mousePosition);
        private static readonly Lazy<bool> groupReady = new Lazy<bool>(CheckGroup);
        internal static bool GroupReady => groupReady.Value;
        internal static bool GroupPreview(GameItem source) =>
            ItemMultiSelectHandler.current?.IsGroupDraggingItem(source) == true;

        private static bool CheckGroup()
        {
            try
            {
                if (Ready && GroupFits(AccessTools.DeclaredMethod(typeof(ItemMultiSelectHandler), "EndGroupDrag",
                    Type.EmptyTypes), AccessTools.DeclaredField(typeof(ItemMultiSelectHandler), "selectedItems")))
                    return true;
                EngineRules.Reject("group drop shape", "the game's group drop is laid out differently; "
                    + "selected upgrades may be stored before use.");
            }
            catch (Exception error) { EngineRules.Fault("checking group drops", error); }
            return false;
        }

        internal static bool GroupFits(MethodInfo end, FieldInfo items) => end != null && !end.IsGenericMethod
            && end.IsPrivate && end.DeclaringType == typeof(ItemMultiSelectHandler) && end.Name == "EndGroupDrag"
            && PatchSupport.MethodFits(end, typeof(void), false, false)
            && items?.DeclaringType == typeof(ItemMultiSelectHandler) && items.Name == "selectedItems"
            && items.IsPrivate && items.IsInitOnly && MemberShape.Field(items, typeof(List<GameItemElement>), false);

        internal static Frame BeginGroup(List<GameItemElement> items)
        {
            Frame frame = Begin(true, null, null, 0);
            frame.Selected = items;
            try
            {
                if (!EngineRules.On || items == null)
                    return frame;
                GameItem target = GroupTarget();
                if (target == null || items.Exists(item => ReferenceEquals(item, target)))
                    return frame;
                var group = new Dictionary<GameItem, Frame>();
                foreach (GameItem source in items)
                {
                    if (source == null || source.parentInventory == null || source.unitCount < 1)
                        continue;
                    UpgradeDropTargets.Route route = UpgradeDropTargets.Find(source, target);
                    if (route == null || (route.KeepSource != null && route.KeepGroupSource == null))
                        continue;
                    var member = new Frame
                    {
                        Source = source,
                        Target = target,
                        Held = source.unitCount,
                        Route = route,
                        GroupMember = true
                    };
                    if (InitiallyAccepted(member))
                        group[source] = member;
                }
                frame.Group = group;
            }
            catch (Exception error) { EngineRules.Fault("starting a group upgrade drop", error); }
            return frame;
        }

        private static bool InitiallyAccepted(Frame member)
        {
            try
            {
                return member.Source.MayTarget(member.Target) && member.Source.CanTarget(member.Target)
                    && KeepAtSource(member, member.Source, member.Target);
            }
            catch (Exception)
            {
                // A pair whose early query fails retains the game's original branch.
                return false;
            }
        }
    }

    // A cancelled group drag restores its ghosts without going through EndGroupDrag.
    [HarmonyPatch(typeof(ItemMultiSelectHandler), "RestoreGhosts", new Type[0])]
    internal static class GroupDragCleanupPatch
    {
        internal static bool Ready { get; private set; }

        private static bool Prepare()
        {
            try
            {
                var restore = AccessTools.DeclaredMethod(typeof(ItemMultiSelectHandler), "RestoreGhosts",
                    Type.EmptyTypes);
                Ready = ContainerTargetDrop.GroupReady && PatchSupport.MethodFits(restore, typeof(void), false, false);
            }
            catch (Exception error)
            {
                Ready = false;
                Bridge.Fault("checking group drag cancellation", error);
            }
            return Ready;
        }

        private static void Prefix() => ContainerTargetDrop.ClearWeaponRoom();
    }

    [HarmonyPatch(typeof(ItemMultiSelectHandler), "EndGroupDrag", new Type[0])]
    internal static class ContainerTargetGroupPatch
    {
        private static bool Prepare() => ContainerTargetDrop.GroupReady;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(List<GameItemElement> ___selectedItems, out ContainerTargetDrop.Frame __state)
            => __state = ContainerTargetDrop.BeginGroup(___selectedItems);

        [HarmonyPrefix, HarmonyPriority(Priority.Last)]
        private static void PrepareSource() => ContainerTargetDrop.PrepareSource();

        private static void Finalizer(ContainerTargetDrop.Frame __state) => ContainerTargetDrop.End(__state);
    }
}
