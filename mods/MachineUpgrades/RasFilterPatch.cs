using System;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace MachineUpgrades
{
    [HarmonyPatch]
    internal static class RasFilterPatch
    {
        private const string RunName = "RunFilter";
        private const string WearName = nameof(DurabilityHelper.ChangeDurability);
        private static readonly Lazy<(MethodInfo Filter, MethodInfo Wear)> Targets = new(Resolve);
        internal static bool Available => Targets.Value.Filter != null;
        internal static Func<int> Today = StoreStation.GetDayCounter;
        [ThreadStatic] private static Run current;

        internal static int DailyLimit(Track track, int level) => 175 - track.BonusAt(level);

        private static (MethodInfo, MethodInfo) Resolve()
        {
            try
            {
                MethodInfo filter = AccessTools.DeclaredMethod(typeof(AquacultureHelper), RunName,
                    new[] { typeof(GameItem), typeof(GameItem) });
                MethodInfo wear = AccessTools.DeclaredMethod(typeof(DurabilityHelper), WearName,
                    new[] { typeof(GameItem), typeof(int) });
                if (Fits(filter, wear))
                    return (filter, wear);
                Storage.Fault("RAS filter shape", ReportNotes.Mismatch(
                    "AquacultureHelper.RunFilter / DurabilityHelper.ChangeDurability"));
            }
            catch (Exception error) { Storage.Fault("RAS filter shape", error); }
            return default;
        }

        internal static bool Fits(MethodInfo filter, MethodInfo wear) =>
            MemberShape.Method(filter, typeof(void), true, false, typeof(GameItem), typeof(GameItem))
            && filter.DeclaringType == typeof(AquacultureHelper) && filter.Name == RunName && filter.IsPrivate
            && !filter.IsGenericMethod
            && MemberShape.DeclaredMethod(wear, typeof(DurabilityHelper), WearName,
                true, typeof(void), typeof(GameItem), typeof(int)) && !wear.IsGenericMethod;

        private static bool Prepare() => Available;
        private static MethodBase TargetMethod() => Targets.Value.Filter;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(GameItem __0, GameItem __1, out Run __state)
        {
            __state = current;
            current = null;
            if (!MachineUpgradesMod.Running)
                return;
            try
            { current = Start(__0, __1); }
            catch (Exception error) { Storage.Fault("reading RAS filter wear", error); }
        }

        private static Run Start(GameItem tank, GameItem filter)
        {
            if (tank == null || filter?.parentInventory is not GameSlotInventory slot
                || slot.childItem != filter || !slot.IsTag(MachineRAS.RAS_FILTER_SLOT_TAG))
                return null;
            GameItem machine = slot.GetParentItem();
            int id = filter.uniqueId;
            if (machine?.identifier != Upgrades.Ras || id == 0 || tank != MachineRAS.GetWaterSlot(machine)?.childItem)
                return null;
            Track track = Upgrades.FindTrack(machine, Effect.FilterWear);
            int level = Upgrades.Level(machine, track);
            if (level == 0)
                return null;
            int durability = DurabilityHelper.GetRealDurability(filter);
            if (durability <= 0)
                return null;
            bool keepWorking = level >= track.Max && filter.identifier == "water_filter_adv";
            return new Run(machine, slot, filter, Today(), id, durability, DailyLimit(track, level), keepWorking);
        }

        [HarmonyPriority(Priority.Last)]
        private static void Finalizer(Run __state)
        {
            Run done = current;
            current = __state;
            if (done == null)
                return;
            try
            {
                int loss = done.LossAt(DurabilityHelper.GetRealDurability(done.Filter));
                if (loss > 0)
                    RasFilterWear.Record(done.Machine, done.Day, done.Id, loss);
            }
            catch (Exception error) { Storage.FaultWithStack("recording RAS filter wear", error); }
        }

        private sealed class Run
        {
            internal readonly GameItem Machine, Filter;
            internal readonly GameSlotInventory Slot;
            internal readonly int Day, Id, Remaining;
            internal readonly bool KeepWorking;
            private readonly int before;
            internal bool Adjusted, Faulted;

            internal Run(GameItem machine, GameSlotInventory slot, GameItem filter, int day, int id, int before,
                int limit, bool keepWorking)
            {
                Machine = machine;
                Slot = slot;
                Filter = filter;
                Day = day;
                Id = id;
                this.before = before;
                Remaining = limit - RasFilterWear.Spent(machine, day, id);
                KeepWorking = keepWorking;
            }

            internal int LossAt(int durability) => Math.Max(0, before - Math.Max(0, durability));
        }

        [HarmonyPatch]
        internal static class Wear
        {
            private static bool Prepare() => Available;
            private static MethodBase TargetMethod() => Targets.Value.Wear;

            private static void Prefix(GameItem __0, ref int __1)
            {
                Run run = current;
                if (__1 >= 0 || run == null || run.Faulted || run.Filter != __0)
                    return;
                try
                {
                    if (run.Slot != __0.parentInventory || run.Slot.childItem != __0)
                        return;
                    // The game's contaminant loop stops at zero durability. Limit each debit
                    // before it runs so a filter can keep working after reaching the daily cap.
                    int durability = DurabilityHelper.GetRealDurability(__0);
                    int allowance = run.Remaining - run.LossAt(durability);
                    if (run.KeepWorking)
                        allowance = Math.Min(allowance, durability - 1);
                    int allowed = Math.Max(__1, -Math.Max(0, allowance));
                    if (allowed != __1)
                    {
                        run.Adjusted = true;
                        __1 = allowed;
                    }
                }
                catch (Exception error)
                {
                    run.Faulted = true;
                    if (run.Adjusted)
                        Storage.FaultWithStack("limiting RAS filter wear after an adjustment", error);
                    else
                        Storage.Fault("limiting RAS filter wear", error);
                }
            }
        }
    }
}
