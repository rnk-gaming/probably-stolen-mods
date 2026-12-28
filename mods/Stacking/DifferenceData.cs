using System.Collections.Generic;

namespace Stacking
{
    // The reason still comes solely from UnitState.Difference. This second pass
    // reads only that reason's data and cannot make a merge decision.
    internal static class DifferenceData
    {
        internal static void Read(GameItem a, GameItem b, DifferenceDetail detail, ref DifferenceDetail.Writer writer,
            bool? ignoreBottleFeatures = null)
        {
            switch (detail.Reason)
            {
                case "contents":
                    return;
                case "item types":
                    bool typesEmpty = new EmptyBottlePair(a.state, b.state).Ignore;
                    Types(a.itemTypes, b.itemTypes, "only the first", typesEmpty, ref writer);
                    Types(b.itemTypes, a.itemTypes, "only the second", typesEmpty, ref writer);
                    return;
                case "price features":
                    Features.Describe(a.itemFeatures, b.itemFeatures, ref writer,
                        ignoreBottleFeatures ?? new EmptyBottlePair(a.state, b.state).Ignore);
                    return;
                case "name":
                    writer.Add(null, "name", a.name, b.name);
                    return;
                case "custom text":
                    writer.Add(null, "custom text", a.customText, b.customText);
                    return;
                case "description":
                    writer.Add(null, "description", a.shortDescription, b.shortDescription);
                    return;
                case "appearance":
                    writer.Add(null, "spritePath", a.spritePath, b.spritePath);
                    return;
                case "value":
                    Value("unitValue", a.unitValue, b.unitValue, ref writer);
                    Value("unitBaseValue", a.unitBaseValue, b.unitBaseValue, ref writer);
                    Value("lateUnitValue", a.lateUnitValue, b.lateUnitValue, ref writer);
                    Value("backupUnitValue", a.backupUnitValue, b.backupUnitValue, ref writer);
                    return;
                default:
                    Tags(a.state, b.state, detail.TagKey, ref writer);
                    return;
            }
        }

        private static void Value(string name, long a, long b, ref DifferenceDetail.Writer writer)
        {
            if (a != b)
                writer.Add(null, name, a, b);
        }

        private static void Types(List<string> a, List<string> b, string side, bool emptyBottles,
            ref DifferenceDetail.Writer writer)
        {
            if (a == null)
                return;
            for (int i = 0; i < a.Count; i++)
                if ((!emptyBottles || !Rules.BottleTypeKey(a[i]))
                    && (b == null || !b.Contains(a[i])) && a.IndexOf(a[i]) == i)
                    writer.Add<object>(side, a[i], null, null);
        }

        private static void Tags(TagSystem a, TagSystem b, string key, ref DifferenceDetail.Writer writer)
        {
            TagState first = EngineRules.ComparisonTag(a, key), second = EngineRules.ComparisonTag(b, key);
            if (first == null || second == null)
            {
                writer.Add(null, "tag status", first == null ? "missing or switched off" : "switched on",
                    second == null ? "missing or switched off" : "switched on");
                return;
            }
            TagValue("string", first.GetString(), second.GetString(), ref writer);
            TagValue("int", first.GetInt(), second.GetInt(), ref writer);
            TagValue("long", first.GetLong(), second.GetLong(), ref writer);
            TagValue("bool", first.GetBool(), second.GetBool(), ref writer);
            TagValue("float", first.GetFloat(), second.GetFloat(), ref writer);
            TagValue("double", first.GetDouble(), second.GetDouble(), ref writer);
        }

        private static void TagValue<T>(string name, T a, T b, ref DifferenceDetail.Writer writer)
        {
            if (!EqualityComparer<T>.Default.Equals(a, b))
                writer.Add(null, name, a, b);
        }
    }
}
