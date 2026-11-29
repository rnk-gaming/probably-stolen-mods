using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal Attention Attention(Equipment equipment, List<string> lines)
        {
            Attention causes = FaucetUpgrades.Attention.None;
            void Cause(Attention flag, string key, params object[] args)
            {
                causes |= flag;
                lines.Add(TextTable.Get(key, args));
                Warn(ShortCause(key));
            }
            if (!Rules.Wearing(equipment.Prefilter))
                Cause(FaucetUpgrades.Attention.FiltersSpent, TextKeys.StatusStageUntreated,
                    TextTable.Get(TextKeys.StagePrefilter));
            else if (Status.FilterWarning(equipment.Prefilter.Durability, equipment.Prefilter.Maximum, false)
                && !HasStockSpare("prefilter", equipment.Prefilter.Id))
                Cause(FaucetUpgrades.Attention.FilterLow, TextKeys.StatusFilterNearSpent,
                    TextTable.Get(TextKeys.StagePrefilter));
            if (equipment.Level >= 2)
                FilterAttention(equipment, Cause);
            if (equipment.Level >= 3 && !equipment.UV)
                Cause(FaucetUpgrades.Attention.FiltersSpent, TextKeys.StatusStageUntreated,
                    TextTable.Get(TextKeys.StageUv));
            if (equipment.Level >= 2)
            {
                long minerals = Rules.Total(TankContents("mineral"));
                if (TankRules.Full(minerals, Rules.Litre))
                    Cause(FaucetUpgrades.Attention.Breakthrough, TextKeys.StatusMineralBreakthrough);
                else if (Status.WasteWarning(minerals, Rules.Litre))
                    Cause(FaucetUpgrades.Attention.WasteNearFull, TextKeys.StatusTankNearFull,
                        TextTable.Get(TextKeys.WasteMinerals));
            }
            foreach (var port in Archive.Ports.Values)
                if (SlotPolicy.WasteTank(port.Key) != null && port.Read() != null)
                {
                    var container = GameAccess.Describe(port.Read());
                    if (container != null && TankRules.Full(Rules.Total(container.Contents), container.Capacity))
                        Cause(FaucetUpgrades.Attention.WasteContainerFull, TextKeys.StatusWasteContainerFull,
                            SlotName(port.Key));
                }
            if (Record.State.Slots.Values.Any(s => s == null || s.Blocked || !s.Probed))
                causes |= FaucetUpgrades.Attention.BlockedSlot;
            return causes;
        }

        private void FilterAttention(Equipment equipment, Action<Attention, string, object[]> cause)
        {
            int first = equipment.Filters.FindIndex(Rules.Wearing);
            if (first < 0)
            {
                cause(FaucetUpgrades.Attention.FiltersSpent, TextKeys.StatusStageUntreated,
                    new object[] { TextTable.Get(TextKeys.StageFilters) });
                return;
            }
            Filter working = equipment.Filters[first];
            bool catches = Effective(working);
            if (!catches)
                cause(FaucetUpgrades.Attention.FiltersSpent, TextKeys.SlotFilterNoEffect, Array.Empty<object>());
            bool spare = equipment.Filters.Skip(first + 1).Any(Effective);
            if (Status.FilterWarning(working.Durability, working.Maximum, spare)
                && !HasStockSpare("filter_1", working.Id))
                cause(FaucetUpgrades.Attention.FilterLow, TextKeys.StatusFilterNearSpent,
                    new object[] { TextTable.Get(TextKeys.StageFilters) });
        }

        private void AddFilterStatus(List<string> lines, Equipment equipment)
        {
            lines.Add(TextTable.Get(TextKeys.StatusWearRate, decimal.Round(Rules.Factor(equipment.Level) * 100, 2)));
            for (int i = 0; i < equipment.Filters.Count; i++)
            {
                var filter = equipment.Filters[i];
                string name = TextTable.Get(TextKeys.StatusFilterNumber, i + 1);
                if (filter == null)
                {
                    var held = Archive.Ports.TryGetValue("filter_" + (i + 1), out var port) ? port.Read() : null;
                    lines.Add(held == null ? TextTable.Get(TextKeys.StatusFilterEmpty, name)
                        : TextTable.Get(TextKeys.StatusFilterUnusable, GameAccess.DisplayName(held)));
                }
                else
                {
                    lines.Add(TextTable.Get(TextKeys.StatusFilterWear, name, filter.Durability, filter.Maximum));
                    if (filter.Durability > 0 && !Effective(filter))
                        lines.Add(TextTable.Get(TextKeys.StatusFilterUnusable,
                            GameAccess.DisplayName(Archive.Ports["filter_" + (i + 1)].Read())));
                    if (filter.Durability == 0 && (filter.Id != "water_filter_adv" || FaucetShapes.NightFits()))
                        lines.Add(TextTable.Get(filter.Id == "water_filter_adv" ? TextKeys.StatusFilterRecovering
                            : TextKeys.StatusFilterSpent, name));
                }
            }
            if (equipment.Level >= 3)
                lines.Add(TextTable.Get(equipment.UV ? TextKeys.StatusUvWorking : TextKeys.StatusUvEmpty));
            lines.Add(TextTable.Get(TextKeys.StatusFetch, TextTable.Get(Record.State.Fetch
                ? TextKeys.SwitchOn : TextKeys.SwitchOff)));
            if (FetchUnavailable)
                lines.Add(TextTable.Get(TextKeys.StatusFetchUnavailable));
            // Only a faucet with filter slots has filters that recover overnight.
            if (Record.State.Level >= 2 && !FaucetShapes.NightFits())
                lines.Add(TextTable.Get(TextKeys.StatusRenewUnavailable));
        }

        internal static bool Effective(Filter filter) => new[]
            { "organic_waste", "physical_contaminant", "mineral", "microplastic" }
            .Any(id => Rules.Catches(filter, id));

        private bool HasStockSpare(string slot, string previous)
        {
            if (Record.State?.Fetch != true || FetchUnavailable)
                return false;
            try
            {
                var stock = ShopStock().Where(s => s?.Facts != null && s.Item != null).ToList();
                return Operations.Fetch(stock.Select(s => s.Facts), previous,
                    facts => stock.Any(s => ReferenceEquals(s.Facts, facts) && FetchAccepts(slot, s.Item))) != null;
            }
            catch (Exception error)
            {
                FaucetMod.Fault("reading spare availability", error);
                return false;
            }
        }
    }
}
