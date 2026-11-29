using System;
using System.Collections.Generic;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetState
    {
        internal const int FormatVersion = 2;
        internal int Level = 1;
        internal readonly Dictionary<string, int> Materials = new Dictionary<string, int>(StringComparer.Ordinal);
        internal readonly Dictionary<string, RecordSlot> Slots =
            new Dictionary<string, RecordSlot>(StringComparer.Ordinal);
        internal readonly Dictionary<string, Dictionary<string, long>> Tanks =
            new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
        internal readonly Dictionary<string, int> TankSteps = new Dictionary<string, int>(StringComparer.Ordinal);
        internal readonly Dictionary<string, bool> PumpMayDrain = new Dictionary<string, bool>(StringComparer.Ordinal);
        // Supply carries prepay a fractional microlitre; slot carries owe fractional durability units.
        internal readonly Dictionary<string, decimal> SupplyCarry =
            new Dictionary<string, decimal>(StringComparer.Ordinal);
        internal readonly Dictionary<string, string> OpaqueFields =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> quarantineBaselines =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
        internal bool HasInvalidEntries => OpaqueFields.Count > 0;
        internal bool Fetch, Pump, PumpBought, DehydratorBought, DehydratorOn;
        internal long DehydratorProgress;

        internal static SaveRecord<FaucetState> Record(Action<string, Exception> report) =>
            new SaveRecord<FaucetState>(FaucetMod.Id, FormatVersion, () => new FaucetState(),
                (text, version) =>
                {
                    var state = Decode(text, version);
                    state.ReportInvalid(report);
                    return state;
                },
                state =>
                {
                    string text = Encode(state);
                    state.ReportInvalid(report);
                    return text;
                }, report);

        // An explicit replacement may equal the safe fallback. Saving alone never chooses to discard a value.
        internal bool RepairField(string key)
        {
            if (!OpaqueFields.ContainsKey(key))
                return true;
            var checkedState = Decode(RecordText.Pack(Fields(this)));
            if (checkedState.OpaqueFields.ContainsKey(key))
                return false;
            OpaqueFields.Remove(key);
            quarantineBaselines.Remove(key);
            reported.Remove(key);
            return true;
        }

        private void ReportInvalid(Action<string, Exception> report)
        {
            foreach (var field in OpaqueFields)
                if (reported.Add(field.Key))
                    Report(report, "preserving invalid faucet field",
                        new FormatException("A saved value is blocked; other entries remain saveable."));
        }

        private static void Report(Action<string, Exception> report, string where, Exception error)
        {
            try
            {
                report?.Invoke(where, error);
            }
            catch (Exception) { }
        }

        internal void ProbeSlots(Func<string, bool> decode, Action<string, Exception> report)
        {
            foreach (var pair in new List<KeyValuePair<string, RecordSlot>>(Slots))
                if (pair.Value != null && Slots.TryGetValue(pair.Key, out var current)
                    && ReferenceEquals(current, pair.Value))
                    pair.Value.Probe(decode, (where, error) => report?.Invoke(pair.Key, error));
        }

        // Placement acknowledges success only after ownership has transferred.
        internal int TakeEverythingOut(Func<string, string, bool> place, Action<string, Exception> report)
        {
            int count = 0;
            foreach (var pair in new List<KeyValuePair<string, RecordSlot>>(Slots))
            {
                string key = pair.Key;
                var slot = pair.Value;
                if (slot == null || !slot.Probed || slot.Blocked || !Slots.TryGetValue(key, out var current)
                    || !ReferenceEquals(current, slot))
                    continue;
                string encoded = slot.Encoded;
                try
                {
                    if (place(key, encoded) && Slots.TryGetValue(key, out current)
                        && ReferenceEquals(current, slot) && slot.Encoded == encoded)
                    {
                        Slots.Remove(key);
                        count++;
                    }
                }
                catch (Exception error)
                {
                    Report(report, key, error);
                }
            }
            return count;
        }
    }
}
