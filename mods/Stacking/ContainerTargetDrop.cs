using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace Stacking
{
    // EndDrag tries storage before targeting. Keep a usable material at its source
    // until targeting has paid for the drop; grid and window drops have no item target.
    internal static partial class ContainerTargetDrop
    {
        internal sealed class Frame
        {
            internal Frame Previous;
            internal GameItem Source, Target, DragItem;
            internal int Held, DragCount;
            internal UpgradeDropTargets.Route Route;
            internal Dictionary<GameItem, Frame> Group;
            internal List<GameItemElement> Selected;
            internal bool GroupMember;
            internal bool Asking;
        }

        [ThreadStatic] private static Frame current;
        [ThreadStatic] private static Dictionary<(GameItem Tool, GameItem Weapon), bool> weaponRoom;
        internal static bool GroupDrop => current?.Selected != null;
        internal static bool GroupSource(GameItem item) =>
            item is GameItemElement element && current?.Selected?.Contains(element) == true;
        internal static GameItem DragItem => current?.DragItem;
        internal static bool Unmoved(GameItem target) => DragItem != null && current.Target == target
            && DragItem.unitCount == current.DragCount;
        private static readonly Lazy<bool> ready = new Lazy<bool>(Check);
        internal static bool Ready => ready.Value;

        internal static void ClearWeaponRoom() => weaponRoom?.Clear();

        // StartDrag asks about every visible weapon. Keep the answers through Drag and EndDrag.
        // Separate still reserves live places before it moves anything.
        internal static bool RoomForDisassembly(GameItem tool, GameItem weapon)
        {
            bool dropping = (tool == DragItem && weapon == current?.Target) || GroupSource(tool);
            if (!dropping && tool != PourDragPreview.Item && !(GroupDragCleanupPatch.Ready && GroupPreview(tool)))
                return WeaponStacks.RoomForDisassembly(weapon);

            weaponRoom ??= new();
            var pair = (tool, weapon);
            if (!weaponRoom.TryGetValue(pair, out bool room))
            {
                // Keep the game's yes if the search faults or asks about the same pair again.
                weaponRoom[pair] = true;
                room = WeaponStacks.RoomForDisassembly(weapon);
                weaponRoom[pair] = room;
            }
            if (!room && dropping)
                StackRefusals.NoRoom(weapon);
            return room;
        }

        private static bool Check()
        {
            try
            {
                if (GameShape.Ready && Fits(
                    AccessTools.Method(typeof(ItemMouseDragHandler), "EndDrag", new[] { typeof(bool) }),
                    AccessTools.Field(typeof(ItemMouseDragHandler), "currentItem"),
                    AccessTools.Field(typeof(ItemMouseDragHandler), "lastItem"),
                    AccessTools.Field(typeof(ItemMouseDragHandler), "currentRemove"),
                    AccessTools.Method(typeof(GameItem), "MayHaveValidInventorySlot", new[] { typeof(GameItem) }))
                    && TargetFits("MayTarget") && TargetFits("CanTarget"))
                    return true;
                EngineRules.Report("container drop shape", "the game's container drop is laid out differently; "
                    + "materials may be stored before they are used on a container.");
            }
            catch (Exception error)
            {
                EngineRules.Fault("checking container drops", error);
            }
            return false;
        }

        private static bool TargetFits(string name) => MemberShape.DeclaredMethod(
            AccessTools.Method(typeof(GameItem), name, new[] { typeof(GameItem) }),
            typeof(GameItem), name, false, typeof(bool), typeof(GameItem));

        internal static bool Fits(MethodInfo end, FieldInfo source, FieldInfo target, FieldInfo held,
            MethodInfo admission) =>
            end?.DeclaringType == typeof(ItemMouseDragHandler) && end.Name == "EndDrag"
                && !end.IsGenericMethod && PatchSupport.MethodFits(end, typeof(void), false, false, typeof(bool))
                && source?.DeclaringType == typeof(ItemMouseDragHandler) && source.Name == "currentItem"
                && MemberShape.Field(source, typeof(GameItemElement), false)
                && target?.DeclaringType == typeof(ItemMouseDragHandler) && target.Name == "lastItem"
                && MemberShape.Field(target, typeof(GameItem), false)
                && held?.DeclaringType == typeof(ItemMouseDragHandler) && held.Name == "currentRemove"
                && MemberShape.Field(held, typeof(int), false)
                && admission != null && !admission.IsGenericMethod
                && MemberShape.DeclaredMethod(admission, typeof(GameItem), "MayHaveValidInventorySlot",
                    false, typeof(bool), typeof(GameItem));

        internal static Frame Begin(bool cancelled, GameItem source, GameItem target, int held)
        {
            var frame = new Frame { Previous = current, DragItem = cancelled ? null : source, Target = target };
            current = frame;
            try
            {
                frame.DragCount = frame.DragItem?.unitCount ?? 0;
                if (!cancelled && EngineRules.On && source != null && target != null
                    && source.parentInventory != null
                    && !ReferenceEquals(source, target) && source.unitCount > 0 && held > 0)
                {
                    frame.Route = UpgradeDropTargets.Find(source, target);
                    if (frame.Route == null)
                        return frame;
                    frame.Source = source;
                    frame.Held = Math.Min(held, source.unitCount);
                }
            }
            catch (Exception error)
            {
                EngineRules.Fault("starting a container drop", error);
            }
            return frame;
        }

        internal static void End(Frame frame)
        {
            if (frame != null)
                current = frame.Previous;
            if (current == null)
                ClearWeaponRoom();
        }

        internal static Frame Match(GameItem source, GameItem target)
        {
            try
            {
                Frame frame = current;
                if (frame?.Group != null)
                    frame = source != null && frame.Group.TryGetValue(source, out Frame member) ? member : null;
                return frame?.Source != null && !frame.Asking && ReferenceEquals(frame.Source, source)
                    && ReferenceEquals(frame.Target, target) && EngineRules.On ? frame : null;
            }
            catch (Exception error)
            {
                EngineRules.Fault("checking a container drop", error);
                return null;
            }
        }

        internal static void PrepareSource()
        {
            Frame frame = current;
            if (frame?.Group != null)
            {
                foreach (Frame member in frame.Group.Values)
                    PrepareSource(member);
                return;
            }
            PrepareSource(frame);
        }

        private static void PrepareSource(Frame frame)
        {
            if (frame?.Source == null || frame.Route.KeepSource == null)
                return;
            try
            {
                // Backpacks' capture prefix has now run. Prepare its finalizer even
                // when the game never asks about insertion (for example a full bag).
                var keep = frame.GroupMember ? frame.Route.KeepGroupSource : frame.Route.KeepSource;
                if (keep == null || !keep(frame.Source, frame.Target, frame.Held))
                    frame.Source = null;
            }
            catch (Exception error)
            {
                frame.Source = null;
                EngineRules.Fault("keeping dropped upgrade material at source", error);
            }
        }

        internal static bool KeepAtSource(Frame frame, GameItem source, GameItem target) =>
            frame.Route.OtherAllows == null || !frame.Route.OtherAllows()(source, target);
    }

    [HarmonyPatch(typeof(ItemMouseDragHandler), "EndDrag", new[] { typeof(bool) })]
    internal static class ContainerTargetDragPatch
    {
        private static bool Prepare() => ContainerTargetDrop.Ready;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(bool __0, GameItemElement ___currentItem, GameItem ___lastItem,
            int ___currentRemove, out ContainerTargetDrop.Frame __state)
            => __state = ContainerTargetDrop.Begin(__0, ___currentItem, ___lastItem, ___currentRemove);

        [HarmonyPrefix, HarmonyPriority(Priority.Last)]
        private static void PrepareSource() => ContainerTargetDrop.PrepareSource();

        private static void Finalizer(ContainerTargetDrop.Frame __state) => ContainerTargetDrop.End(__state);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.MayHaveValidInventorySlot), new[] { typeof(GameItem) })]
    internal static class ContainerTargetAdmissionPatch
    {
        private static bool Prepare() => ContainerTargetDrop.Ready;

        private static void Postfix(GameItem __instance, GameItem __0, ref bool __result)
        {
            ContainerTargetDrop.Frame frame = ContainerTargetDrop.Match(__0, __instance);
            if (frame == null)
                return;
            if (frame.GroupMember)
            {
                // The initial accepted selection stays at source even after its last
                // available step. The group's target branch asks the live questions.
                __result = false;
                return;
            }
            try
            {
                frame.Asking = true;
                if (__0.MayTarget(__instance) && __0.CanTarget(__instance)
                    && ContainerTargetDrop.KeepAtSource(frame, __0, __instance))
                    __result = false;
            }
            catch (Exception)
            {
                // Leave insertion unchanged. The game's target stage asks again and
                // raises a foreign error in its usual place, with its original identity.
            }
            finally
            {
                frame.Asking = false;
            }
        }
    }
}
