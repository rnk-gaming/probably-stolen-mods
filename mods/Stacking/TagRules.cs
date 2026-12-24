using System;

namespace Stacking
{
    internal static partial class Rules
    {
        // Agri Expansion counts vendor stock once per visit. Its persistent visit
        // stamp and stock-list note say nothing about goods once the player owns them.
        internal const string VisitStamp = "AGRI_PERFUME_RECORDED";
        internal const string SourceTable = "AGRI_PERFUME_SOURCE_TABLE";
        internal static bool Cosmetic(bool already, bool ignoreStamp, string key) =>
            already || (ignoreStamp && key == VisitStamp);
        internal static bool SourceNote(bool ignore, string key, bool known, bool ownedA, bool ownedB) =>
            ignore && known && key == SourceTable && ownedA && ownedB;

        // Probably Personal settles a debt per item and seller, then destroys the found item.
        internal const string FakeFound = "MC_FAKE_FOUND";
        internal const string FakePaid = "MC_FAKE_PAID";
        internal const string FakeReason = "items with the tag " + FakePaid + " and a possible fault do not stack.";
        internal static bool SellerKey(string key) => key == "MC_FAKE_SELLER" || key == FakePaid;
        internal static bool SellerNote(bool ignore, string key, bool known, bool neededA, bool neededB) =>
            ignore && known && SellerKey(key) && !neededA && !neededB;

        // The game leaves both tags switched off on goods too cheap to count as stolen.
        internal const string StolenMark = "STOLEN_TAG", StolenValue = "STOLEN_VALUE_INT";
        internal static bool StolenKey(string key) => key == StolenMark || key == StolenValue;
        internal static bool EmptyStolenMark(bool ignore, string key, bool known, bool stolenA, bool stolenB) =>
            ignore && known && StolenKey(key) && !stolenA && !stolenB;

        // The game leaves these marks switched off after a challenge, emptying a bottle
        // or unlocking goods. Enabled marks still affect the item and must count.
        internal const string ConfrontedMark = "ALREADY_CONFRONTED_TAG";
        internal const string LockMark = "ITEM_BEHIND_LOCK_TAG";
        internal static bool SwitchedOffKey(string key) =>
            key == ConfrontedMark || key == "WATER" || key == "HOUSEHOLD_GOOD" || key == LockMark;
        internal static bool SwitchedOffMark(bool ignore, string key, bool known, bool onA, bool onB) =>
            ignore && known && SwitchedOffKey(key) && !onA && !onB;

        // Ignore the phone-order source only when neither item names another source.
        internal const string SourceId = "MOD_ID_TAG", SourceName = "MOD_NAME_TAG";
        internal const string PhoneOrder = "suoer.stationeconomy.bought";
        internal static bool SourceKey(string key) => key == SourceId || key == SourceName;
        internal static string NamedSource(bool enabled, string stored) =>
            enabled ? stored ?? "" : string.IsNullOrEmpty(stored) || stored == PhoneOrder ? null : stored;
        internal static bool PhoneOrderMark(bool ignore, bool known, string idA, string idB) =>
            ignore && known && (idA != null || idB != null)
                && (idA == null || idA == PhoneOrder) && (idB == null || idB == PhoneOrder);

        internal const string RealWear = "DURABILITY_TAG", StatedWear = "DURABILITY_FAKE_TAG";
        internal static bool HonestWear(string key, int? realA, int? realB, int? statedA, int? statedB) =>
            key == StatedWear && realA.HasValue && realB.HasValue && realA == realB
                && (!statedA.HasValue || statedA == realA) && (!statedB.HasValue || statedB == realB);

        // Empty bottles retain temperature, scan, strip and component tags from their
        // last contents. None describes current contents when all amounts are zero.
        internal const string LiquidContainer = "LIQUID_CONTAINER_TAG", PartPrefix = "CURRENT_PART_";
        internal static bool BottleTypeKey(string key) => key == "WATER" || key == "HOUSEHOLD_GOOD";
        internal static bool BottleFeatureCategory(string category) =>
            category == "CATEGORY_WATER_PURITY" || category == "WATER_PURITY_INCONCLUSIVE";
        internal static bool BottleStateKey(string key) => key != null
            && (BottleTypeKey(key) || key == "CONTAINER_TEMP_TAG"
                || key == "LAST_SCAN_RESULT_TAG" || key == "STRIP_TESTED_TAG"
                || key.StartsWith(PartPrefix, StringComparison.Ordinal));
        internal static bool EmptyBottleState(bool ignore, string key, bool known, bool emptyA, bool emptyB) =>
            ignore && known && BottleStateKey(key) && emptyA && emptyB;

    }
}
