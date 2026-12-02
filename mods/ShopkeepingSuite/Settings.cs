using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShopkeepingSuite
{
    internal static class Settings
    {
        internal static readonly (string Key, string Label, string Tip)[] Options =
        {
            ("enabled", TextKeys.EnabledLabel, TextKeys.EnabledDescription),
            ("hands_home", TextKeys.HandsHomeLabel, TextKeys.HandsHomeDescription),
            ("fill_from_container", TextKeys.FillFromContainerLabel, TextKeys.FillFromContainerDescription),
            ("mark_same_kind", TextKeys.MarkSameKindLabel, TextKeys.MarkSameKindDescription),
            ("mark_risk", TextKeys.MarkRiskLabel, TextKeys.MarkRiskDescription),
            ("mark_inspection", TextKeys.MarkInspectionLabel, TextKeys.MarkInspectionDescription),
            ("search_preview_button", TextKeys.SearchPreviewButtonLabel, TextKeys.SearchPreviewButtonDescription),
            ("inspection_lamp", TextKeys.InspectionLampLabel, TextKeys.InspectionLampDescription),
            ("mark_wanted", TextKeys.MarkWantedLabel, TextKeys.MarkWantedDescription),
            ("mark_wanted_inside", TextKeys.MarkWantedInsideLabel, TextKeys.MarkWantedInsideDescription),
            ("mark_wanted_outside", TextKeys.MarkWantedOutsideLabel, TextKeys.MarkWantedOutsideDescription),
            ("mark_price", TextKeys.MarkPriceLabel, TextKeys.MarkPriceDescription),
            ("tooltip_price", TextKeys.TooltipPriceLabel, TextKeys.TooltipPriceDescription),
            ("tooltip_wanted", TextKeys.TooltipWantedLabel, TextKeys.TooltipWantedDescription),
            ("tooltip_risk", TextKeys.TooltipRiskLabel, TextKeys.TooltipRiskDescription),
            ("tooltip_appraisal", TextKeys.TooltipAppraisalLabel, TextKeys.TooltipAppraisalDescription),
            ("appraisal_fill", TextKeys.AppraisalFillLabel, TextKeys.AppraisalFillDescription),
            ("certificate_first", TextKeys.CertificateFirstLabel, TextKeys.CertificateFirstDescription),
            ("counterfeit_check", TextKeys.CounterfeitCheckLabel, TextKeys.CounterfeitCheckDescription),
            ("reputation_feed", TextKeys.ReputationFeedLabel, TextKeys.ReputationFeedDescription),
            ("tablet_feed", TextKeys.TabletFeedLabel, TextKeys.TabletFeedDescription),
            ("standing_tally", TextKeys.StandingTallyLabel, TextKeys.StandingTallyDescription),
            ("ledger", TextKeys.LedgerLabel, TextKeys.LedgerDescription),
            ("window", TextKeys.WindowLabel, TextKeys.WindowDescription),
            ("paper_window", TextKeys.PaperWindowLabel, TextKeys.PaperWindowDescription),
            ("ledger_at_closing", TextKeys.LedgerAtClosingLabel, TextKeys.LedgerAtClosingDescription),
        };
        internal static readonly string[] Keys = Array.ConvertAll(Options, option => option.Key);
        internal static readonly string[] PriceKeys =
        {
            "mark_price",
            "tooltip_price",
            "price_margin",
            "price_margin_strong"
        };
        internal static readonly Dictionary<string, ConfigEntry<bool>> Entries = new Dictionary<string,
            ConfigEntry<bool>>();
        internal static readonly HashSet<string> Disabled = new HashSet<string>();
        internal static ConfigEntry<string> Key;
        internal static ConfigEntry<int> MarkSize;
        internal static ConfigEntry<int> LampXEntry, LampYEntry;
        internal static Func<int> LampX = () => LampXEntry?.Value ?? -244;
        internal static Func<int> LampY = () => LampYEntry?.Value ?? 11;
        internal static ConfigEntry<int> PriceMarginEntry, PriceMarginStrongEntry;
        internal static Func<int> PriceMargin = () => PriceMarginEntry?.Value ?? 5;
        internal static Func<int> PriceMarginStrong = () => PriceMarginStrongEntry?.Value ?? 20;
        internal static Func<int> Size = () => MarkSize?.Value ?? 2;
        internal static Func<string, bool> Get = key => !Entries.TryGetValue(key, out var entry) || entry.Value;
        internal static bool On(string key) => !Disabled.Contains(key) && Get(key);
        internal static KeyCode ParseKey(string text) => Enum.TryParse(text, out KeyCode key)
            && Enum.IsDefined(typeof(KeyCode), key) && key != UnityEngine.KeyCode.None ? key : UnityEngine.KeyCode.F6;
        internal static KeyCode KeyCode()
        {
            string text = Key?.Value;
            if (text != cachedKey)
            {
                cachedKeyCode = ParseKey(text);
                cachedKey = text;
            }

            return cachedKeyCode;
        }

        private static string cachedKey;
        private static UnityEngine.KeyCode cachedKeyCode = UnityEngine.KeyCode.F6;
        internal static readonly Func<string, bool> RuleEnabled = On;
    }
}
