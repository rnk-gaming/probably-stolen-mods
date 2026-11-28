using System;
using System.Collections.Generic;
using System.Text;

namespace LocalMods
{
    // Ordinal key|base64(UTF-16LE code units) LF rows. Structural errors freeze the
    // whole record; item decode failures belong to RecordSlot, not this codec.
    internal static class RecordText
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        // Explicit code units preserve opaque item strings, including lone surrogates.
        // '~' cannot occur in base64 and distinguishes null from an empty string.
        internal static string Escape(string value)
        {
            if (value == null)
                return "~";
            byte[] bytes = new byte[checked(value.Length * 2)];
            for (int i = 0; i < value.Length; i++)
            {
                bytes[2 * i] = (byte)value[i];
                bytes[2 * i + 1] = (byte)(value[i] >> 8);
            }
            return Convert.ToBase64String(bytes);
        }

        internal static string Unescape(string value)
        {
            if (value == "~")
                return null;
            byte[] bytes = Convert.FromBase64String(value);
            if (bytes.Length % 2 != 0)
                throw new FormatException("Invalid UTF-16 code units.");
            char[] chars = new char[bytes.Length / 2];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = (char)(bytes[2 * i] | bytes[2 * i + 1] << 8);
            return new string(chars);
        }

        internal static string LegacyUnescape(string value) => Utf8.GetString(Convert.FromBase64String(value));

        internal static string Pack(Dictionary<string, string> fields)
        {
            var keys = new List<string>(fields.Keys);
            keys.Sort(StringComparer.Ordinal);
            var result = new StringBuilder();
            foreach (string key in keys)
            {
                if (string.IsNullOrEmpty(key) || key.IndexOfAny(new[] { '|', '\r', '\n' }) >= 0)
                    throw new FormatException("Invalid field key.");
                result.Append(key).Append('|').Append(Escape(fields[key])).Append('\n');
            }
            return result.ToString();
        }

        internal static Dictionary<string, string> Unpack(string text, bool legacy = false)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] rows = text.Split('\n');
            for (int i = 0; i < rows.Length; i++)
            {
                if (i == rows.Length - 1 && rows[i].Length == 0)
                    break;
                int end = rows[i].IndexOf('|');
                if (end <= 0)
                    throw new FormatException("Invalid record row.");
                fields.Add(rows[i].Substring(0, end), legacy
                    ? LegacyUnescape(rows[i].Substring(end + 1)) : Unescape(rows[i].Substring(end + 1)));
            }
            return fields;
        }
    }
}
