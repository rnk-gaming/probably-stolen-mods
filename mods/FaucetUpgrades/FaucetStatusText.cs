using System.Collections.Generic;
using System.Linq;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetSession
    {
        internal void UpdateStatus(int level)
        {
            Warning = "";
            Summary = TextTable.Get(TextKeys.StatusLevel, level, TextTable.Get(Levels.At(level).NameKey));
            var lines = new List<string> { Summary };
            void Fault(string full, string shortKey)
            {
                lines.Add(full);
                Warn(shortKey);
            }
            if (saveFailed || Record.WriteFailed || Archive.FailedCapture)
                Fault(TextTable.Get(TextKeys.MessageSaveFailed), TextKeys.WarningSave);
            if (!Record.Ready || Record.Frozen)
                Fault(TextTable.Get(TextKeys.MessageStateUnreadable), TextKeys.WarningRecord);
            else if (Broken)
                Fault(TextTable.Get(TextKeys.MessageSessionFault), TextKeys.WarningTreatment);
            else if (Record.State.HasInvalidEntries || Record.State.Level > Levels.HighestBuilt)
                Fault(QuarantineMessage(), TextKeys.WarningHeld);
            else
                AddTreatmentStatus(lines);
            if (Record.State != null)
                foreach (var pair in Record.State.Slots)
                    if (pair.Value == null || !pair.Value.Probed || pair.Value.Blocked)
                        Fault(TextTable.Get(TextKeys.SlotBlocked, SlotName(pair.Key)), TextKeys.WarningSlot);
            if (noRoom && Archive.Ports.Values.Any(p => p.Read() != null))
                Fault(TextTable.Get(TextKeys.MessageStorageFull), TextKeys.WarningStorage);
            FullStatus = lines.ToArray();
            StatusTooltip = string.Join("\n", FullStatus);
            RefreshUpgradeTooltip();
        }

        internal void RefreshUpgradeTooltip()
        {
            FaucetTooltipLines = new[] { TextTable.Get(TextKeys.PanelStatus) }.Concat(FullStatus)
                .Concat(new[] { TextTable.Get(TextKeys.PanelUpgrade) }).Concat(UpgradeLines()).ToArray();
        }

        private void Warn(string key)
        {
            if (Warning.Length == 0)
                Warning = TextTable.Get(key);
        }

        internal static string ShortCause(string key) => key == TextKeys.StatusStageUntreated
            || key == TextKeys.SlotFilterNoEffect ? TextKeys.WarningStage
            : key == TextKeys.StatusFilterNearSpent ? TextKeys.WarningFilter
            : key == TextKeys.StatusMineralBreakthrough ? TextKeys.WarningMinerals
            : key == TextKeys.StatusTankNearFull ? TextKeys.WarningTank : TextKeys.WarningContainer;
    }
}
