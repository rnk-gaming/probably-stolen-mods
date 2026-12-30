using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LocalMods
{
    // Each mod links its own observer. The frame records one actual release, never a hover.
    internal static partial class DropEnding
    {
        internal sealed class Attempt
        {
            internal GameItem Source;
            internal GameInventory Home;
            internal int Units, PackedUnits;
            internal bool Used;
        }

        internal sealed class Drop
        {
            internal Drop Previous;
            internal GameItem Target;
            internal GameInventory Inventory;
            internal int TargetUnits, Offered;
            internal long Faults;
            internal List<Attempt> Attempts;
        }

        [ThreadStatic] private static Drop current;
        internal static Func<GameItem> GroupTarget = () => RenderHandler.RaycastElement<GameItem>(Input.mousePosition);
        internal static Func<GameInventory> GroupInventory =
            () => RenderHandler.RaycastFindParentElement<GameInventory>(Input.mousePosition);
        private static readonly FieldInfo lastInventory =
            AccessTools.DeclaredField(typeof(ItemMouseDragHandler), "lastInventory");

        internal enum Room { Refused, Full, Available }

        internal static Room HasRoom(GameInventory inventory, GameItem item)
        {
            if (!inventory.MayHaveValidInventorySlot(item))
                return Room.Refused;
            return inventory.TryFindOneValidInventorySlot(item)?.numTransfer > 0 ? Room.Available : Room.Full;
        }

        internal static MethodInfo SingleMethod() => AccessTools.DeclaredMethod(typeof(ItemMouseDragHandler),
            "EndDrag", new[] { typeof(bool) });

        internal static MethodInfo GroupMethod() => AccessTools.DeclaredMethod(typeof(ItemMultiSelectHandler),
            "EndGroupDrag", Type.EmptyTypes);

        internal static bool SingleFits()
        {
            return PrivateMethod(SingleMethod(), typeof(bool))
                && PrivateField(AccessTools.DeclaredField(typeof(ItemMouseDragHandler), "currentItem"),
                    typeof(GameItemElement))
                && PrivateField(AccessTools.DeclaredField(typeof(ItemMouseDragHandler), "lastItem"), typeof(GameItem))
                && PrivateField(AccessTools.DeclaredField(typeof(ItemMouseDragHandler), "currentRemove"), typeof(int))
                && (!Sections || PrivateField(lastInventory, typeof(GameInventory)));
        }

        internal static bool GroupFits() => PrivateMethod(GroupMethod())
            && PrivateField(AccessTools.DeclaredField(typeof(ItemMultiSelectHandler), "selectedItems"),
                typeof(List<GameItemElement>), true);

        private static bool PrivateMethod(MethodInfo method, params Type[] parameters) => method != null
            && method.IsPrivate && !method.IsGenericMethod && method.ReturnType == typeof(void)
            && !method.IsStatic && MemberShape.Parameters(method, parameters);

        private static bool PrivateField(FieldInfo field, Type type, bool readOnly = false) =>
            field != null && field.IsPrivate && !field.IsStatic && field.FieldType == type
            && field.IsInitOnly == readOnly;

        internal static bool PrepareSingle() => Prepare(SingleFits, "ItemMouseDragHandler.EndDrag");
        internal static bool PrepareGroup() => Prepare(GroupFits, "ItemMultiSelectHandler.EndGroupDrag");

        internal static bool Prepare(Func<bool> fits, string target)
        {
            try
            {
                if (fits())
                    return true;
                const string reason = "The game's drop handler shape differs.";
                ReportNotes.Refused(target + ": " + reason);
                throw new InvalidOperationException(reason);
            }
            catch (Exception error)
            {
                ReportFault(error);
                return false;
            }
        }

        internal static Drop Begin(bool cancelled, GameItem source, GameItem target, int amount,
            object handler = null)
        {
            var drop = Open();
            try
            {
                if (cancelled || source == null || ReferenceEquals(source, target) || amount <= 0)
                    return drop;
                GameInventory inventory = Sections && handler != null
                    ? (GameInventory)lastInventory.GetValue(handler) : null;
                if (Capture(drop, target, inventory))
                {
                    drop.Offered = amount;
                    Add(drop, source);
                }
            }
            catch (Exception error) { CaptureFault(drop, error); }
            return drop;
        }

        internal static Drop BeginGroup(List<GameItemElement> sources, Func<GameItem> findTarget = null)
        {
            var drop = Open();
            try
            {
                if (!Enabled() || sources == null || sources.Count == 0)
                    return drop;
                var target = (findTarget ?? GroupTarget)();
                if (target != null && sources.Exists(source => ReferenceEquals(source, target)))
                    return drop;
                if (Capture(drop, target, Sections ? GroupInventory() : null))
                {
                    drop.Offered = int.MaxValue;
                    foreach (var source in sources)
                        if (source != null)
                            Add(drop, source);
                }
            }
            catch (Exception error) { CaptureFault(drop, error); }
            return drop;
        }

        private static Drop Open()
        {
            var drop = new Drop { Previous = current };
            current = drop;
            return drop;
        }

        private static bool Capture(Drop drop, GameItem target, GameInventory inventory)
        {
            if (!Enabled() || (target == null && inventory == null))
                return false;
            drop.Target = target;
            drop.TargetUnits = target?.unitCount ?? 0;
            drop.Inventory = Sections ? inventory ?? target?.parentInventory : null;
            drop.Faults = FaultCount();
            return true;
        }

        private static void Add(Drop drop, GameItem source)
        {
            if (string.IsNullOrEmpty(source.identifier))
                return;
            drop.Attempts ??= new List<Attempt>();
            drop.Attempts.Add(new Attempt
            {
                Source = source, Home = source.parentInventory, Units = source.unitCount,
                PackedUnits = PackedUnits(source)
            });
        }

        internal static void Used(GameItem source, GameItem target)
        {
            var drop = current;
            if (drop != null && ReferenceEquals(drop.Target, target))
                MarkUsed(drop, source);
        }

        internal static void UsedInventory(GameItem source, GameInventory inventory)
        {
            var drop = current;
            if (drop != null && ReferenceEquals(drop.Inventory, inventory))
                MarkUsed(drop, source);
        }

        private static void MarkUsed(Drop drop, GameItem source)
        {
            if (drop.Attempts == null)
                return;
            var attempt = drop.Attempts.Find(entry => ReferenceEquals(entry.Source, source));
            if (attempt == null && drop.Attempts.Count == 1
                && drop.Attempts[0].Source.identifier == source?.identifier)
                attempt = drop.Attempts[0];
            if (attempt != null)
                attempt.Used = true;
        }

        internal static void Report(Drop drop)
        {
            try
            {
                if (drop?.Attempts == null || !Enabled() || FaultCount() != drop.Faults)
                    return;
                foreach (var attempt in drop.Attempts)
                {
                    GameItem source = attempt.Source;
                    if (attempt.Used || source.unitCount != attempt.Units || source.parentInventory != attempt.Home
                        || attempt.PackedUnits != PackedUnits(source))
                        continue;
                    if (drop.Target != null && drop.Target.unitCount != drop.TargetUnits)
                        continue;
                    ReportAttempt(source, drop);
                }
            }
            catch (Exception error) { ReportFault(error); }
        }

        internal static void End(Drop drop)
        {
            if (drop != null)
                current = drop.Previous;
        }

        private static void CaptureFault(Drop drop, Exception error)
        {
            drop.Attempts = null;
            ReportFault(error);
        }

        private static void ReportFault(Exception error)
        {
            DropRefusals.ReportFault(LogName, Log, error, LogFault, DropRefusals.Closed);
        }

        private static void ReportUpgrade(GameItem source, GameItem target, Func<GameItem, GameItem, string> reasons,
            Func<GameItem, GameItem, bool> otherAllows)
        {
            if (target != null)
                DropRefusals.Report(source, target, (item, on) =>
                {
                    string reason = reasons(item, on);
                    return !string.IsNullOrEmpty(reason) && !otherAllows(item, on) ? reason : null;
                }, null, "used for an upgrade", LogName, Log, LogFault);
        }
    }
}
