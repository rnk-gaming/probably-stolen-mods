using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private Equipment Equipment()
        {
            var equipment = new Equipment { Level = Record.State?.Level ?? 1 };
            var state = Record.State;
            if (state == null)
                return equipment;
            var port = Archive.Ports["prefilter"];
            if (!Archive.Failed.Contains("prefilter"))
                equipment.Prefilter = GameAccess.Prefilter(port.Read(), prefilterCarry);
            for (int i = 1; i <= Rules.FilterSlots(equipment.Level); i++)
            {
                string key = "filter_" + i;
                filterCarries.TryGetValue(key, out decimal carry);
                equipment.Filters.Add(Archive.Ports.TryGetValue(key, out var next) && !Archive.Failed.Contains(key)
                    ? GameAccess.Mechanical(next.Read(), carry) : null);
            }
            equipment.UV = Archive.Ports.TryGetValue("uv", out var uv) && !Archive.Failed.Contains("uv")
                && uv.Read()?.identifier == "uv_filter";
            foreach (string key in new[] { "sludge", "mineral" })
                if (state.Tanks.TryGetValue(key, out var contents))
                    equipment.Tanks[key] = new Dictionary<string, long>(contents, StringComparer.Ordinal);
            return equipment;
        }

        internal void Treat(GameItem source, Dictionary<string, long> before)
        {
            if (!Ready || mutating)
                return;
            mutating = true;
            Dictionary<string, long> after = null;
            var wear = new List<WearSnapshot>();
            bool wrote = false;
            try
            {
                after = GameAccess.Liquids(source);
                var added = LiquidDelta(before, after);
                var plan = Rules.Treat(added, Equipment());
                if (!plan.Valid)
                    throw new InvalidOperationException("Rejected treatment plan: " + plan.Fault);
                if (plan.WaterMade == 0 && plan.PrefilterWear == 0 && plan.FilterWear.Count == 0)
                    return;
                var result = CompleteFill(before, after, plan);
                CollectWear(wear, "prefilter", plan.PrefilterUnits);
                foreach (var change in plan.FilterUnits)
                    CollectWear(wear, "filter_" + (change.Key + 1), change.Value);
                if (!Ready || !ReferenceEquals(FaucetRuntime.Current, this))
                    return;
                wrote = true;
                GameAccess.SetLiquids(source, result);
                foreach (var change in wear)
                    GameAccess.Wear(change.Item, -change.Units);
                GameAccess.RefreshLiquid(source);
                PublishTreatment(plan);
                FaucetRuntime.Guard("finishing faucet filters", () => FinishFilters(wear));
            }
            catch (Exception error)
            {
                if (wrote && after != null)
                    RestoreUntreated(source, after, wear);
                FaucetMod.Fault("treating tap water", error);
            }
            finally
            {
                mutating = false;
                Refresh();
            }
        }

        private void PublishTreatment(Treatment plan)
        {
            // Publish tank credit and carry only after the last game callback succeeds.
            foreach (string key in new[] { "sludge", "mineral" })
                Record.State.Tanks[key] = new Dictionary<string, long>(plan.Tanks[key], StringComparer.Ordinal);
            prefilterCarry = plan.PrefilterCarry;
            foreach (var change in plan.FilterCarry)
                filterCarries["filter_" + (change.Key + 1)] = change.Value;
        }

        private static Dictionary<string, long> CompleteFill(
            Dictionary<string, long> before, Dictionary<string, long> after, Treatment plan)
        {
            var result = new Dictionary<string, long>(after, StringComparer.Ordinal);
            foreach (var part in plan.Output)
                result[part.Key] = checked(Rules.Amount(before, part.Key) + part.Value);
            if (Rules.Total(result) != Rules.Total(after) || result.Any(p => p.Value < 0 || p.Value > int.MaxValue))
                throw new InvalidOperationException("Invalid complete container write set.");
            return result;
        }

        private sealed class WearSnapshot
        {
            internal GameItem Item;
            internal string Key;
            internal int Before, Units;
        }

        private void CollectWear(List<WearSnapshot> changes, string key, long units)
        {
            if (units <= 0)
                return;
            var item = Archive.Ports[key].Read();
            if (!GameAccess.SafeDurability(item))
                throw new InvalidOperationException("A working filter no longer has usable durability.");
            changes.Add(new WearSnapshot
            { Key = key, Item = item, Before = GameAccess.Read(item, "DURABILITY_TAG"), Units = checked((int)units) });
        }

        private void RestoreUntreated(GameItem source, Dictionary<string, long> after, List<WearSnapshot> wear)
        {
            try
            {
                GameAccess.SetLiquids(source, after);
                foreach (var change in wear)
                    GameAccess.Wear(change.Item, change.Before - GameAccess.Read(change.Item, "DURABILITY_TAG"));
                GameAccess.RefreshLiquid(source);
            }
            catch (Exception error)
            {
                Broken = true;
                FaucetMod.Fault("restoring untreated tap water", error);
            }
        }

        internal static Dictionary<string, long> LiquidDelta(
            Dictionary<string, long> before, Dictionary<string, long> after)
        {
            var result = new Dictionary<string, long>(StringComparer.Ordinal);
            Rules.Total(before);
            Rules.Total(after);
            foreach (string key in before.Keys.Union(after.Keys, StringComparer.Ordinal))
            {
                long difference = checked(Rules.Amount(after, key) - Rules.Amount(before, key));
                if (difference < 0)
                    throw new InvalidOperationException("The fill removed existing liquid; leaving it untreated.");
                result[key] = difference;
            }
            return result;
        }

        internal void Fill()
        {
            if (!Ready || mutating)
                return;
            var source = Archive.Ports["container"].Read();
            if (source == null)
                return;
            // Use the drop path and recheck gates after item behaviours, rather than calling AddWater directly.
            if (source.MayTarget(Faucet) && source.CanTarget(Faucet))
            {
                ItemBehaviourManager.current.Target(source, Faucet);
                if (Ready && ReferenceEquals(source, Archive.Ports["container"].Read())
                    && source.MayTarget(Faucet) && source.CanTarget(Faucet))
                    source.Target(Faucet);
            }
            Refresh();
        }

        private Dictionary<string, long> Sludge() => TankContents("sludge");
        private Dictionary<string, long> TankContents(string tank) => Record.State.Tanks.TryGetValue(tank, out var held)
            ? held : new Dictionary<string, long>(StringComparer.Ordinal);

        internal void Drain()
        {
            DrainTank("sludge");
        }

        internal void DrainTank(string tank)
        {
            if (!TanksAvailable || mutating || tank != "sludge" && tank != "mineral")
                return;
            var plan = TankRules.ToDrain(TankContents(tank));
            Record.State.Tanks[tank] = plan.Remaining;
            // Explicit drainage repairs rejected liquid values; an ordinary save cannot make that decision.
            string prefix = "liquid." + RecordText.Escape(tank) + ".";
            foreach (var key in Record.State.OpaqueFields.Keys.Where(k =>
                k.StartsWith(prefix, StringComparison.Ordinal) || k == "tank." + RecordText.Escape(tank)).ToArray())
                Record.State.RepairField(key);
            Refresh();
        }

        private void ToContainer()
        {
            TransferTank("sludge");
        }

        internal void TransferTank(string tank)
        {
            if (!TanksAvailable || mutating || tank != "sludge" && tank != "mineral")
                return;
            var target = Archive.Ports[tank + "_container"].Read();
            if (target == null)
                return;
            var old = GameAccess.Liquids(target);
            var plan = TankRules.ToContainer(tank, TankContents(tank), GameAccess.Describe(target));
            if (Rules.Total(plan.Moved) == 0)
                return;
            var next = new Dictionary<string, long>(old, StringComparer.Ordinal);
            foreach (var part in plan.Moved)
                next[part.Key] = checked(Rules.Amount(next, part.Key) + part.Value);
            if (Rules.Total(next) > GameAccess.Read(target, "LIQUID_CONTAINER_CAPACITY")
                || next.Any(p => p.Value > int.MaxValue))
                throw new InvalidOperationException("Waste transfer exceeds container capacity.");
            if (!TanksAvailable || !ReferenceEquals(FaucetRuntime.Current, this))
                return;
            mutating = true;
            try
            {
                WriteWasteTransfer(target, next, old);
                Record.State.Tanks[tank] = plan.Remaining;
            }
            finally
            {
                mutating = false;
                Refresh();
            }
        }

        private void WriteWasteTransfer(
            GameItem target, Dictionary<string, long> next, Dictionary<string, long> old)
        {
            try
            {
                GameAccess.SetContents(target, next);
            }
            catch
            {
                try
                {
                    GameAccess.SetContents(target, old);
                }
                catch (Exception error)
                {
                    Broken = true;
                    FaucetMod.Fault("restoring waste transfer", error);
                }
                throw;
            }
        }

        internal void Night()
        {
            if (!TanksAvailable || mutating)
                return;
            RenewSlots();
            var sludge = Sludge();
            if (TankRules.Full(Rules.Total(sludge), Rules.Litre))
                Record.State.Tanks["sludge"] = TankRules.ToDrain(sludge).Remaining;
            Refresh();
        }
    }
}
