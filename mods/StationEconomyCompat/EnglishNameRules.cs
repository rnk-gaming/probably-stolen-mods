using System;
using System.Text;

namespace StationEconomyCompat
{
    internal static class EnglishNameRules
    {
        // U+9A6C: default family name (Ma); U+6770 U+514B: default given name (Jake).
        internal const string DefaultSur = "\u9a6c", DefaultGiv = "\u6770\u514b";
        // U+8001: old; U+8001 U+677F: boss; U+7237: lord.
        // U+5148 U+751F: gentleman; U+4E1C U+5BB6: proprietor; U+59D3: is named; U+54E5: brother.
        internal const string Old = "\u8001", Boss = "\u8001\u677f", Lord = "\u7237",
            Gentleman = "\u5148\u751f", Proprietor = "\u4e1c\u5bb6", Named = "\u59d3", Brother = "\u54e5";
        internal static readonly string[] DefaultForms =
        {
            DefaultSur + DefaultGiv, DefaultSur + Boss, DefaultSur + Boss,
            DefaultSur + Boss, DefaultSur + Boss, Old + DefaultSur, Named + DefaultSur, DefaultSur + Brother
        };
        private static readonly string[] WrittenDefaultForms = CreateWrittenDefaultForms();
        internal static readonly string[] EnglishForms = { "Jake Ma", "Boss Ma", "Mr. Ma", "Old Ma", "Ma" };
        private static readonly string[] ChineseForms =
        {
            DefaultSur + DefaultGiv, DefaultSur + Boss, Old + DefaultSur, Named + DefaultSur,
            DefaultSur + Gentleman, DefaultSur + Brother, DefaultSur + Proprietor
        };

        internal static string ToDefault(string text, ShopkeeperNames names) => Normalise(text, names, DefaultForms);

        internal static string ToWrittenDefault(string text, ShopkeeperNames names)
            => Normalise(text, names, WrittenDefaultForms) ?? text;

        private static string Normalise(string text, ShopkeeperNames names, string[] forms)
        {
            string sur = names.Sur;
            if (text == null || string.IsNullOrEmpty(sur) || text.IndexOf(sur, StringComparison.Ordinal) < 0)
                return null;
            if (names.IsDefault && text.IndexOf(DefaultSur + Lord, StringComparison.Ordinal) < 0
                && text.IndexOf(DefaultSur + Gentleman, StringComparison.Ordinal) < 0
                && text.IndexOf(DefaultSur + Proprietor, StringComparison.Ordinal) < 0)
                return null;
            // Station Economy substitutes the same family-name/title match in the other direction.
            // Text alone cannot distinguish an ordinary word or another character sharing that name.
            return Replace(text, names.PlayerForms, forms, false);
        }

        private static string[] CreateWrittenDefaultForms()
        {
            var forms = (string[])DefaultForms.Clone();
            forms[3] = DefaultSur + Gentleman;
            forms[4] = DefaultSur + Proprietor;
            return forms;
        }

        // Choose the longest original form at each position. Inserted names are never
        // searched again: a player's name can itself contain one of the default forms.
        private static string Replace(string text, string[] from, string[] to, bool englishWords)
        {
            if (from.Length != to.Length)
                throw new InvalidOperationException("Matched name form lists must have the same length.");
            StringBuilder result = null;
            int copied = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int chosen = -1, length = 0;
                for (int k = 0; k < from.Length; k++)
                {
                    string key = from[k];
                    if (string.IsNullOrEmpty(key) || to[k] == null || key == to[k] || key.Length <= length
                        || key.Length > text.Length - i)
                        continue;
                    if (string.CompareOrdinal(text, i, key, 0, key.Length) != 0)
                        continue;
                    if (englishWords && ((i > 0 && Word(text[i - 1]))
                        || (i + key.Length < text.Length && Word(text[i + key.Length]))))
                        continue;
                    chosen = k;
                    length = key.Length;
                }
                if (chosen < 0)
                    continue;
                if (result == null)
                    result = new StringBuilder(text.Length);
                result.Append(text, copied, i - copied).Append(to[chosen]);
                i += length - 1;
                copied = i + 1;
            }
            return result == null ? null : result.Append(text, copied, text.Length - copied).ToString();
        }

        private static bool Word(char c) => char.IsLetterOrDigit(c) || c == '_'
            || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark
            || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.ConnectorPunctuation;

        internal static string ToPlayer(string english, ShopkeeperNames names)
        {
            if (english == null || string.IsNullOrEmpty(names.Sur)
                || english.IndexOf("Ma", StringComparison.Ordinal) < 0)
                return english;
            return Replace(english, EnglishForms, names.EnglishForms, true) ?? english;
        }

        internal static string RestoreChinese(string text, ShopkeeperNames names) => text == null || names.IsDefault
            ? text : Replace(text, ChineseForms, names.ChineseForms, false) ?? text;

        internal static bool Latin(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            foreach (char c in name)
                if (!char.IsLetter(c) || !(c <= '\u007f' || (c >= '\u00c0' && c <= '\u024f')
                    || (c >= '\u1e00' && c <= '\u1eff')))
                    return false;
            return true;
        }
    }
}
