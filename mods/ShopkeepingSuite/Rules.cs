using System;
using System.Collections.Generic;
using LocalMods;

namespace ShopkeepingSuite
{
    internal enum MarkKind
    {
        None,
        SameKind,
        Stolen,
        Contraband,
        Inspection,
        Wanted,
        TooDear
    }

    internal sealed class ItemFacts
    {
        internal bool Outside, Same, Owned, Stolen, Contraband, Flaggable, Concealed, Security, Buyer;
        internal bool EngineColour = false;
        internal bool Preview;
        internal int Demand, Heat, Appraisal, InspectionCount, WantedCount, InsideDemand;
        internal string Level;
        internal bool AppraisalItem, Appraiser;
    }

    internal static class Rules
    {
        internal static bool CounterfeitVisible(bool enabled, bool aid, bool panelActive, bool hasItem,
        List<string> issues, bool checkActive) => enabled && aid && panelActive && hasItem && issues != null
            && !checkActive;
        internal static List<string> CounterfeitIssues(Func<string, bool> tag) => ReadIssueList(tag, (read, key)
            => read(key));
        internal static string CounterfeitHeading(string heading, string line)
        {
            if (line == null)
                return heading;
            string addition = "\n<size=80%>" + line + "</size>";
            return (heading ?? "").EndsWith(addition, StringComparison.Ordinal) ? heading : heading + addition;
        }

        internal static MarkKind Mark(ItemFacts f, Func<string, bool> on)
        {
            if (!on("enabled") || f == null || f.EngineColour)
                return MarkKind.None;
            if (f.Outside)
                return WantedOutside(f.Buyer, on) ? WantedMark(f, on) : MarkKind.None;
            if (on("mark_same_kind") && f.Same)
                return MarkKind.SameKind;
            if (on("mark_risk") && !f.Owned)
            {
                if (f.Stolen)
                    return MarkKind.Stolen;
                if (f.Contraband)
                    return MarkKind.Contraband;
            }

            if (on("mark_inspection") && f.Owned && f.Security && ((f.Flaggable && !f.Concealed)
                || f.InspectionCount > 0))
                return MarkKind.Inspection;
            MarkKind wanted = WantedMark(f, on);
            if (wanted != MarkKind.None)
                return wanted;
            if (on("mark_inspection") && f.Owned && f.Preview && !f.Security
                && (f.Flaggable && !f.Concealed || f.InspectionCount > 0))
                return MarkKind.Inspection;
            return MarkKind.None;
        }

        internal static bool WantedOutside(bool buyer, Func<string, bool> on) => buyer && on("enabled")
            && on("mark_wanted_outside") && on("wanted_data") && on("customer_data");

        private static MarkKind WantedMark(ItemFacts f, Func<string, bool> on)
        {
            if (on("mark_wanted") && f.Owned && f.Buyer)
            {
                if (f.Demand == 2)
                    return MarkKind.Wanted;
                if (f.Demand == 1)
                    return MarkKind.TooDear;
                if (on("mark_wanted_inside"))
                {
                    if (f.InsideDemand == 2)
                        return MarkKind.Wanted;
                    if (f.InsideDemand == 1)
                        return MarkKind.TooDear;
                }
            }

            return MarkKind.None;
        }

        internal static bool Inspection(bool flaggable, bool behindLock, bool hidden, bool locked) => flaggable
            && !behindLock && !hidden && !locked;
        internal static List<string> Tooltip(ItemFacts f, Func<string, bool> on)
        {
            var result = new List<string>();
            if (!on("enabled") || f.Outside && !WantedOutside(f.Buyer, on))
                return result;
            if (on("tooltip_wanted") && f.Owned && f.Buyer && f.Demand > 0)
                result.Add(TextTable.Get(f.Demand == 2 ? TextKeys.Wanted : TextKeys.TooDear));
            if (on("tooltip_wanted") && on("mark_wanted") && on("mark_wanted_inside") && f.Owned && f.Buyer
                && f.WantedCount > 0)
                result.Add(TextTable.Get(TextKeys.WantedInside, f.WantedCount));
            if (f.Outside)
                return result;
            if (on("tooltip_risk") && !f.Owned)
            {
                if (f.Stolen)
                    result.Add(TextTable.Get(TextKeys.Stolen, f.Heat));
                if (f.Contraband && f.Level != "CONTRABAND_LEVEL_NONE")
                    result.Add(string.IsNullOrEmpty(f.Level) ? TextTable.Get(TextKeys.ContrabandPlain)
                    : TextTable.Get(TextKeys.Contraband, f.Level.Replace("CONTRABAND_LEVEL_", "").ToLowerInvariant()));
            }

            if (on("tooltip_risk") && on("mark_inspection") && f.Owned && (f.Security || f.Preview)
                && f.InspectionCount > 0)
                result.Add(TextTable.Get(TextKeys.InspectionInside, f.InspectionCount));
            if (on("tooltip_appraisal") && f.AppraisalItem && f.Appraiser && f.Appraisal > 0)
                result.Add(TextTable.Get(TextKeys.Worth, f.Appraisal));
            return result;
        }

        internal static string Readable(string id, string prefix)
        {
            string text = (id ?? "");
            if (text.StartsWith(prefix, StringComparison.Ordinal))
                text = text.Substring(prefix.Length);
            text = text.Replace('_', ' ').ToLowerInvariant();
            return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        internal static string Intent(string intent)
        {
            return intent switch
            {
                "BUY" => TextTable.Get(TextKeys.IntentBuy),
                "SELL" => TextTable.Get(TextKeys.IntentSell),
                "SELLNBUY" => TextTable.Get(TextKeys.IntentSellnbuy),
                "INSPECTION" => TextTable.Get(TextKeys.IntentInspection),
                "APPRAISAL_SERVICE" => TextTable.Get(TextKeys.IntentAppraisal),
                _ => Readable(intent, "")
            };
        }

        internal static HashSet<GameItem> Containers(IEnumerable<GameItem> items, GameItem dragged, Func<GameItem,
            bool> owned, Func<GameItem, IEnumerable<GameItem>> contents)
        {
            var result = new HashSet<GameItem>();
            if (dragged == null || string.IsNullOrEmpty(dragged.identifier))
                return result;
            foreach (GameItem item in items)
            {
                if (item == null || ReferenceEquals(item, dragged) || !owned(item))
                    continue;
                foreach (GameItem child in contents(item))
                    if (child != null && child.identifier == dragged.identifier)
                    {
                        result.Add(item);
                        break;
                    }
            }

            return result;
        }

        // The game's counterfeit checks use one category tag and five issue tags per item kind.
        private static readonly (string Kind, (string Tag, string Label)[] Issues)[] counterfeitKinds =
        {
            ("INS_INJECTOR_TAG", new[] { ("ISSUE_INDICATOR", TextKeys.CounterfeitIndicator), ("ISSUE_LABEL",
            TextKeys.CounterfeitLabel), ("ISSUE_SERIAL", TextKeys.CounterfeitSerial), ("ISSUE_BODY",
                TextKeys.CounterfeitBody), ("ISSUE_COLOR", TextKeys.CounterfeitColor) }),
            ("CIGARETTE_TAG", new[] { ("CIGARETTE_LETTERING_ISSUE", TextKeys.CounterfeitLettering),
                ("CIGARETTE_COLOR_ISSUE", TextKeys.CounterfeitColor), ("CIGARETTE_SEAL_ISSUE",
                TextKeys.CounterfeitSeal), ("CIGARETTE_LOGO_ISSUE", TextKeys.CounterfeitLogo),
                    ("CIGARETTE_BOX_ISSUE", TextKeys.CounterfeitBox) }),
            ("FOOD_STAMP_TAG", new[] { ("STAMP_LETTERING_ISSUE", TextKeys.CounterfeitLettering),
                ("STAMP_LOGO_ISSUE", TextKeys.CounterfeitLogo), ("STAMP_SEAL_ISSUE", TextKeys.CounterfeitSeal),
                ("STAMP_AMOUNT_ISSUE", TextKeys.CounterfeitAmount), ("STAMP_CHIP_ISSUE", TextKeys.CounterfeitChip) })
        };
        private static List<string> ReadIssueList<T>(T item, Func<T, string, bool> tag)
        {
            foreach (var kind in counterfeitKinds)
            {
                if (!tag(item, kind.Kind))
                    continue;
                var result = new List<string>();
                foreach (var issue in kind.Issues)
                    if (tag(item, issue.Tag))
                        result.Add(TextTable.Get(issue.Label));
                return result;
            }

            return null;
        }

        internal static List<string> ItemCounterfeitIssues(GameItem item) => ReadIssueList(item, Marks.Tag);
        internal static string CounterfeitLine(List<string> issues) => issues == null ? null
            : TextTable.Get(TextKeys.CounterfeitLine, issues.Count == 0 ? TextTable.Get(TextKeys.CounterfeitSound)
            : string.Join(", ", issues));
    }
}
