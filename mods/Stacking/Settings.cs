using System;
using System.Collections.Generic;
using LocalMods;

namespace Stacking
{
    public partial class StackingMod
    {
        private static readonly (string Key, string Label, string Tip)[] switchDefinitions =
        {
            ("enabled", TextKeys.OptionEnabled, TextKeys.OptionEnabledDesc),
            ("merge_on_sort", TextKeys.OptionMergeOnSort, TextKeys.OptionMergeOnSortDesc),
            ("packed_materials", TextKeys.OptionPackedMaterials, TextKeys.OptionPackedMaterialsDesc),
            ("showcase_stack_value", TextKeys.OptionShowcaseStackValue, TextKeys.OptionShowcaseStackValueDesc),
            ("smuggler_bays", TextKeys.OptionSmugglerBays, TextKeys.OptionSmugglerBaysDesc),
            ("machine_bays", TextKeys.OptionMachineBays, TextKeys.OptionMachineBaysDesc),
            ("loot_crates", TextKeys.OptionLootCrates, TextKeys.OptionLootCratesDesc),
            ("backpacks", TextKeys.OptionBackpacks, TextKeys.OptionBackpacksDesc),
            ("backpack_needs_upgrade", TextKeys.OptionBackpackNeedsUpgrade, TextKeys.OptionBackpackNeedsUpgradeDesc),
            ("requests_take_units", TextKeys.OptionRequestsTakeUnits, TextKeys.OptionRequestsTakeUnitsDesc),
            ("barters_take_units", TextKeys.OptionBartersTakeUnits, TextKeys.OptionBartersTakeUnitsDesc),
            ("requests_refuse_stacks", TextKeys.OptionRequestsRefuseStacks, TextKeys.OptionRequestsRefuseStacksDesc),
            ("economy_stacking", TextKeys.OptionEconomyStacking, TextKeys.OptionEconomyStackingDesc),
            ("ignore_visit_stamp", TextKeys.OptionIgnoreVisitStamp, TextKeys.OptionIgnoreVisitStampDesc),
            ("ignore_empty_stolen_mark",
                TextKeys.OptionIgnoreEmptyStolenMark, TextKeys.OptionIgnoreEmptyStolenMarkDesc),
            ("ignore_lock_mark", TextKeys.OptionIgnoreLockMark, TextKeys.OptionIgnoreLockMarkDesc),
            ("ignore_empty_bottle_state",
                TextKeys.OptionIgnoreEmptyBottleState, TextKeys.OptionIgnoreEmptyBottleStateDesc),
            ("faucet_one_unit", TextKeys.OptionFaucetOneUnit, TextKeys.OptionFaucetOneUnitDesc),
            ("variety_one_unit", TextKeys.OptionVarietyOneUnit, TextKeys.OptionVarietyOneUnitDesc),
            ("ignore_stated_wear", TextKeys.OptionIgnoreStatedWear, TextKeys.OptionIgnoreStatedWearDesc),
            ("types_follow_marks", TextKeys.OptionTypesFollowMarks, TextKeys.OptionTypesFollowMarksDesc),
            ("appraisal_items_apart", TextKeys.OptionAppraisalItemsApart, TextKeys.OptionAppraisalItemsApartDesc),
            ("save_stack_rest", TextKeys.OptionSaveStackRest, TextKeys.OptionSaveStackRestDesc),
            ("stack_use_live_target", TextKeys.OptionStackUseLiveTarget, TextKeys.OptionStackUseLiveTargetDesc),
            ("target_stack_repeat", TextKeys.OptionTargetStackRepeat, TextKeys.OptionTargetStackRepeatDesc),
            ("ignore_phone_order_mark", TextKeys.OptionIgnorePhoneOrderMark, TextKeys.OptionIgnorePhoneOrderMarkDesc),
        };

        private static void DefineSwitches(ModConfig config)
        {
            foreach (var definition in switchDefinitions)
                Bool(config, definition.Key, definition.Label, definition.Tip);
            Bool(config, "item_ids_in_tooltips", TextKeys.OptionItemIdsInTooltips,
                TextKeys.OptionItemIdsInTooltipsDesc, false);
        }

        private static void Bool(ModConfig config, string key, string label, string tip, bool defaultValue = true)
        {
            Switches[key] = config.Define(key, defaultValue, TextTable.Early(TextKeys.SectionStacking),
                TextTable.Later(label), TextTable.Later(tip));
        }

        private static void DefineLimits(ModConfig config)
        {
            var categoryLabels = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "ACCESS_CARD", TextKeys.CategoryAccessCard },
                { "AMMUNITION", TextKeys.CategoryAmmunition },
                { "MEDICAL", TextKeys.CategoryMedical },
                { "FOOD", TextKeys.CategoryFood },
                { "HOUSEHOLD_GOOD", TextKeys.CategoryHouseholdGood },
                { "SUBSTANCE", TextKeys.CategorySubstance },
                { "MATERIAL", TextKeys.CategoryMaterial },
                { "packed_materials", TextKeys.CategoryPackedMaterials },
                { "other", TextKeys.CategoryOther }
            };
            foreach (string category in Rules.Categories)
            {
                if (category == null || !categoryLabels.TryGetValue(category, out string label))
                {
                    Bridge.Fault("category settings",
                        new InvalidOperationException("Unknown stack category: " + (category ?? "<null>")));
                    continue;
                }
                Limits[category] = config.Define("max_" + category.ToLowerInvariant(), Rules.DefaultLimit(category),
                    TextTable.Early(TextKeys.SectionLimits), TextTable.Later(label), 1, 99,
                    TextTable.Later(TextKeys.OptionCategoryDesc));
            }
            Limits["backpack_max"] = config.Define("backpack_max", 5, TextTable.Early(TextKeys.SectionLimits),
                TextTable.Later(TextKeys.OptionBackpackMax), 1, 5, TextTable.Later(TextKeys.OptionBackpackMaxDesc));
        }

        private static void DefineItemLists(ModConfig config)
        {
            ItemLists["extra_items"] = config.Define("extra_items", "", TextTable.Early(TextKeys.SectionStacking),
                TextTable.Later(TextKeys.OptionExtraItems), null, TextTable.Later(TextKeys.OptionExtraItemsDesc));
            ItemLists["excluded_items"] = config.Define("excluded_items", "", TextTable.Early(TextKeys.SectionStacking),
                TextTable.Later(TextKeys.OptionExcludedItems), null, TextTable.Later(TextKeys.OptionExcludedItemsDesc));
        }
    }
}
