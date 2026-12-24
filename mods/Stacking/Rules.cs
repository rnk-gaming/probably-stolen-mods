using System;
using System.Collections.Generic;

namespace Stacking
{
    // Only values: no game or mod calls, including settings.
    internal static partial class Rules
    {
        // Another mod's storage bay: the same test Station Economy uses for its places.
        internal static bool StorageBay(string identifier) =>
            identifier != null && identifier.Contains("storage_bay");

        internal static bool WineGourd(string identifier) =>
            identifier is "wine_gourd_s" or "wine_gourd" or "wine_gourd_l" or "wine_gourd_xl";

        internal static string IdentifierRefusal(string identifier)
        {
            if (string.IsNullOrEmpty(identifier))
                return "missing identifier";
            if (identifier.StartsWith("te_cigarette_", StringComparison.Ordinal))
                return "a te_cigarette item";
            if (identifier.StartsWith("wine_bottle", StringComparison.Ordinal)
                || identifier.Contains("beer") || identifier.Contains("nutka"))
                return "liquor";
            if (identifier.StartsWith("scratcher", StringComparison.Ordinal)
                || identifier.StartsWith("lottery_ticket", StringComparison.Ordinal))
                return "a lottery item";
            return null;
        }

        internal static int RestLeft(int offered, int unplaced) =>
            Math.Max(0, Math.Min(Math.Max(0, offered), unplaced));

        // Each clause counts only units moved there; one rescue can use several places.
        internal static string RestMessage(int count, int[] unplaced, bool returned, string identifier)
        {
            if (count <= 0)
                return null;
            string[] places = { "where the stack lay", "the main inventory", "the back inventory", "the back counter" };
            var clauses = new List<string>();
            int left = count;
            for (int i = 0; i < places.Length; i++)
            {
                int next = RestLeft(left, unplaced != null && i < unplaced.Length ? unplaced[i] : left);
                if (next < left)
                    clauses.Add((left - next) + " of " + identifier + " moved to " + places[i] + ".");
                left = next;
            }
            if (left > 0)
                clauses.Add(left + " of " + identifier
                    + (returned ? " moved to the stack itself." : " could not be saved."));
            return string.Join(" ", clauses);
        }

        internal static void FollowMarks<T>(IList<string> types, IList<string> allTypes, T marks,
            Func<T, string, bool> enabled) where T : class
        {
            if (types == null || allTypes == null || marks == null || enabled == null)
                return;
            for (int i = 0; i < allTypes.Count; i++)
            {
                string name = allTypes[i];
                if (name != null && !types.Contains(name) && enabled(marks, name))
                    types.Add(name);
            }
        }

        internal static readonly string[] Categories =
            { "ACCESS_CARD", "AMMUNITION", "MEDICAL", "FOOD", "HOUSEHOLD_GOOD", "SUBSTANCE", "MATERIAL",
                "packed_materials", "other" };

        internal static string Category(IList<string> types)
        {
            if (types != null)
                for (int i = 0; i < Categories.Length - 1; i++)
                    if (types.Contains(Categories[i]))
                        return Categories[i];
            return "other";
        }

        internal static int DefaultLimit(string category)
        {
            switch (category)
            {
                case "MATERIAL":
                case "packed_materials":
                    return 20;
                case "AMMUNITION":
                    return 50;
                case "ACCESS_CARD":
                case "MEDICAL":
                case "FOOD":
                case "HOUSEHOLD_GOOD":
                case "SUBSTANCE":
                    return 10;
                default:
                    return 5;
            }
        }

        internal static int Limit(int categoryLimit, bool backpack, int backpackMax)
        {
            int limit = Math.Max(1, Math.Min(99, categoryLimit));
            return backpack ? Math.Min(limit, Math.Max(1, Math.Min(5, backpackMax))) : limit;
        }

        internal static int BackpackLimit(int categoryLimit, int backpackMax, int level, bool needsUpgrade)
        {
            int limit = Limit(categoryLimit, true, backpackMax);
            return needsUpgrade ? Math.Min(limit, 1 + Math.Max(0, Math.Min(4, level))) : limit;
        }

        internal static int Clamp(int result, int limit, int already, bool empty)
        {
            // Only ever lowers: an answer of nothing or less is the caller's own.
            if (result <= 0)
                return result;
            long room = empty ? limit : (long)limit - Math.Max(0, already);
            return (int)Math.Max(0L, Math.Min(result, room));
        }

        // A backpack is identified by tag separately from named storage.
        internal static string ExtraPlace(string id)
        {
            switch (id)
            {
                case "smuggler_bay":
                case "smuggler_bay_mod":
                case "smuggler_bay_mini":
                    return "smuggler_bays";
                case "machine_bay":
                case "machine_bay_ext":
                    return "machine_bays";
                case "eng_box":
                case "med_box":
                case "sec_box":
                case "service_box":
                case "evidence_box":
                    return "loot_crates";
                default:
                    return null;
            }
        }
    }
}
