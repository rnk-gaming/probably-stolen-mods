using System.Collections.Generic;

namespace Stacking
{
    // Price features belong to an item's unique id. Copying one never shares it.
    internal static class Features
    {
        internal static bool Revealed(ItemFeature feature) => feature.IsExposed() || feature.IsFeatureDiscovered();

        internal static ItemCondition ShownCondition(ItemFeature feature) =>
            Revealed(feature) ? feature.realCondition : feature.fakeCondition;

        // A hidden condition can be exposed later. The game answers IsTag from modifiedState,
        // but the saved tags must also be checked while the derived state is being rebuilt.
        internal static bool NeedsSeller(TagSystem state, TagSystem modified, List<ItemFeature> features) =>
            state == null || Bridge.TagOn(state, Rules.FakeFound) || Bridge.TagOn(modified, Rules.FakeFound)
            || Conditional(features, true);

        // A settlement destroys the entire object even when two purchases cost the same.
        internal static bool PossibleFake(GameItem item) =>
            item?.itemFeatures?.Count > 0 && (Bridge.TagOn(item.state, Rules.FakePaid)
                || Bridge.TagOn(item.modifiedState, Rules.FakePaid)) && Conditional(item.itemFeatures, false);

        private static bool Conditional(List<ItemFeature> features, bool keepUnknown)
        {
            if (features != null)
                foreach (var feature in features)
                    if (feature == null ? keepUnknown : feature.useCondition)
                        return true;
            return false;
        }

        internal static bool Same(List<ItemFeature> left, List<ItemFeature> right)
            => Compare(left, right, false);

        internal static bool SameBottleFeatures(List<ItemFeature> left, List<ItemFeature> right)
            => Compare(left, right, true);

        private static bool Ignore(ItemFeature feature, bool emptyBottles) =>
            emptyBottles && feature != null && Rules.BottleFeatureCategory(feature.category);

        private static int Count(List<ItemFeature> features, bool emptyBottles)
        {
            if (!emptyBottles)
                return features == null ? 0 : features.Count;
            int count = 0;
            if (features != null)
                foreach (ItemFeature feature in features)
                    if (!Ignore(feature, emptyBottles))
                        count++;
            return count;
        }

        private static bool Valid(List<ItemFeature> features, bool emptyBottles)
        {
            if (features != null)
                foreach (ItemFeature feature in features)
                    if (!Ignore(feature, emptyBottles) && !FeatureComparison.Equal(feature, feature))
                        return false;
            return true;
        }

        private static bool Compare(List<ItemFeature> left, List<ItemFeature> right, bool emptyBottles)
        {
            int count = Count(left, emptyBottles);
            if (count != Count(right, emptyBottles))
                return false;
            if (count == 0)
                return true;
            if (!Valid(left, emptyBottles) || !Valid(right, emptyBottles))
                return false;
            // Lists are short and order is irrelevant. Count equal occurrences so
            // repeated features retain their multiplicity without sorting allocations.
            for (int i = 0; i < left.Count; i++)
            {
                if (Ignore(left[i], emptyBottles))
                    continue;
                int mine = 0, theirs = 0;
                foreach (ItemFeature feature in left)
                    if (!Ignore(feature, emptyBottles) && FeatureComparison.Equal(left[i], feature))
                        mine++;
                foreach (ItemFeature feature in right)
                    if (!Ignore(feature, emptyBottles) && FeatureComparison.Equal(left[i], feature))
                        theirs++;
                if (mine != theirs)
                    return false;
            }
            return true;
        }

        internal static List<ItemFeature> CopiesFor(List<ItemFeature> source, GameItem owner)
        {
            List<ItemFeature> copies = Copies(source);
            if (copies.Count == 0)
                return copies;
            int id = owner.GetUniqueID();
            foreach (ItemFeature copy in copies)
                copy.parentItemUniqueId = id;
            return copies;
        }

        internal static void Describe(List<ItemFeature> a, List<ItemFeature> b, ref DifferenceDetail.Writer writer,
            bool emptyBottles = false)
        {
            // Cancel equal occurrences first, just as Same compares a multiset.
            // Then pair the remaining occurrences of each category for field details.
            if (a != null)
                for (int i = 0; i < a.Count; i++)
                {
                    if (Ignore(a[i], emptyBottles) || !Unmatched(a, b, i))
                        continue;
                    string category = Category(a[i]);
                    int index = CategoryIndex(a, b, i, category, emptyBottles);
                    ItemFeature other = FindCategory(b, a, category, index, emptyBottles);
                    if (a[i] != null && other != null)
                        FeatureComparison.Describe(a[i], other, category, index, ref writer);
                    else
                        writer.Add<object>(category, "only the first", null, null, index: index);
                }
            if (b != null)
                for (int i = 0; i < b.Count; i++)
                {
                    if (Ignore(b[i], emptyBottles) || !Unmatched(b, a, i))
                        continue;
                    string category = Category(b[i]);
                    int index = CategoryIndex(b, a, i, category, emptyBottles);
                    if (FindCategory(a, b, category, index, emptyBottles) == null)
                        writer.Add<object>(category, "only the second", null, null, index: index);
                }
        }

        private static string Category(ItemFeature feature) => feature == null ? "<null feature>"
            : string.IsNullOrEmpty(feature.category) ? feature.identifier : feature.category;

        private static bool Unmatched(List<ItemFeature> a, List<ItemFeature> b, int index)
        {
            int own = 0, other = 0;
            for (int i = 0; i <= index; i++)
                if (FeatureComparison.Equal(a[index], a[i]))
                    own++;
            if (b != null)
                foreach (ItemFeature feature in b)
                    if (FeatureComparison.Equal(a[index], feature))
                        other++;
            return a[index] == null || own > other;
        }

        private static int CategoryIndex(List<ItemFeature> a, List<ItemFeature> b, int before, string category,
            bool emptyBottles)
        {
            int index = 0;
            for (int i = 0; i < before; i++)
                if (!Ignore(a[i], emptyBottles) && Category(a[i]) == category && Unmatched(a, b, i))
                    index++;
            return index;
        }

        private static ItemFeature FindCategory(List<ItemFeature> a, List<ItemFeature> b, string category, int index,
            bool emptyBottles)
        {
            if (a != null)
                for (int i = 0; i < a.Count; i++)
                    if (!Ignore(a[i], emptyBottles) && Category(a[i]) == category
                        && Unmatched(a, b, i) && index-- == 0)
                        return a[i];
            return null;
        }

        internal static List<ItemFeature> Copies(List<ItemFeature> source)
        {
            List<ItemFeature> copies = new List<ItemFeature>();
            if (source == null)
                return copies;
            foreach (ItemFeature feature in source)
            {
                if (feature == null)
                    continue;
                copies.Add(FeatureComparison.Copy(feature));
            }
            return copies;
        }
    }
}
