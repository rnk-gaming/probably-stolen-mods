using System;
using System.Collections.Generic;
using System.Text;

namespace StationEconomyCompat
{
    internal static class EnglishTable
    {
        internal const string Header = "# Off the Books: Station Economy Compat, English additions";
        internal const string OverrideHeader = "# Off the Books: Station Economy Compat, English overrides";

        internal static string Build(IDictionary<string, string> rows, out int count) =>
            BuildBlock(rows, Header, out count);

        internal static string BuildOverrides(IDictionary<string, string> rows, out int count) =>
            BuildBlock(rows, OverrideHeader, out count);

        private static string BuildBlock(IDictionary<string, string> rows, string header, out int count)
        {
            var block = new StringBuilder(header);
            Append(block, Lines(rows), null, out count);
            return block.ToString();
        }

        internal static string BuildAdditional(IDictionary<string, string> rows,
            IDictionary<string, string> firstRows, out int count)
        {
            var existing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in Lines(firstRows))
                existing.Add(line.Key);
            var block = new StringBuilder();
            Append(block, Lines(rows), existing, out count);
            return block.ToString();
        }

        private static IEnumerable<KeyValuePair<string, string>> Lines(IDictionary<string, string> rows)
        {
            if (rows == null || rows.Count == 0)
                yield break;
            var ordered = new SortedDictionary<string, string>(rows, StringComparer.Ordinal);
            var last = new Dictionary<string, string>(StringComparer.Ordinal);
            var lines = new List<KeyValuePair<string, string>>();
            foreach (var row in ordered)
            {
                string value = row.Value;
                int separator = value == null ? -1 : value.IndexOf('\u241e');
                if (separator <= 0)
                    continue;
                string chinese = value.Substring(0, separator);
                if (chinese[0] == '#' || string.IsNullOrWhiteSpace(value.Substring(separator + 1)))
                    continue;
                if (!EnglishPreviewRules.HasChinese(chinese))
                    continue;
                last[chinese] = row.Key;
                lines.Add(new KeyValuePair<string, string>(row.Key, chinese));
            }
            foreach (var line in lines)
            {
                if (last[line.Value] != line.Key)
                    continue;
                string value = ordered[line.Key];
                yield return new KeyValuePair<string, string>(line.Value,
                    value.Substring(value.IndexOf('\u241e') + 1));
            }
        }

        private static void Append(StringBuilder block, IEnumerable<KeyValuePair<string, string>> lines,
            HashSet<string> existing, out int count)
        {
            count = 0;
            foreach (var line in lines)
                if (existing == null || !existing.Contains(line.Key))
                {
                    block.Append('\n').Append(Escape(line.Key)).Append('\t').Append(Escape(line.Value));
                    count++;
                }
        }

        internal static string Escape(string text) =>
            text.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\t", "\\t").Replace("\r", "\\r");
    }
}
