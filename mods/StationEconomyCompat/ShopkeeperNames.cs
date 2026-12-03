using System;

namespace StationEconomyCompat
{
    internal sealed class ShopkeeperNames
    {
        internal readonly string Sur;
        private readonly string given, fullName;
        internal readonly bool IsDefault;
        internal readonly string[] PlayerForms, EnglishForms, ChineseForms;

        internal ShopkeeperNames(string sur, string giv, string full)
        {
            Sur = sur;
            given = giv;
            fullName = full;
            IsDefault = sur == EnglishNameRules.DefaultSur && giv == EnglishNameRules.DefaultGiv;
            string fullKey = !string.IsNullOrEmpty(giv) && full != null && full.Length > (sur?.Length ?? 0)
                && full.IndexOf(giv, StringComparison.Ordinal) >= 0 ? full : null;
            PlayerForms = new[] { fullKey, sur + EnglishNameRules.Boss, sur + EnglishNameRules.Lord,
                sur + EnglishNameRules.Gentleman, sur + EnglishNameRules.Proprietor, EnglishNameRules.Old + sur,
                EnglishNameRules.Named + sur, sur + EnglishNameRules.Brother };
            bool defaultSur = sur == EnglishNameRules.DefaultSur, defaultGiv = giv == EnglishNameRules.DefaultGiv;
            string surE = defaultSur ? "Ma" : sur, givE = defaultGiv ? "Jake" : giv;
            bool latinSur = EnglishNameRules.Latin(sur), latinGiv = EnglishNameRules.Latin(giv);
            string englishFull = string.IsNullOrEmpty(giv) ? surE
                : !defaultSur && !defaultGiv && !latinSur && !latinGiv ? sur + giv : givE + " " + surE;
            EnglishForms = new[] { englishFull, "Boss " + surE, "Mr. " + surE, "Old " + surE, surE };
            ChineseForms = new[] { full, sur + EnglishNameRules.Boss, EnglishNameRules.Old + sur,
                EnglishNameRules.Named + sur, sur + EnglishNameRules.Gentleman, sur + EnglishNameRules.Brother,
                sur + EnglishNameRules.Proprietor };
        }

        internal bool Matches(string sur, string giv, string full) => Sur == sur && given == giv && fullName == full;
    }

    // Each nested translation keeps its own immutable name snapshot until its postfix.
    internal sealed class NameTranslationState
    {
        internal readonly ShopkeeperNames Names;
        internal readonly string Original, Normalised;

        internal NameTranslationState(ShopkeeperNames names, string original, string normalised)
        {
            Names = names;
            Original = original;
            Normalised = normalised;
        }
    }
}
