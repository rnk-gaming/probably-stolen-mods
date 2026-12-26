using System;
using System.Collections.Generic;
using LocalMods;

namespace FarmStoryTweaks
{
    internal static class FlowerEnglishTable
    {
        private const string Resource = "FarmStoryTweaks.farm_story_english.csv";
        private const char Separator = '\u241e';

        internal static string[] Read() => StrictTextTable.ReadResource(typeof(FlowerEnglishTable).Assembly, Resource);

        internal static Dictionary<string, string> Parse(IEnumerable<string> lines)
        {
            var answers = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in StrictTextTable.Parse(lines))
            {
                string pair = row.Value;
                int split = pair.IndexOf(Separator);
                if (split <= 0 || split == pair.Length - 1 || pair.IndexOf(Separator, split + 1) >= 0)
                    throw new FormatException("Expected a Chinese and an English entry in Flower Spirit row "
                        + row.Key + ".");
                if (!answers.TryAdd(pair.Substring(0, split), pair.Substring(split + 1)))
                    throw new FormatException("Duplicate Chinese entry in Flower Spirit row " + row.Key + ".");
            }
            return answers;
        }
    }
}
