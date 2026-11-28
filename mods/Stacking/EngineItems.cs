using System.Collections.Generic;

namespace Stacking
{
    // Eligibility data for the engine inherited from our retired ItemStacks mod.
    internal static partial class EngineRules
    {
        internal static readonly HashSet<string> Ids = new HashSet<string>
        {
            "metal_ingot", "scrap_metal", "common_ore", "rare_ore",
            "common_electronic", "rare_electronic", "hypertech_electronic",
            "wire", "printer_plastic", "gun_part", "nuts_metal", "junk",
            // Filters have durability, but their holder accepts one unit and equal wear
            // is compared before merging. Other durable items remain unsafe.
            "kotton_fabric",
            "common_chemical", "restricted_chemical", "common_medical", "restricted_medical",
            // Composition and purity live in tags; only identical medicine merges.
            "bandage_item", "hemostatic_bandage_item", "topical_bandage_item", "tilapia_skin_graft",
            "birth_control_pill", "fanta_pill", "phagimycin_pill", "unlicensed_phagimycin_pill",
            "zyanide_pill", "caffeine_pill", "zerochew", "smelling_salt",
            "dream_dust", "nightmare_dust", "salve", "rubbing_alcohol",
            "blood_bag", "blue_blood_bag",
            "black_injector", "pink_injector", "pink_alt_injector", "large_purple_injector", "pure_white_injector",
            "surgery_tool",
        };

        // These activations destroy their item synchronously, so one-unit use can wrap
        // them. Other activations may destroy later, after a confirmation dialog.
        internal static readonly HashSet<string> UsedAtOnce = new HashSet<string>
        {
            "bandage_item", "hemostatic_bandage_item", "topical_bandage_item", "tilapia_skin_graft",
            "fanta_pill", "dream_dust", "pink_injector", "pink_alt_injector",
            "black_injector", "large_purple_injector",
        };

        // A merge keeps the destination's purchase price and vendor-visit stamp.
        internal static readonly HashSet<string> IgnoredTags =
            new HashSet<string> { "BOUGHT_PRICE_TAG", Rules.VisitStamp };

        // Plain grids, including specialised bays. Actual machines consume one object
        // per input and must not hold stacks through this list.
        internal static readonly HashSet<string> StorageIds = new HashSet<string>
        {
            "makeshift_storage_bay", "storage_bay", "storage_bay_large", "large_storage_bay",
            "smuggler_bay", "smuggler_bay_mod", "smuggler_bay_mini",
            "storage_bay_gun", "storage_bay_chem", "hypertech_bay", "machine_bay", "machine_bay_ext",
        };

        internal static readonly Dictionary<string, string> UnsafeIds = new Dictionary<string, string>
        {
            { "glass_shard", "changes into a shiv when used as a target" },
        };

        internal static string Refusal(GameItem item)
        {
            if (item == null || item.identifier == null)
                return "missing item";
            if (UnsafeIds.TryGetValue(item.identifier, out string reason))
                return reason;
            if (item.contentWindow != null || item.IsTag("CONTAINER_TAG"))
                return "contents or container";
            if (item.identifier != "kotton_fabric"
                && (item.IsTag("DURABILITY_TAG") || item.state?.IsTag("DURABILITY_TAG") == true))
                return "durability";
            return null;
        }

        // Keep two parsed lists: ordinary calls alternate the extra and excluded lists.
        // Compare the text each time so edits to settings take effect immediately.
        private static string firstList, secondList;
        private static HashSet<string> firstIds, secondIds;

        internal static bool Listed(string list, string id)
        {
            if (string.IsNullOrEmpty(list) || id == null)
                return false;
            if (list == firstList)
                return firstIds.Contains(id);
            if (list == secondList)
                return secondIds.Contains(id);
            var ids = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (string part in list.Split(','))
                ids.Add(part.Trim());
            secondList = firstList;
            secondIds = firstIds;
            firstList = list;
            firstIds = ids;
            return ids.Contains(id);
        }

        internal static bool IsStackable(GameItem item)
        {
            if (item == null || item.identifier == null || Listed(Runtime.Items("excluded_items"), item.identifier))
                return false;
            if (!Ids.Contains(item.identifier)
                && !Listed(Runtime.Items("extra_items"), item.identifier) && !IsCard(item))
                return false;
            string reason = Refusal(item);
            if (reason == null)
                return true;
            if (reportedUnsafe.Add(item.identifier))
                Report("unsafe:" + item.identifier, item.identifier + " did not stack because of " + reason + ".");
            return false;
        }

        internal static bool IsCard(GameItem item) =>
            item?.itemTypes != null && item.itemTypes.Contains("ACCESS_CARD");

        // Existing counts keep protection after settings change, including when switched off.
        internal static bool IsStack(GameItem item) => item != null && item.unitCount > 1 && HasState(item);
        internal static bool HasState(GameItem item) => Refusal(item) == null;
    }
}
