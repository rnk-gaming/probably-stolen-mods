using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LocalMods;

namespace ShopkeepingSuite
{
    internal sealed class StandingStep
    {
        internal int Threshold, Rank;
        internal string Name = "", Description = "";
    }

    internal sealed class StandingChange
    {
        internal string Text, Description, FullDescription;
    }

    // These rules have no engine calls. In particular, penalties use the opposite boundary.
    internal static class StandingRules
    {
        internal static bool Active(double score, int threshold) => threshold < 0 ? score <= threshold
        : score >= threshold;
        internal static string Clean(string value)
        {
            var result = new StringBuilder();
            bool tag = false;
            foreach (char c in value ?? "")
            {
                if (c == '<')
                {
                    tag = true;
                    continue;
                }

                if (c == '>')
                {
                    tag = false;
                    continue;
                }

                if (!tag)
                    result.Append(char.IsWhiteSpace(c) ? ' ' : c);
            }

            return result.ToString().Trim();
        }

        internal static string Caption(string value)
        {
            string text = Clean(value);
            // Even 32 wide glyphs fit the 266-point paper line at caption size eight.
            return text.Length <= 32 ? text : text.Substring(0, 29) + "...";
        }

        internal static List<StandingChange> Changes(StandingView faction, double before, double after,
            IReadOnlyDictionary<string, string> labels)
        {
            string Text(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture,
            labels[key], args);
            var result = new List<StandingChange>();
            foreach (StandingStep step in faction.Steps)
            {
                bool was = Active(before, step.Threshold), active = Active(after, step.Threshold);
                if (was == active)
                    continue;
                string name = Clean(step.Name);
                if (faction.Id == "mod:dsi")
                    name = Text(TextKeys.StandingLevel, step.Rank) + (name.Length == 0 ? "" : ": " + name);
                else if (name.Length == 0)
                    name = Text(faction.Id == "mod:scavengers" ? TextKeys.StandingStep : TextKeys.StandingBonus,
                    step.Threshold);
                string key = step.Threshold < 0 ? (active ? TextKeys.StandingEffect : TextKeys.StandingNoEffect)
                    : (active ? TextKeys.StandingGained : TextKeys.StandingLost);
                result.Add(new StandingChange
                {
                    Text = Text(key, name),
                    Description = Caption(step.Description),
                    FullDescription = Clean(step.Description)
                });
            }

            return result;
        }

        private static IReadOnlyDictionary<string, string> labels;
        internal static void ClearLabels() => labels = null;
        internal static IReadOnlyDictionary<string, string> Labels() => labels ??= LabelKeys.ToDictionary(k => k, k
            => TextTable.Get(k, "{0}"));
        internal static readonly string[] LabelKeys =
        {
            TextKeys.StandingGained,
            TextKeys.StandingLost,
            TextKeys.StandingEffect,
            TextKeys.StandingNoEffect,
            TextKeys.StandingBonus,
            TextKeys.StandingStep,
            TextKeys.StandingLevel
        };
    }
}
