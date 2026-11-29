using System;
using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        private bool refreshing;
        private Lamp currentLamp;
        internal string StatusTooltip { get; private set; } = "";
        internal string Summary { get; private set; } = "";
        internal string Warning { get; private set; } = "";
        internal string[] FullStatus { get; private set; } = Array.Empty<string>();
        internal string[] FaucetTooltipLines { get; private set; } = Array.Empty<string>();

        internal void Refresh()
        {
            if (refreshing || status == null)
                return;
            refreshing = true;
            int level = Record.State?.Level ?? 1;
            bool enabled = true;
            try
            {
                enabled = FaucetRuntime.Setting();
                currentLamp = enabled ? Lamp.Red : Lamp.Off;
                FaucetRuntime.Tooltip(Faucet);
                SyncFetch();
                UpdateStatus(level);
                RefreshControls();
            }
            catch (Exception error)
            {
                currentLamp = enabled ? Lamp.Red : Lamp.Off;
                FaucetMod.Fault("faucet status", error);
            }
            finally
            {
                FaucetRuntime.Guard("refreshing faucet pictures", () => pictures.Refresh(level, currentLamp,
                    FaucetMod.ShowAddons?.Value != false));
                refreshing = false;
            }
        }

        private void RefreshControls()
        {
            status.SetText(Summary);
            warning?.SetText(Warning);
            warningPanel?.SetHidden(Warning.Length == 0);
            warning?.SetColor(FaucetPictures.Tint(currentLamp));
            fill.SetDisabled(!Ready || Archive.Ports["container"].Read() == null);
            toDrain.SetDisabled(!TanksAvailable || Rules.Total(SludgeSafe()) == 0 && !QuarantinedSludge());
            toContainer.SetDisabled(!TanksAvailable
                || !TankRules.Accepts("sludge", GameAccess.Describe(Archive.Ports["sludge_container"].Read()))
                || Rules.Total(SludgeSafe()) == 0);
            RefreshStagePanels();
        }

        private void AddTreatmentStatus(List<string> lines)
        {
            var equipment = Equipment();
            var attention = Attention(equipment, lines);
            Lamp colour = Status.Colour(FaucetRuntime.Setting(), attention);
            currentLamp = colour;
            lines.Add(TextTable.Get(colour == Lamp.Off ? TextKeys.LampOff : colour == Lamp.Red
                ? TextKeys.LampRed : colour == Lamp.Amber ? TextKeys.LampAmber : TextKeys.LampGreen));
            AddFilterStatus(lines, equipment);
            var filter = equipment.Prefilter;
            lines.Add(filter == null ? TextTable.Get(TextKeys.StatusNoPrefilter) : filter.Durability == 0
                ? TextTable.Get(TextKeys.StatusFilterSpent, GameAccess.DisplayName(Archive.Ports["prefilter"].Read()))
                : TextTable.Get(TextKeys.StatusPrefilterWear, filter.Durability, filter.Maximum));
            int purity = FaucetWaterPatch.Today();
            var sample = TapSample(purity);
            var prediction = Rules.Treat(sample, equipment);
            if (prediction.Valid)
            {
                Summary = TextTable.Get(TextKeys.StatusLevel, equipment.Level, WaterFeatureHelper.GetWaterDisplayName(
                    (int)(Rules.Amount(prediction.Output, "water") * 10000 / Rules.Litre)));
                lines.Add(TextTable.Get(TextKeys.StatusOut, WaterFeatureHelper.GetWaterDisplayName(
                    (int)(Rules.Amount(prediction.Output, "water") * 10000 / Rules.Litre))));
            }
            if (prediction.Valid && Archive.Ports.TryGetValue("scanner", out var scanner)
                && scanner.Read()?.identifier == "aquascan")
                AddScan(lines, sample, prediction.Output);
            tank?.SetText(TextTable.Get(TextKeys.TankVolume, Rules.Total(Sludge()) / 1000m, 1000));
        }

        private Dictionary<string, long> SludgeSafe() =>
            Record.State == null ? new Dictionary<string, long>() : Sludge();

        internal string QuarantineMessage()
        {
            var fields = Record.State.OpaqueFields.Keys.OrderBy(key => key, StringComparer.Ordinal).ToList();
            if (Record.State.Level > Levels.HighestBuilt && !fields.Contains("level"))
                fields.Add("level");
            return TextTable.Get(TextKeys.MessageStateQuarantined, string.Join(", ", fields.Select(QuarantinedField)));
        }

        private static string QuarantinedField(string key)
        {
            var parts = key.Split('.');
            if (parts.Length == 1)
                return key;
            try
            {
                var names = parts.Skip(1).Select(RecordText.Unescape).ToArray();
                string name = parts[0] == "slot" || parts[0] == "wear" ? SlotName(names[0]) : string.Join(" / ", names);
                return TextTable.Get(TextKeys.QuarantinedField, key, name);
            }
            catch (FormatException)
            {
                return key;
            }
        }

        private bool QuarantinedSludge() => QuarantinedTank("sludge");
        private bool QuarantinedTank(string tank) => Record.State != null && Record.State.OpaqueFields.Keys.Any(k =>
            k == "tank." + RecordText.Escape(tank)
            || k.StartsWith("liquid." + RecordText.Escape(tank) + ".", StringComparison.Ordinal));

        private static string SlotName(string key)
        {
            foreach (var slot in SlotLayout.All)
                if (slot.Key == key)
                    return TextTable.Get(slot.Name);
            return TextTable.Get(TextKeys.SlotUnknown, key);
        }
    }
}
