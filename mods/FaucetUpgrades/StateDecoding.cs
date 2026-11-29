using System;
using System.Collections.Generic;
using System.Globalization;
using LocalMods;

namespace FaucetUpgrades
{
    internal sealed partial class FaucetState
    {
        private static readonly string[] requiredFields =
        {
            "level", "fetch", "pump", "pump_bought", "dehydrator_bought", "dehydrator_on", "dehydrator_progress"
        };
        private static readonly string[] collectionFields =
        {
            "material", "slot", "tank", "liquid", "size", "drain", "wear", "supply_carry"
        };

        private static long Count(string s)
        {
            if (!long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out long n))
                throw new FormatException("Invalid saved amount.");
            return n;
        }

        private static decimal Fraction(string s)
        {
            if (!decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal n)
                || n < 0 || n >= 1)
                throw new FormatException("Invalid saved carry.");
            return n;
        }

        private static bool Flag(string s) => s == "1" ? true
            : s == "0" ? false : throw new FormatException("Invalid saved switch.");
        private static string Identifier(string text, int version) =>
            version == 1 ? RecordText.LegacyUnescape(text) : RecordText.Unescape(text);

        internal static FaucetState Decode(string text) => Decode(text, FormatVersion);

        internal static FaucetState Decode(string text, int version)
        {
            if (version < 1 || version > FormatVersion)
                throw new FormatException("Unknown faucet record version.");
            var fields = RecordText.Unpack(text, version == 1);
            var state = new FaucetState();
            foreach (string required in requiredFields)
                if (!fields.ContainsKey(required))
                    throw new FormatException("Missing saved field.");
            foreach (var field in fields)
            {
                string[] parts = field.Key.Split(version == 1 ? '/' : '.');
                ValidateKey(field.Key, parts);
                try
                {
                    string id = parts.Length == 1 ? null : Identifier(parts[1], version);
                    if (parts.Length > 1 && string.IsNullOrEmpty(id))
                        throw new FormatException("Empty saved identifier.");
                    if (parts.Length == 1)
                        state.ReadSetting(parts[0], field.Value);
                    else
                        state.ReadCollection(parts, id, field.Value, version);
                }
                catch (Exception error) when (error is FormatException
                    || error is OverflowException || error is ArgumentException)
                {
                    state.OpaqueFields[field.Key] = field.Value;
                }
            }
            if (version >= 2)
                state.ReadWear(fields);
            var defaults = Fields(state);
            foreach (var key in state.OpaqueFields.Keys)
                state.quarantineBaselines[key] = defaults.TryGetValue(key, out var baseline) ? baseline : null;
            return state;
        }

        private static void ValidateKey(string key, string[] parts)
        {
            if (parts.Length != (parts[0] == "liquid" ? 3 : parts.Length == 1 ? 1 : 2))
                throw new FormatException("Invalid saved key.");
            if (parts.Length == 1 && Array.IndexOf(requiredFields, key) < 0
                || parts.Length > 1 && Array.IndexOf(collectionFields, parts[0]) < 0)
                throw new FormatException("Unknown saved field.");
        }

        private void ReadSetting(string name, string value)
        {
            switch (name)
            {
                case "level":
                    int level = checked((int)Count(value));
                    if (level < 1 || level > Levels.Maximum)
                        throw new FormatException("Unknown saved faucet level.");
                    Level = level;
                    break;
                case "fetch":
                    Fetch = Flag(value);
                    break;
                case "pump":
                    Pump = Flag(value);
                    break;
                case "pump_bought":
                    PumpBought = Flag(value);
                    break;
                case "dehydrator_bought":
                    DehydratorBought = Flag(value);
                    break;
                case "dehydrator_on":
                    DehydratorOn = Flag(value);
                    break;
                case "dehydrator_progress":
                    DehydratorProgress = Count(value);
                    break;
            }
        }

        private void ReadCollection(string[] parts, string id, string value, int version)
        {
            switch (parts[0])
            {
                case "material":
                    Materials.Add(id, checked((int)Count(value)));
                    break;
                case "slot":
                    ReadSlot(id, value);
                    break;
                case "tank":
                    if (value != "")
                        throw new FormatException("Invalid tank marker.");
                    if (!Tanks.ContainsKey(id))
                        Tanks[id] = new Dictionary<string, long>(StringComparer.Ordinal);
                    break;
                case "liquid":
                    ReadLiquid(id, Identifier(parts[2], version), value);
                    break;
                case "size":
                    int steps = checked((int)Count(value));
                    if (steps > 9)
                        throw new FormatException("Unknown saved tank size.");
                    TankSteps.Add(id, steps);
                    break;
                case "drain":
                    PumpMayDrain.Add(id, Flag(value));
                    break;
                case "wear":
                    // Validate here, then attach the carry after all slot rows have been read.
                    Fraction(value);
                    break;
                case "supply_carry":
                    SupplyCarry.Add(id, Fraction(value));
                    break;
            }
        }

        private void ReadSlot(string id, string value)
        {
            if (value == null)
                throw new FormatException("Null slot item.");
            if (!Slots.TryGetValue(id, out var slot))
                Slots[id] = new RecordSlot(value);
            else
                slot.Encoded = value;
        }

        private void ReadLiquid(string id, string liquid, string value)
        {
            if (string.IsNullOrEmpty(liquid))
                throw new FormatException("Empty saved liquid.");
            long amount = Count(value);
            if (!Tanks.TryGetValue(id, out var liquids))
                Tanks[id] = liquids = new Dictionary<string, long>(StringComparer.Ordinal);
            liquids.Add(liquid, amount);
        }

        private void ReadWear(Dictionary<string, string> fields)
        {
            foreach (var field in fields)
            {
                if (!field.Key.StartsWith("wear.", StringComparison.Ordinal) || OpaqueFields.ContainsKey(field.Key))
                    continue;
                string id = RecordText.Unescape(field.Key.Substring(5));
                if (Slots.TryGetValue(id, out var slot))
                    slot.WearCarry = Fraction(field.Value);
                else
                    OpaqueFields[field.Key] = field.Value;
            }
        }
    }
}
