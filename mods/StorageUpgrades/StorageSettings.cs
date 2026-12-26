using System;
using System.Collections.Generic;
using StorageUpgrades;

namespace LocalMods
{
    internal static partial class Storage
    {
        private static readonly Dictionary<string, ConfigEntry<bool>> switches =
            new Dictionary<string, ConfigEntry<bool>>();
        private static readonly Dictionary<string, ConfigEntry<int>> settings =
            new Dictionary<string, ConfigEntry<int>>();

        private static readonly Dictionary<string, (string Columns, string Rows)> baySettingKeys = BaySettingKeys();

        private static Dictionary<string, (string Columns, string Rows)> BaySettingKeys()
        {
            var keys = new Dictionary<string, (string Columns, string Rows)>();
            foreach (var bay in StorageRules.Bays)
                keys.Add(bay.Key, (bay.Key + "_columns", bay.Value[1] < bay.Value[3] ? bay.Key + "_rows" : null));
            return keys;
        }

        internal static Func<string, bool> Switch = key =>
            switches.TryGetValue(key, out ConfigEntry<bool> entry) ? entry.Value
                : key != "smuggler_takes_machine_bays" && key != "storage_bays_take_machine_bays"
                    && key != "hypertech_bay_takes_machine_bays";
        internal static Func<string, int, int> Setting = (key, fallback) =>
            settings.TryGetValue(key, out ConfigEntry<int> entry) ? entry.Value : fallback;
        internal static Func<string, string> ItemName = key => LocHelper.GetLocalizedItem(key);

        internal static string BayLabel(string id, bool columns)
        {
            string name = null, key = "item_" + id + "_name";
            try
            { name = ItemName(key); }
            catch (Exception error) { Fault("bay option name", error); }
            if (string.IsNullOrWhiteSpace(name) || name == key)
            {
                name = (id ?? TextTable.Get(TextKeys.BayNameUnknown)).Replace('_', ' ');
                if (name.Length > 0)
                    name = char.ToUpperInvariant(name[0]) + name.Substring(1);
            }
            string keyName = columns && id == StorageRules.HypertechBay
                ? TextKeys.OptionBayExtraColumns
                : columns ? TextKeys.OptionBayColumns : TextKeys.OptionBayRows;
            return TextTable.Get(keyName, name);
        }

        private static int BaySettingOffset(string id, int basis) => id == StorageRules.HypertechBay ? basis : 0;

        private static int BayLimit(string id, bool columns, int basis, int maximum)
        {
            if (basis == maximum)
                return basis;
            var keys = baySettingKeys[id];
            int offset = BaySettingOffset(id, basis);
            int value = Setting(columns ? keys.Columns : keys.Rows, maximum - offset);
            return offset + StorageRules.Clamp(value, basis - offset, maximum - offset);
        }

        internal static void Configure(string id)
        {
            ModConfig config = ModConfig.For(id);
            Bool(config, "stack_steps", true, TextKeys.OptionStackSteps, TextKeys.OptionStackStepsDesc);
            Bool(config, "storage_enabled", true, TextKeys.OptionStorageEnabled, TextKeys.OptionStorageEnabledDesc);
            Bool(config, "machine_storage_enabled", true,
                TextKeys.OptionMachineStorageEnabled, TextKeys.OptionMachineStorageEnabledDesc);
            Bool(config, "compactor_storage_enabled", true,
                TextKeys.OptionCompactorStorageEnabled, TextKeys.OptionCompactorStorageEnabledDesc);
            Bool(config, "crates_enabled", true, TextKeys.OptionCratesEnabled, TextKeys.OptionCratesEnabledDesc);
            Bool(config, "beer_case_enabled", true, TextKeys.OptionBeerCaseEnabled, TextKeys.OptionBeerCaseEnabledDesc);
            Bool(config, "smuggler_takes_machine_bays", false,
                TextKeys.OptionSmugglerTakesMachineBays, TextKeys.OptionSmugglerTakesMachineBaysDesc);
            Bool(config, "storage_bays_take_machine_bays", false,
                TextKeys.OptionStorageBaysTakeMachineBays, TextKeys.OptionStorageBaysTakeMachineBaysDesc);
            Bool(config, "hypertech_bay_takes_machine_bays", false,
                TextKeys.OptionHypertechBayTakesMachineBays, TextKeys.OptionHypertechBayTakesMachineBaysDesc);
            settings["crate_limit"] = config.Define("crate_limit", 6, TextTable.Early(TextKeys.SectionStorage),
                TextTable.Later(TextKeys.OptionCrateLimit), 1, 6, TextTable.Later(TextKeys.OptionCrateLimitDesc));
            foreach (KeyValuePair<string, int[]> bay in StorageRules.Bays)
            {
                DefineBayLimit(config, bay.Key, true, bay.Value[0], bay.Value[2]);
                DefineBayLimit(config, bay.Key, false, bay.Value[1], bay.Value[3]);
            }
        }

        private static void DefineBayLimit(ModConfig config, string id, bool columns, int basis, int maximum)
        {
            if (basis == maximum)
                return;
            var keys = baySettingKeys[id];
            string key = columns ? keys.Columns : keys.Rows;
            string description = columns && id == StorageRules.HypertechBay
                ? TextKeys.OptionBayExtraColumnsDesc
                : columns ? TextKeys.OptionBayColumnsDesc : TextKeys.OptionBayRowsDesc;
            int offset = BaySettingOffset(id, basis);
            settings[key] = config.Define(key, maximum - offset, TextTable.Early(TextKeys.SectionStorage),
                () => BayLabel(id, columns), basis - offset, maximum - offset, TextTable.Later(description));
        }

        private static void Bool(ModConfig config, string key, bool value, string title, string description)
            => switches[key] = config.Define(key, value, TextTable.Early(TextKeys.SectionStorage),
                TextTable.Later(title), TextTable.Later(description));
    }
}
