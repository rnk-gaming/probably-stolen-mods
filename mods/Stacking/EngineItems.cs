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
            // Filter holders accept one unit; equal wear is compared before merging.
            "kotton_fabric",
            "common_chemical", "restricted_chemical", "common_medical",
            // Composition and purity live in tags; only identical medicine merges.
            "bandage_item", "hemostatic_bandage_item", "topical_bandage_item", "tilapia_skin_graft",
            "birth_control_pill", "fanta_pill", "phagimycin_pill", "unlicensed_phagimycin_pill",
            "zyanide_pill", "caffeine_pill", "zerochew", "smelling_salt",
            "dream_dust", "nightmare_dust", "salve", "rubbing_alcohol",
            "blood_bag", "blue_blood_bag",
            "black_injector", "pink_injector", "pink_alt_injector", "large_purple_injector", "pure_white_injector",
            "surgery_tool",
        };

        // A merge keeps the destination's purchase price, vendor-visit stamp and pin.
        internal static readonly HashSet<string> IgnoredTags =
            new HashSet<string> { "BOUGHT_PRICE_TAG", Rules.VisitStamp, Rules.PinTag };

        // Storage grids, including the fridge, which consumes nothing. Machines that
        // consume one object per input must not hold stacks through this list.
        internal static readonly HashSet<string> StorageIds = new HashSet<string>
        {
            "makeshift_storage_bay", "storage_bay", "storage_bay_large", "large_storage_bay",
            "smuggler_bay", "smuggler_bay_mod", "smuggler_bay_mini",
            "storage_bay_gun", "storage_bay_chem", "hypertech_bay", "machine_bay", "machine_bay_ext",
            "fridge", "local.moduleforge.order_box",
        };

        internal static string Refusal(GameItem item)
        {
            if (item == null || item.identifier == null)
                return "missing item";
            if ((item.contentWindow != null && !WeaponStacks.IsWeapon(item)) || item.IsTag("CONTAINER_TAG"))
                return "contents or container";
            return WeaponStacks.Refusal(item);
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

        internal static bool IsStackable(GameItem item) => CanStack(item, false);

        private static bool CanStack(GameItem item, bool report)
        {
            if (item == null || item.identifier == null)
                return false;
            if (!PackedMaterials.CanStack(item) || (!UnitCandidate.IsStack(item) && Rules.NightRunSpends(item)))
                return false;
            string reason;
            try
            {
                // Check the live mark only for new stacks. Existing counts still need split and use protection.
                if (AppraisalGuard.Marked(item) || Listed(Runtime.Items("excluded_items"), item.identifier)
                    || !attached.TryGetValue(item, out Eligibility eligibility))
                    return false;
                reason = Refusal(item);
                if (reason == null && !PackedMaterials.IsPack(item) && !Ids.Contains(item.identifier) && !IsCard(item)
                    && !Listed(Runtime.Items("extra_items"), item.identifier))
                    reason = eligibility.Reason;
                // An inventory may be added after creation. Search at merge time,
                // never on the frequent capacity path.
                if (reason == null && report && !WeaponStacks.HasSlots(item) && HasInventory(item))
                    reason = "an inventory inside";
            }
            catch (System.Exception)
            {
                reason = "a failed item check";
            }
            if (reason == null)
                return true;
            if (report && reportedUnsafe.Add(item.identifier))
                Report("unsafe:" + item.identifier, item.identifier + " did not stack because of " + reason + ".");
            return false;
        }

        // What this mod stacks by its own list, not through Extra items.
        internal static bool OwnKind(GameItem item) =>
            item?.identifier != null && (Ids.Contains(item.identifier) || IsCard(item) || PackedMaterials.IsPack(item));

        internal static bool IsCard(GameItem item) =>
            item?.itemTypes != null && item.itemTypes.Contains("ACCESS_CARD");

        // Existing counts keep protection after settings change, including when switched off.
        internal static bool IsStack(GameItem item) => item != null && item.unitCount > 1 && HasState(item);
        internal static bool HasState(GameItem item) => Refusal(item) == null
            || UnitCandidate.IsStack(item) && WeaponStacks.IsWeapon(item) && WeaponStacks.SlotsEmpty(item);
    }
}
