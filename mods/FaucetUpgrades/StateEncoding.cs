using System;
using System.Collections.Generic;
using System.Globalization;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetState
    {
        private static string Number(long n) => n.ToString(CultureInfo.InvariantCulture);
        private static string Key(string value) => RecordText.Escape(value);

        private static Dictionary<string, string> Fields(FaucetState state)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["level"] = Number(state.Level),
                ["fetch"] = state.Fetch ? "1" : "0",
                ["pump"] = state.Pump ? "1" : "0",
                ["pump_bought"] = state.PumpBought ? "1" : "0",
                ["dehydrator_bought"] = state.DehydratorBought ? "1" : "0",
                ["dehydrator_on"] = state.DehydratorOn ? "1" : "0",
                ["dehydrator_progress"] = Number(state.DehydratorProgress)
            };
            foreach (var entry in state.Materials)
                fields.Add("material." + Key(entry.Key), Number(entry.Value));
            foreach (var entry in state.Slots)
            {
                fields.Add("slot." + Key(entry.Key), entry.Value?.Encoded);
                if (entry.Value?.Encoded != null)
                    fields.Add("wear." + Key(entry.Key), entry.Value.WearCarry.ToString(CultureInfo.InvariantCulture));
            }
            foreach (var tank in state.Tanks)
            {
                fields.Add("tank." + Key(tank.Key), tank.Value == null ? null : "");
                if (tank.Value != null)
                    foreach (var liquid in tank.Value)
                        fields.Add("liquid." + Key(tank.Key) + "." + Key(liquid.Key), Number(liquid.Value));
            }
            foreach (var entry in state.TankSteps)
                fields.Add("size." + Key(entry.Key), Number(entry.Value));
            foreach (var entry in state.PumpMayDrain)
                fields.Add("drain." + Key(entry.Key), entry.Value ? "1" : "0");
            foreach (var entry in state.SupplyCarry)
                fields.Add("supply_carry." + Key(entry.Key), entry.Value.ToString(CultureInfo.InvariantCulture));
            return fields;
        }

        internal static string Encode(FaucetState state)
        {
            var fields = Fields(state);
            foreach (var key in new List<string>(state.OpaqueFields.Keys))
                if (state.quarantineBaselines.TryGetValue(key, out var baseline)
                    && fields.TryGetValue(key, out var replacement) && replacement != baseline)
                    state.RepairField(key);
            // Untouched quarantined values, including unsupported levels, always win over defaults.
            foreach (var entry in state.OpaqueFields)
                fields[entry.Key] = entry.Value;
            string result = RecordText.Pack(fields);
            var checkedState = Decode(result);
            foreach (var entry in checkedState.OpaqueFields)
            {
                if (!state.OpaqueFields.ContainsKey(entry.Key))
                    state.quarantineBaselines[entry.Key] = Fields(state).TryGetValue(entry.Key, out var baseline)
                        ? baseline : null;
                state.OpaqueFields[entry.Key] = entry.Value;
            }
            return result;
        }
    }
}
