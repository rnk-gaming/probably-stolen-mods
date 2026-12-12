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
            foreach (string id in StorageRules.Bays.Keys)
                keys.Add(id, (id + "_columns", id + "_rows"));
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
            return TextTable.Get(columns ? TextKeys.OptionBayColumns : TextKeys.OptionBayRows, name);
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
                string key = bay.Key;
                int[] size = bay.Value;
                settings[key + "_columns"] = config.Define(key + "_columns", size[2],
                    TextTable.Early(TextKeys.SectionStorage), () => BayLabel(key, true), size[0], size[2],
                    TextTable.Later(TextKeys.OptionBayColumnsDesc));
                settings[key + "_rows"] = config.Define(key + "_rows", size[3],
                    TextTable.Early(TextKeys.SectionStorage), () => BayLabel(key, false), size[1], size[3],
                    TextTable.Later(TextKeys.OptionBayRowsDesc));
            }
        }

        private static void Bool(ModConfig config, string key, bool value, string title, string description)
            => switches[key] = config.Define(key, value, TextTable.Early(TextKeys.SectionStorage),
                TextTable.Later(title), TextTable.Later(description));
    }
}
