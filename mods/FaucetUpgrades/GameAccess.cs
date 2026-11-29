using System;
using System.Collections.Generic;
using System.Linq;

namespace FaucetUpgrades
{
    internal static partial class GameAccess
    {
        internal static bool Unused(GameItem item) => SafeDurability(item)
            && Read(item, "DURABILITY_TAG") == Read(item, "MAX_DURABILITY_TAG");

        internal static bool UpgradeMaterial(int next, GameItem item) => item != null
            && Levels.AcceptsMaterial(next, item.identifier,
                !Levels.At(next).UnusedMaterials.Contains(item.identifier) || Unused(item));

        internal static Func<GameItem, string, int> Read = (item, key) => item.GetTagReadonly(key).GetInt();
        internal static Action<GameItem, string, int> Write =
            (item, key, value) => item.ModifyTag(key, t => t.Enable().SetInt(value));
        internal static Func<GameItem, bool> Owned = GeneralHelper.IsItemOwned;
        internal static Func<GameItem, bool> Flagged = ContrabandHelper.IsFlaggableItem;
        internal static Func<GameItem, bool> HasItems = item => GraphUtils.FindAllChildrenType<GameItem>(item)
            .Any(child => child != null && !ReferenceEquals(child, item));
        internal static Func<GameItem, IEnumerable<GameItem>> Children =
            item => GraphUtils.FindAllChildrenType<GameItem>(item)
                .Where(child => child != null && !ReferenceEquals(child, item));
        internal static Func<GameItem, bool> IsLiquid = item => item.IsTag("LIQUID_CONTAINER_TAG");
        internal static Action<GameItem, int> Wear = DurabilityHelper.ChangeDurability;

        internal static bool SafeContents(GameItem item) => SafeContents(item, HasItems(item));

        private static bool SafeContents(GameItem item, bool hasItems)
        {
            if (!hasItems)
                return true;
            // Only one direct scanner is safe. Do not allocate a copy of the entire child list per drag.
            using var children = Children(item).GetEnumerator();
            if (!children.MoveNext())
                return false;
            var child = children.Current;
            if (children.MoveNext())
                return false;
            return SafeContent(item, child, child?.parentInventory);
        }

        internal static bool SafeContent(GameItem item, GameItem child, GameInventory destination)
        {
            return child != null && child.identifier == "aquascan" && child.unitCount == 1
                && Owned(child) && !Flagged(child) && !HasItems(child)
                && destination is GameSlotInventory inventory
                && ReferenceEquals(inventory.GetParentItem(), item);
        }

        internal static Action<GameItem> RestoreFeatures = item =>
        {
            foreach (var child in GraphUtils.FindAllChildrenType<GameItem>(item).Prepend(item).Distinct())
            {
                if (child == null || !child.IsTag("DURABILITY_TAG"))
                    continue;
                if (!SafeDurability(child))
                    throw new InvalidOperationException("Invalid saved durability tags.");
                if (child.FindItemFeatureByID("DURABILITY_TAG") == null)
                    child.AddItemFeature(DurabilityHelper.FeatureDurability());
                DurabilityHelper.ChangeDurability(child, 0);
            }
        };

        internal static bool SafeDurability(GameItem item)
        {
            if (item == null || !item.IsTag("DURABILITY_TAG"))
                return false;
            int maximum = Read(item, "MAX_DURABILITY_TAG");
            if (maximum <= 0 || Read(item, "DURABILITY_PRICING_MODE_TAG") != 2
                && Read(item, "DEFAULT_DURABILITY_TAG") <= 0)
                return false;
            int durability = Read(item, "DURABILITY_TAG");
            return durability >= 0 && durability <= maximum;
        }

        internal static Container Describe(GameItem item)
        {
            if (item == null)
                return null;
            bool owned = Owned(item), flagged = Flagged(item), holdsItems = HasItems(item);
            bool safeScanner = SafeContents(item, holdsItems), liquidContainer = IsLiquid(item);
            return new Container
            {
                Owned = owned,
                Flagged = flagged,
                HoldsItems = holdsItems,
                SafeScanner = safeScanner,
                LiquidContainer = liquidContainer,
                WaterFilter = item.IsTag("WATER_FILTER"),
                DrawsFromTarget = item.IsTag("DROPPER_TAG")
                    || item.identifier?.EndsWith("_dropper", StringComparison.Ordinal) == true,
                Capacity = Read(item, "LIQUID_CONTAINER_CAPACITY"),
                Contents = liquidContainer ? Liquids(item) : new Dictionary<string, long>()
            };
        }

        internal static Filter Prefilter(GameItem item, decimal carry)
        {
            if (item == null || item.identifier != "kotton_fabric" || item.unitCount != 1 || !SafeDurability(item))
                return null;
            return new Filter(item.identifier, Read(item, "DURABILITY_TAG"), Read(item, "MAX_DURABILITY_TAG"), 150)
            {
                WearCarry = carry
            };
        }

        internal static Filter Mechanical(GameItem item, decimal carry)
        {
            if (item == null || item.unitCount != 1 || item.identifier == "uv_filter"
                || item.identifier == "portable_water_purifier" || !item.IsTag("WATER_FILTER")
                || !SafeDurability(item))
                return null;
            return new Filter(item.identifier, Read(item, "DURABILITY_TAG"), Read(item, "MAX_DURABILITY_TAG"),
                Rules.Size(Read(item, "FILTER_SIZE_TAG"))) { WearCarry = carry };
        }
    }
}
