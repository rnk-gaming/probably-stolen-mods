using System.Collections.Generic;

namespace Stacking
{
    // Price features belong to an item's unique id. Copying one never shares it.
    internal static class Features
    {
        internal static bool Same(List<ItemFeature> left, List<ItemFeature> right)
        {
            int count = left == null ? 0 : left.Count;
            if (count != (right == null ? 0 : right.Count))
                return false;
            if (count == 0)
                return true;
            for (int i = 0; i < count; i++)
            {
                if (!FeatureComparison.Equal(left[i], left[i]) || !FeatureComparison.Equal(right[i], right[i]))
                    return false;
            }
            // Lists are short and order is irrelevant. Count equal occurrences so
            // repeated features retain their multiplicity without sorting allocations.
            for (int i = 0; i < count; i++)
            {
                int mine = 0, theirs = 0;
                for (int j = 0; j < count; j++)
                {
                    if (FeatureComparison.Equal(left[i], left[j]))
                        mine++;
                    if (FeatureComparison.Equal(left[i], right[j]))
                        theirs++;
                }
                if (mine != theirs)
                    return false;
            }
            return true;
        }

        internal static List<ItemFeature> CopiesFor(List<ItemFeature> source, GameItem owner)
        {
            List<ItemFeature> copies = new List<ItemFeature>();
            if (source == null || source.Count == 0)
                return copies;
            int id = owner.GetUniqueID();
            foreach (ItemFeature feature in source)
            {
                if (feature == null)
                    continue;
                ItemFeature copy = FeatureComparison.Copy(feature);
                copy.parentItemUniqueId = id;
                copies.Add(copy);
            }
            return copies;
        }
    }
}
