namespace Stacking
{
    internal static class SortMarks
    {
        internal static (int Berry, long Condition, int Age, int Durability, int Uses) Read(GameItem item)
        {
            long condition = 0;
            bool wearRevealed = false;
            if (item.itemFeatures != null)
            {
                foreach (ItemFeature feature in item.itemFeatures)
                {
                    if (feature == null)
                        continue;
                    if (feature.identifier == Rules.RealWear || feature.category == Rules.RealWear)
                        wearRevealed |= Features.Revealed(feature);
                    if (feature.useCondition && IsQuality(feature))
                        condition += Features.ShownCondition(feature)?.modValue ?? 0;
                }
            }

            TagSystem tags = item.state;
            // Stated wear is an integer value even when its tag is switched off.
            TagState wear = wearRevealed ? null : Rules.StoredTag(tags, Rules.StatedWear);
            return (Rules.StoredTag(tags, "BERRY_CONDITION_INT")?.GetInt() ?? 0, condition,
                Rules.StoredTag(tags, "AGE_INT")?.GetInt() ?? 0,
                (wear ?? Rules.StoredTag(tags, Rules.RealWear))?.GetInt() ?? 0, Rules.UsesLeft(item));
        }

        private static bool IsQuality(ItemFeature feature) => feature.identifier == "INGOT_PURITY_TAG"
            || feature.category is "CATEGORY_EQUIPMENT_CONDITION" or "CATEGORY_WATER_PURITY"
                or "CATEGORY_CHEMICAL_PURITY" or "CATEGORY_WINE_QUALITY" or "INGOT_PURITY_TAG";
    }
}
