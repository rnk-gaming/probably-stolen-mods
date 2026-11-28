using System;
using System.Collections.Generic;
using System.Text;

namespace StationEconomyCompat
{
    internal static class EnglishTable
    {
        internal const string Header = "# Off the Books: Station Economy Compat, English additions";

        internal static string Build(IDictionary<string, string> rows, out int count)
        {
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
            var block = new StringBuilder(Header);
            count = 0;
            foreach (var line in lines)
            {
                if (last[line.Value] != line.Key)
                    continue;
                string value = ordered[line.Key];
                block.Append('\n').Append(Escape(line.Value)).Append('\t')
                    .Append(Escape(value.Substring(value.IndexOf('\u241e') + 1)));
                count++;
            }
            return block.ToString();
        }

        private static string Escape(string text) =>
            text.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\t", "\\t").Replace("\r", "\\r");
    }
}
