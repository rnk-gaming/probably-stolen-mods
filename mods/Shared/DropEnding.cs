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
        internal sealed partial class Attempt
        {
            internal GameItem Source;
            internal GameInventory Home;
            internal int Units, PackedUnits;
            internal bool Used;
            internal bool KeepAtSource { get; set; }
            internal bool Paused;
            internal bool Progress { get; set; }
            internal int ObservedUnits, BeforeUse, Held;
        }

        internal sealed partial class Drop
        {
            internal Drop Previous;
            internal GameItem Target;
            internal GameInventory Inventory;
            internal object Handler;
            internal int TargetUnits, Offered;
            internal long Faults;
            internal List<Attempt> Attempts;
            internal bool Asking;
            internal int TargetQueries { get; set; }
        }

        [ThreadStatic] private static Drop current;
        internal static Drop Active => current;
        internal static Func<GameItem> GroupTarget = () => RenderHandler.RaycastElement<GameItem>(Input.mousePosition);
        internal static Func<GameInventory> GroupInventory =
            () => RenderHandler.RaycastFindParentElement<GameInventory>(Input.mousePosition);
        private static readonly FieldInfo lastInventory =
            AccessTools.DeclaredField(typeof(ItemMouseDragHandler), "lastInventory");
        private static readonly FieldInfo held =
            AccessTools.DeclaredField(typeof(ItemMouseDragHandler), "currentRemove");
        private static readonly Func<GameItem, GameItem, bool> upgradePair = UpgradePair();
        private static readonly (Func<bool> Enabled, Func<GameItem, bool> Spent) repetition = Repetition();
        private static readonly Lazy<bool> upgradeReady = new Lazy<bool>(() => upgradePair != null
            && Prepare(UpgradeMethodsFit, "GameItem upgrade drop methods"));

        static partial void ConfigureUpgradeDrop(ref Func<GameItem, GameItem, bool> pair);
        static partial void ConfigureUpgradeRepeat(ref Func<bool> repeat, ref Func<GameItem, bool> spent);

        private static Func<GameItem, GameItem, bool> UpgradePair()
        {
            Func<GameItem, GameItem, bool> pair = null;
            ConfigureUpgradeDrop(ref pair);
            return pair;
        }

        private static (Func<bool>, Func<GameItem, bool>) Repetition()
        {
            Func<bool> repeat = null;
            Func<GameItem, bool> spent = null;
            ConfigureUpgradeRepeat(ref repeat, ref spent);
            return (repeat, spent);
        }

        internal static bool UpgradeReady => upgradeReady.Value;

        private static bool UpgradeMethodsFit() => FitsItemMethod(nameof(GameItem.MayHaveValidInventorySlot),
            typeof(bool)) && FitsItemMethod(nameof(GameItem.MayTarget), typeof(bool))
            && FitsItemMethod(nameof(GameItem.CanTarget), typeof(bool))
            && FitsItemMethod(nameof(GameItem.Target), typeof(void));

        private static bool FitsItemMethod(string name, Type result) =>
            MemberShape.Method(AccessTools.DeclaredMethod(typeof(GameItem), name, new[] { typeof(GameItem) }),
                result, false, true, typeof(GameItem));

        internal static Attempt Match(GameItem source, GameItem target)
        {
            var drop = current;
            return drop == null || drop.Asking || !ReferenceEquals(drop.Target, target) ? null : Find(drop, source);
        }

        internal static bool TargetAllows(GameItem source, GameItem target) =>
            source.MayTarget(target) && source.CanTarget(target);

        internal static bool KeepAtSource(Drop drop, Attempt attempt)
        {
            if (attempt.Home == null || !ReferenceEquals(attempt.Home, attempt.Source.parentInventory))
                return false;
            drop.Asking = true;
            try { return upgradePair(attempt.Source, drop.Target) && TargetAllows(attempt.Source, drop.Target); }
            catch (Exception)
            {
                // The actual targeting branch asks again and surfaces any foreign query error there.
                return false;
            }
            finally { drop.Asking = false; }
        }

        internal static bool Faulted(Drop drop) => FaultCount() != drop.Faults;

        internal static void StartUpgrade(Attempt attempt)
        {
            var drop = current;
            try
            {
                int offered = drop.Handler == null ? drop.Offered : (int)held.GetValue(drop.Handler);
                int stored = drop.Handler == null ? 0 : drop.Offered - offered;
                int afterStorage = attempt.Units - Math.Max(0, stored);
                // The last target question observes the count before prefixes can present a different one.
                attempt.BeforeUse = attempt.ObservedUnits;
                int usedByBehaviour = Math.Max(0, afterStorage - attempt.BeforeUse);
                attempt.Held = Math.Min(offered - usedByBehaviour, attempt.BeforeUse);
            }
            catch (Exception error) { ReportFault(error); }
        }

        internal static bool Unmoved(Attempt attempt) =>
            ReferenceEquals(attempt.Source.parentInventory, attempt.Home) && Alive(attempt.Source);

        private static bool Alive(GameItem item) =>
            item != null && item.unitCount > 0 && (!(item is GameItemElement element) || !element.IsDestroyed());

        internal static void RepeatUpgrades(bool runOriginal)
        {
            var drop = current;
            if (!runOriginal || drop?.Attempts == null || !Enabled() || Faulted(drop))
                return;
            foreach (var attempt in drop.Attempts)
                if (attempt.Progress && attempt.BeforeUse > 1 && RepeatEnabled())
                    Repeat(drop, attempt);
        }

        private static bool RepeatEnabled()
        {
            try { return repetition.Enabled(); }
            catch (Exception error)
            {
                ReportFault(error);
                return false;
            }
        }

        private static void Repeat(Drop drop, Attempt attempt)
        {
            GameItem source = attempt.Source, target = drop.Target;
            // The longest current track has 200 steps, even when Tinkerer keeps every payment.
            for (int i = 1; i < 256 && attempt.Progress; i++)
            {
                int count = source.unitCount;
                if (Faulted(drop) || count > attempt.BeforeUse || !Unmoved(attempt) || !Alive(target)
                    || repetition.Spent(source))
                    return;
                attempt.Held -= attempt.BeforeUse - count;
                if (attempt.Held <= 0)
                    return;
                attempt.BeforeUse = count;
                attempt.Paused = false;
                if (!TargetAllows(source, target))
                    return;
                ItemBehaviourManager.current?.Target(source, target);
                if (!Unmoved(attempt) || !Alive(target) || source.unitCount != count || !TargetAllows(source, target))
                    return;
                source.Target(target);
            }
        }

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
                && PrivateField(held, typeof(int))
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
                    drop.Handler = handler;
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

        internal static void CaptureClick(GameItem source, GameItem target)
        {
            var drop = current;
            try
            {
                if (drop == null || source.parentInventory == null || source.unitCount <= 0
                    || !Capture(drop, target, null))
                    return;
                drop.Offered = source.unitCount;
                Add(drop, source);
            }
            catch (Exception error) { CaptureFault(drop, error); }
        }

        internal static Drop Open()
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
                ObservedUnits = source.unitCount,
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
            var attempt = Find(drop, source);
            if (attempt == null && drop.Attempts.Count == 1
                && drop.Attempts[0].Source.identifier == source?.identifier)
                attempt = drop.Attempts[0];
            if (attempt != null)
                attempt.Used = true;
        }

        internal static Attempt Find(Drop drop, GameItem source)
        {
            if (drop?.Attempts != null)
                foreach (var attempt in drop.Attempts)
                    if (ReferenceEquals(attempt.Source, source))
                        return attempt;
            return null;
        }

        internal static void Report(Drop drop)
        {
            try
            {
                if (drop?.Attempts == null || !Enabled() || Faulted(drop))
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
