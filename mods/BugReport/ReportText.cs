using System;
using System.Collections.Generic;
using System.Globalization;
using LocalMods;

namespace BugReport
{
    // Resolve and test formats on the game thread before copying any of them to a worker.
    internal static class ReportText
    {
        private static readonly Dictionary<string, string> formats = new();

        internal static void Start(Action<string, Exception> fault)
        {
            formats.Clear();
            foreach (var row in TextTable.Parse(TextTable.Lines(TextTable.English)))
            {
                if (!row.Value.Contains("{"))
                    continue;
                string candidate = TextTable.Get(row.Key);
                try
                {
                    int count = 0;
                    while (row.Value.Contains("{" + count + "}"))
                        count++;
                    var markers = new object[count];
                    for (int i = 0; i < count; i++)
                        markers[i] = "{" + i + "}";
                    // The table uses plain numbered holes only. Reject missing arguments and format specifiers.
                    string trial = string.Format(CultureInfo.InvariantCulture, candidate, markers);
                    foreach (string marker in markers)
                        if (!trial.Contains(marker))
                            throw new FormatException("Missing " + marker);
                    if (trial != candidate)
                        throw new FormatException("Expected plain numbered placeholders.");
                    formats[row.Key] = candidate;
                }
                catch (FormatException error)
                {
                    formats[row.Key] = row.Value;
                    fault("formatting " + row.Key, error);
                }
            }
        }

        internal static string Get(string key, params object[] args)
        {
            if (!formats.TryGetValue(key, out string format))
                return TextTable.Get(key, args);
            return args.Length == 0 ? format : string.Format(CultureInfo.InvariantCulture, format, args);
        }
    }
}
