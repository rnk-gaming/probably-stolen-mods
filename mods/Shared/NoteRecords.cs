using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LocalMods
{
    internal static partial class ReportNotes
    {
        static partial void CountNotes(string id, Action<string, int> add)
        {
            string text = ModHelper.GetModData(id, Notes.DataKey);
            if (!string.IsNullOrEmpty(text))
                add("counter notes", NoteRecords.Parse(text).Count);
        }
    }

    internal static class NoteRecords
    {
        // One line commits a combined note together; accept the earlier newline form too.
        internal static Dictionary<string, NoteRecord> Parse(string text)
        {
            var records = new Dictionary<string, NoteRecord>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text))
                return records;
            foreach (string row in text.Split(new[] { ';', '\n' }))
            {
                string[] parts = row.Split('|');
                if (parts.Length != 3
                    || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int count)
                    || count < 1
                    || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int day))
                    throw new FormatException("Invalid saved note record.");
                string id = Encoding.UTF8.GetString(Convert.FromBase64String(parts[0]));
                if (string.IsNullOrEmpty(id))
                    throw new FormatException("Empty saved note id.");
                records.Add(id, new NoteRecord(count, day));
            }
            return records;
        }

        internal static string Serialise(Dictionary<string, NoteRecord> records)
        {
            var rows = new List<string>();
            foreach (var pair in records)
                rows.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(pair.Key)) + "|"
                    + pair.Value.Count.ToString(CultureInfo.InvariantCulture) + "|"
                    + pair.Value.LastDay.ToString(CultureInfo.InvariantCulture));
            return string.Join(";", rows);
        }
    }
}
