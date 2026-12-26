using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace LocalMods
{
    // A literal substitution needs every row to survive parsing, including significant spaces.
    internal static class StrictTextTable
    {
        internal static string[] ReadResource(Assembly assembly, string name)
        {
            using (Stream stream = assembly.GetManifestResourceStream(name))
            {
                if (stream == null)
                    return null;
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true), false))
                    return reader.ReadToEnd().Split('\n');
            }
        }

        internal static Dictionary<string, string> Parse(IEnumerable<string> lines)
        {
            var validated = new List<string>();
            int number = 0;
            foreach (string raw in lines ?? Array.Empty<string>())
            {
                number++;
                string line = raw?.Trim().TrimStart('\uFEFF').TrimStart();
                if (string.IsNullOrEmpty(line) || line[0] == '#')
                    continue;
                int comma = line.IndexOf(',');
                if (comma < 1 || !Quoted(line.Substring(comma + 1).Trim()))
                    throw new FormatException("Invalid quoted table row on line " + number + ".");
                validated.Add(line);
            }

            // Use the same quote and newline decoding as the game's other text tables.
            Dictionary<string, string> rows = TextTable.Parse(validated);
            if (rows.Count != validated.Count)
                throw new FormatException("Duplicate key in the text table.");
            return rows;
        }

        private static bool Quoted(string value)
        {
            if (value.Length < 2 || value[0] != '"' || value[value.Length - 1] != '"')
                return false;
            for (int i = 1; i < value.Length - 1; i++)
                if (value[i] == '"' && (++i == value.Length - 1 || value[i] != '"'))
                    return false;
            return true;
        }
    }
}
