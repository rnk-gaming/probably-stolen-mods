namespace Stacking
{
    // Only Station Economy shares the purchase price between units and adds it on a merge.
    internal static class PaidPrice
    {
        private const string Key = PlayerStore.BOUGHT_PRICE_TAG;

        internal static int? Read(GameItem item) => Runtime.Mode == StackMode.Economy
            && Rules.StoredTag(item?.state, Key) is { valueEnabled: true } tag ? tag.GetInt() : null;

        internal static void Set(GameItem item, int? price)
        {
            if (Runtime.Mode != StackMode.Economy)
                return;
            Set(item.state, price);
            if (item.modifiedState != item.state)
                Set(item.modifiedState, price);
        }

        private static void Set(TagSystem tags, int? price)
        {
            if (price.HasValue)
                tags?.GetTag(Key).Enable().SetInt(price.Value);
            else if (tags?.IsTag(Key) == true)
                tags.dict.Remove(Key);
        }
    }
}
