using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LocalMods;

namespace Stacking
{
    internal static class StackRefusalDetail
    {
        internal static (string Text, string Key) Describe(GameItem a, GameItem b)
        {
            string kind = RuleReason(a, b);
            if (kind != null)
                return (kind, kind);
            var differences = new List<(string Text, string Key)>();
            if (DifferentUses(a, b))
            {
                string text = TextTable.Get(TextKeys.StackDifferentUses, Rules.UsesLeft(a), Rules.UsesLeft(b));
                if (text == TextKeys.StackDifferentUses)
                    text = $"{Rules.DifferentUses} ({Rules.UsesLeft(a)} vs {Rules.UsesLeft(b)})";
                differences.Add((text, Rules.DifferentUses));
            }
            bool own = Runtime.Own;
            // The bridge also compares complete unit state for weapons and full packs.
            if (own || WeaponStacks.IsWeapon(a) || WeaponStacks.IsWeapon(b)
                || (PackedMaterials.IsPack(a) && PackedMaterials.IsPack(b)
                && PackedMaterials.CanStack(a) && PackedMaterials.CanStack(b)))
                OwnDifferences(a, b, differences);
            if (!own)
            {
                Bridge.DescribeEconomyTags(a, b, differences);
                CompareList(differences, "types", a.itemTypes, b.itemTypes);
                CompareList(differences, "features", a.itemFeatures?.Select(feature => feature?.identifier),
                    b.itemFeatures?.Select(feature => feature?.identifier));
                if (Bridge.ComparesGourdFeatures(a) && !Features.Same(a.itemFeatures, b.itemFeatures))
                    AddFeatures(a, b, differences, false);
            }
            Compare(differences, "name", a.name, b.name);
            Compare(differences, "custom text", a.customText ?? "", b.customText ?? "");
            Compare(differences, "base value", a.unitBaseValue, b.unitBaseValue);
            bool ownedA = GeneralHelper.IsItemOwned(a), ownedB = GeneralHelper.IsItemOwned(b);
            if (ownedA != ownedB)
                Add(differences, $"ownership {Ownership(ownedA)} vs {Ownership(ownedB)}");
            else if (own && !ownedA)
                Add(differences, Ownership(false));
            if ((own ? GameShape.SellerMarksReady : Bridge.EconomyChecksFakes)
                && (Features.PossibleFake(a) || Features.PossibleFake(b)))
                Add(differences, Rules.FakeReason);

            if (differences.Count == 0)
                Add(differences, "no difference found in tags, types, features, name or value");
            return (string.Join("; ", differences.Select(part => part.Text).Distinct()),
                string.Join("; ", differences.Select(part => part.Key ?? part.Text).Distinct()));
        }

        internal static string RuleReason(GameItem a, GameItem b)
        {
            bool economy = Runtime.Mode == StackMode.Economy;
            if ((Runtime.Own || (economy && AppraisalGuard.Installed)) && AppraisalGuard.KeepsApart(a, b))
                return "for appraisal";
            if (Rules.NightRunSpends(a) || Rules.NightRunSpends(b))
                return "Night Run spends its uses";
            string weapon = WeaponStacks.Refusal(a) ?? WeaponStacks.Refusal(b);
            if (weapon != null)
                return weapon;
            return economy && (Rules.EconomyUseCountRefusal(a) == Rules.Container
                || Rules.EconomyUseCountRefusal(b) == Rules.Container) ? Rules.Container : null;
        }

        private static void OwnDifferences(GameItem a, GameItem b, List<(string Text, string Key)> differences)
        {
            var left = new UnitState(a, false);
            var right = new UnitState(b, false);
            var bottles = new EmptyBottlePair(left.State, right.State);
            foreach (string key in TagKeys(a, b))
            {
                TagState first = EngineRules.ComparisonTag(left.State, key);
                TagState second = EngineRules.ComparisonTag(right.State, key);
                if (EngineRules.TagDiffers(left, right, key, first, second, ref bottles))
                    AddTag(differences, key, a, b, first, second, first != null, second != null);
            }
            if (left.Contents || right.Contents)
                Add(differences, "contents");
            if (left.TypesDiffer(right, ref bottles))
                Add(differences, "types: " + DifferenceDetail.Capture(a, b, "item types").Format());
            if (left.FeaturesDiffer(right, ref bottles))
                AddFeatures(a, b, differences, bottles.Ignore);
            Compare(differences, "description", a.shortDescription, b.shortDescription);
            Compare(differences, "appearance sprite", a.spritePath, b.spritePath);
            if (!SplitLook.SameShape(a.shape, b.shape))
                Add(differences, "appearance shape differs");
            Compare(differences, "unitValue", a.unitValue, b.unitValue);
            Compare(differences, "lateUnitValue", a.lateUnitValue, b.lateUnitValue);
            Compare(differences, "backupUnitValue", a.backupUnitValue, b.backupUnitValue);
        }

        private static void AddFeatures(GameItem a, GameItem b, List<(string Text, string Key)> differences,
            bool ignoreBottleFeatures)
        {
            string detail = DifferenceDetail.Capture(a, b, "price features", ignoreBottleFeatures).Format();
            Add(differences, detail.Length == 0 ? "features differ" : "features: " + detail);
        }

        internal static void EconomyTags(GameItem a, GameItem b, List<(string Text, string Key)> differences)
        {
            Dictionary<string, TagState> left = a.state?.dict, right = b.state?.dict;
            foreach (string key in TagKeys(a, b))
            {
                if (key == Rules.PinTag || (Bridge.StampInstalled && Rules.FittedMark(key)))
                    continue;
                TagState first = null, second = null;
                bool hasFirst = left != null && left.TryGetValue(key, out first);
                bool hasSecond = right != null && right.TryGetValue(key, out second);
                if (hasFirst == hasSecond && EngineRules.SameTag(first, second))
                    continue;
                // Economy averages calories when both items carry the tag in the same state.
                if (key == "CALORIE_VALUE_TAG" && first != null && second != null
                    && first.IsEnabled() == second.IsEnabled())
                    continue;
                if (Bridge.EconomyCosmetic?.Invoke(key) ?? key == "BOUGHT_PRICE_TAG")
                    continue;
                AddTag(differences, key, a, b, first, second, hasFirst, hasSecond);
            }
        }

        private static IEnumerable<string> TagKeys(GameItem a, GameItem b)
        {
            var keys = new SortedSet<string>(StringComparer.Ordinal);
            if (a.state?.dict != null)
                keys.UnionWith(a.state.dict.Keys);
            if (b.state?.dict != null)
                keys.UnionWith(b.state.dict.Keys);
            return keys;
        }

        private static void AddTag(List<(string Text, string Key)> differences, string key, GameItem a, GameItem b,
            TagState first, TagState second, bool hasFirst, bool hasSecond)
        {
            if (key == Rules.UsesLeftTag && DifferentUses(a, b))
                return;
            string name = "tag " + Escape(key);
            if (!hasSecond)
                differences.Add((name + OnlyOn(a, b), name + " only on first item"));
            else if (!hasFirst)
                differences.Add((name + OnlyOn(b, a), name + " only on second item"));
            else
                CompareTag(differences, name, first, second);
        }

        private static bool DifferentUses(GameItem a, GameItem b) =>
            Rules.HasUseCount(a) && Rules.HasUseCount(b) && Rules.UsesLeft(a) != Rules.UsesLeft(b);

        private static void CompareTag(List<(string Text, string Key)> differences, string name, TagState a, TagState b)
        {
            if (ReferenceEquals(a, b))
                return;
            if (a == null || b == null || a.IsEnabled() != b.IsEnabled())
                Add(differences, $"{name} {TagStatus(a)} vs {TagStatus(b)}");
            if (a == null || b == null)
                return;

            Compare(differences, name + " int", a.GetInt(), b.GetInt());
            Compare(differences, name + " float", a.GetFloat(), b.GetFloat());
            Compare(differences, name + " long", a.GetLong(), b.GetLong());
            Compare(differences, name + " double", a.GetDouble(), b.GetDouble());
            Compare(differences, name + " bool", a.GetBool(), b.GetBool());
            Compare(differences, name + " string", a.GetString(), b.GetString());
        }

        private static void Add(List<(string Text, string Key)> differences, string text) =>
            differences.Add((text, null));

        private static void Compare<T>(List<(string Text, string Key)> differences, string name, T a, T b)
        {
            if (!EqualityComparer<T>.Default.Equals(a, b))
                Add(differences, $"{name} {Show(a)} vs {Show(b)}");
        }

        private static void CompareList(List<(string Text, string Key)> differences, string name, IEnumerable<string> a,
            IEnumerable<string> b)
        {
            if (ReferenceEquals(a, b) || (a != null && b != null && a.SequenceEqual(b)))
                return;
            Add(differences, $"{name} {ShowList(a)} vs {ShowList(b)}");
        }

        private static string OnlyOn(GameItem item, GameItem other) =>
            $" only on {ItemLabel(item)}, missing from {ItemLabel(other)}";

        private static string ItemLabel(GameItem item) =>
            FormattableString.Invariant($"item #{item.uniqueId} (count {item.unitCount})");

        private static string TagStatus(TagState tag) =>
            tag == null ? "<null>" : tag.IsEnabled() ? "switched on" : "switched off";

        private static string Ownership(bool owned) => owned ? "owned" : "not owned";

        private static string ShowList(IEnumerable<string> values) =>
            values == null ? "<null>" : "[" + string.Join(", ", values.Select(Show)) + "]";

        private static string Show(object value) => value switch
        {
            null => "<null>",
            string text => "\"" + Escape(text).Replace("\"", "\\\"") + "\"",
            float number => number.ToString("R", CultureInfo.InvariantCulture),
            double number => number.ToString("R", CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };

        internal static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\r", "\\r")
            .Replace("\n", "\\n").Replace("\t", "\\t");
    }
}
