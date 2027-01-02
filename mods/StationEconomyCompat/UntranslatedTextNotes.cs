using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using StationEconomyCompat;

namespace LocalMods
{
    internal static partial class ReportNotes
    {
        private const int TextPairLimit = 200, TextCharacterLimit = 8000;
        private const int TextKeyLimit = 600;
        private const string TextSeparator = " => ";
        private static readonly Regex DigitRuns = new Regex(@"\d+(?:[,.]\d+)*");
        internal static Func<string> TextLocale = LocHelper.GetCurrentLocaleCode;

        internal static void RegisterWithTexts(ModManifest manifest)
        {
            try
            {
                if (string.IsNullOrEmpty(manifest?.ID))
                    return;
                string id = manifest.ID, version = manifest.ModVersion;
                Expose(id, () => ReadWithTexts(id, version));
            }
            catch (Exception)
            {
                // As in Register, an unavailable optional service must not stop initialisation.
            }
        }

        private static string ReadWithTexts(string id, string version)
        {
            // Read first so the shared fault summary includes a failed lookup in this report.
            string details = FaultGuard.Run("reading untranslated texts", ReadUntranslatedTexts, null, Bridge.Fault);
            string notes = Read(id, version, PhoneEnglishLabels.Refused, null);
            if (details == null)
                return notes;
            return FaultGuard.Run("adding untranslated texts", () => InsertTexts(notes, details), notes, Bridge.Fault);
        }

        private static string InsertTexts(string notes, string details)
        {
            // The shared reader puts stacks last. Keep table escapes for Bug-report's attachment cleaner.
            int stack = notes.IndexOf("\nStack ", StringComparison.Ordinal);
            int start = stack < 0 ? notes.Length : stack + 1;
            if (details.Length >= Limit - start || !notes.EndsWith("\n", StringComparison.Ordinal))
                return notes;
            return Finish(new StringBuilder(notes).Insert(start, details + "\n"));
        }

        private static string ReadUntranslatedTexts()
        {
            if (StationEconomyCompatMod.ReportUntranslatedTexts?.Value != true)
                return null;
            FieldInfo field = EnglishAdditions.FindCache();
            if (!EnglishAdditions.CacheFits(field))
                return null;
            MethodInfo lookup = EnglishNames.FindTranslate();
            if (!PatchShape.TranslatorFits(lookup) || lookup.DeclaringType != field.DeclaringType)
                return null;
            // The cache survives language changes, so this checks only the language when the report is made.
            if (TextLocale()?.StartsWith("en", StringComparison.OrdinalIgnoreCase) != true)
                return null;
            return field.GetValue(null) is Dictionary<string, string> cache ? UntranslatedTexts(cache) : null;
        }

        private static string UntranslatedTexts(Dictionary<string, string> cache)
        {
            // The cache includes labels from any mod or the game. It can hold a typed name shown in an ordinary
            // label, or a line whose second lookup showed it in English while the first answer stayed cached.
            var pairs = new List<KeyValuePair<string, string>>();
            foreach (var pair in cache)
            {
                if (pair.Key.Length <= TextKeyLimit && !pair.Key.Contains('\u200b')
                    && EnglishPreviewRules.HasChinese(pair.Key) && EnglishPreviewRules.HasChinese(pair.Value))
                    pairs.Add(pair);
            }
            return FormatTextPairs(pairs);
        }

        private static string FormatTextPairs(List<KeyValuePair<string, string>> pairs)
        {
            var echoedKeys = new HashSet<string>(StringComparer.Ordinal);
            var foldedKeys = new string[pairs.Count];
            for (int i = 0; i < pairs.Count; i++)
            {
                var pair = pairs[i];
                foldedKeys[i] = FoldDigits(pair.Key);
                if (pair.Key == pair.Value)
                    continue;
                string answer = FoldDigits(pair.Value);
                if (answer != foldedKeys[i])
                    echoedKeys.Add(answer);
            }

            var groups = new HashSet<string>(StringComparer.Ordinal);
            var lines = new StringBuilder();
            int shown = 0;
            // Station Economy adds cache entries in display order and only clears the cache as a whole.
            for (int i = pairs.Count - 1; i >= 0; i--)
            {
                var pair = pairs[i];
                string folded = foldedKeys[i];
                if (!groups.Add(folded) || shown == TextPairLimit || echoedKeys.Contains(folded))
                    continue;
                int space = TextCharacterLimit - lines.Length - TextSeparator.Length - 1;
                if (pair.Value.Length > space - pair.Key.Length)
                    continue;
                string key = EnglishTable.Escape(pair.Key), answer = EnglishTable.Escape(pair.Value);
                if (answer.Length > space - key.Length)
                    continue;
                lines.Append('\n');
                AppendSingleLine(lines, key);
                lines.Append(TextSeparator);
                AppendSingleLine(lines, answer);
                shown++;
            }
            return "Texts shown with Chinese left while the game is in English "
                + $"({pairs.Count} texts found, {groups.Count} different lines, {shown} shown)" + lines;
        }

        // Reserve the folding mark even in text that contains a literal NUL.
        private static string FoldDigits(string text) =>
            DigitRuns.Replace(text.Replace("\\", "\\\\").Replace("\0", "\\z"), "\0");

        private static void AppendSingleLine(StringBuilder details, string text)
        {
            foreach (char c in text)
                details.Append(char.IsControl(c) || c == '\u2028' || c == '\u2029' ? ' ' : c);
        }
    }
}
