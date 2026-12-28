using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using LocalMods;

namespace Backpacks
{
    internal static partial class Backpacks
    {
        internal const string TabsTag = "STORAGE_EXPANSION_TABS_INT", StackTag = "MACHINE_UPGRADES_STACKING_INT";
        internal const string RowProgressTag = "MACHINE_UPGRADES_ROW_PROGRESS_INT",
            ColumnProgressTag = "MACHINE_UPGRADES_COLUMN_PROGRESS_INT";
        internal static readonly string[] ProgressTags =
        {
            "MACHINE_UPGRADES_STACKING_WIRE_INT", "MACHINE_UPGRADES_STACKING_NUTS_METAL_INT",
                "MACHINE_UPGRADES_STACKING_METAL_INGOT_INT"
        };
        private static readonly Dictionary<string, ConfigEntry<bool>> switches = new Dictionary<string,
            ConfigEntry<bool>>();
        private static ConfigEntry<int> fullStackSize;
        internal static Func<int> ReadFullStackSize = () => fullStackSize?.Value ?? BackpackRules.DefaultStackSize;
        internal static int FullStackSize => BackpackRules.StackSize(BackpackRules.StackSteps, ReadFullStackSize());
        internal static Func<string, bool> Switch = key => !switches.TryGetValue(key, out ConfigEntry<bool> entry)
            || entry.Value;
        internal static Action<GameItem> Consume = item =>
        {
            // A bag sewn in as a page is used up whole; a material one unit at a time.
            if (Supported(item.identifier))
            {
                Material.Gone = true;
                item.Destroy();
            }
            else
                Material.UseOne(item);
        };

        internal static void Configure(string id)
        {
            ModConfig config = ModConfig.For(id);
            switches["stack_steps"] = config.Define("stack_steps", true, TextTable.Early(TextKeys.SectionBackpacks),
                TextTable.Later(TextKeys.OptionStackSteps),
                TextTable.Later(TextKeys.OptionStackStepsDesc));
            switches[TabHover.SettingKey] = config.Define(TabHover.SettingKey, TabHover.Default,
                TextTable.Early(TextKeys.SectionBackpacks),
                TextTable.Later(TextKeys.TabHoverName), TextTable.Later(TextKeys.TabHoverDescription));
            switches["carry_empty_bags"] = config.Define("carry_empty_bags", true,
                TextTable.Early(TextKeys.SectionBackpacks), TextTable.Later(TextKeys.OptionCarryEmptyBags),
                TextTable.Later(TextKeys.OptionCarryEmptyBagsDesc));
            foreach (string key in new[] { "backpacks_enabled", "backpack_rows_enabled", "backpack_width_enabled",
                "backpack_tabs_enabled", "backpack_stacking_enabled", "backpack_pockets_enabled",
                "backpack_toolbox_enabled", "backpack_view_enabled" })
            {
                switches[key] = config.Define(key, true, TextTable.Early(TextKeys.SectionBackpacks),
                    () => SettingTitle(key),
                    () => key == "backpack_view_enabled" ? TextTable.Get(TextKeys.OptionBackpackViewEnabledDesc)
                        : key == "backpack_stacking_enabled"
                            ? TextTable.Get(TextKeys.OptionBackpackStackingEnabledDesc, FullStackSize)
                        : TextTable.Get(TextKeys.OptionUpgradesDesc));
            }
            fullStackSize = config.Define("backpack_full_stack_size", BackpackRules.DefaultStackSize,
                TextTable.Early(TextKeys.SectionBackpacks), TextTable.Later(TextKeys.OptionFullStackSize),
                BackpackRules.DefaultStackSize, BackpackRules.MaximumStackSize,
                TextTable.Later(TextKeys.OptionFullStackSizeDesc));
        }

        internal static string SettingTitle(string key) => TextTable.Get(key == "backpacks_enabled"
            ? TextKeys.OptionBackpacksEnabled
            : key == "backpack_rows_enabled" ? TextKeys.OptionBackpackRowsEnabled : key == "backpack_width_enabled"
                ? TextKeys.OptionBackpackWidthEnabled
            : key == "backpack_tabs_enabled" ? TextKeys.OptionBackpackTabsEnabled : key == "backpack_pockets_enabled"
                ? TextKeys.OptionBackpackPocketsEnabled
            : key == "backpack_toolbox_enabled" ? TextKeys.OptionBackpackToolboxEnabled
                : key == "backpack_view_enabled" ? TextKeys.OptionBackpackViewEnabled
            : TextKeys.OptionBackpackStackingEnabled);

        internal static bool Supported(string id) => id != null
            && BackpackRules.Bags.ContainsKey(id);

        private sealed class StackLevelFault
        {
            internal readonly TagSystem State;

            internal StackLevelFault(TagSystem state) => State = state;
        }

        private static readonly ConditionalWeakTable<GameItem, StackLevelFault> unreadableStackLevels =
            new ConditionalWeakTable<GameItem, StackLevelFault>();

        // Stacking binds this once and asks it for each backpack slot.
        internal static int? StackLimit(GameItem backpack)
        {
            if (!BackpacksMod.Running || backpack == null || !Supported(backpack.identifier)
                || !Switch("backpack_stacking_enabled"))
                return null;
            TagSystem state = backpack.modifiedState;
            if (unreadableStackLevels.TryGetValue(backpack, out StackLevelFault fault))
            {
                if (ReferenceEquals(state, fault.State))
                    return 1;
                unreadableStackLevels.Remove(backpack);
            }
            int level;
            try
            {
                level = Storage.Read(backpack, StackTag);
            }
            catch (Exception error)
            {
                unreadableStackLevels.GetValue(backpack, _ => new StackLevelFault(state));
                Storage.FaultWithStack("reading the backpack stack level (using a limit of one)", error);
                return 1;
            }
            return BackpackRules.StackSize(level, ReadFullStackSize());
        }

        internal static bool Pair(GameItem source, GameItem target) => source != null && target != null
            && source != target
            && source.identifier != null && Supported(target.identifier);

        private static int[] Progress(GameItem item) => UpgradeProgress.Read(item, ProgressTags);

        private static int[] Current(GameItem item, bool tolerateInvalid = false)
        {
            int[][] pages = Storage.Sizes(item);
            if (pages == null || pages.Length == 0)
                return null;
            int width = 0, height = 0;
            foreach (int[] page in pages)
            {
                if (page == null || page.Length != 2 || page[0] <= 0 || page[1] <= 0)
                {
                    if (tolerateInvalid)
                        return null;
                    throw new InvalidOperationException("Invalid backpack shape");
                }
                width = Math.Max(width, page[0]);
                height = Math.Max(height, page[1]);
            }
            return new[] { width, height, pages.Length };
        }
    }
}
