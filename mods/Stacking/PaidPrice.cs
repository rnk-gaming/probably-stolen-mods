using System;

namespace Stacking
{
    // Only Station Economy shares the purchase price between units and adds it on a merge.
    internal static class PaidPrice
    {
        private const string Key = PlayerStore.BOUGHT_PRICE_TAG;

        internal static int? Read(GameItem item) => Runtime.Mode == StackMode.Economy
            && Rules.StoredTag(item?.state, Key) is { valueEnabled: true } tag ? tag.GetInt() : null;

        // A direct decrement bypasses Economy's split and settlement hooks.
        internal static void KeepShare(GameItem item, int before)
        {
            try
            {
                int left = item.unitCount;
                if (left > 0 && left < before && Read(item) is int total)
                    Set(item, (int)Math.Round((double)total * left / before));
            }
            catch (Exception error) { Bridge.Fault("updating the remaining stack's purchase price", error); }
        }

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
