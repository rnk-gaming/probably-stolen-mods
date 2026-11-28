using System;
using System.Collections.Generic;
using System.Globalization;
using LocalMods;

namespace ShopkeepingSuite
{
    internal sealed class TabletPage
    {
        internal string Id, Faction, Caption;
        internal double Amount;
        internal string Text
        {
            get
            {
                if (Id == null)
                    return Caption;
                if (cachedText == null || cachedFaction != Faction || cachedAmount != Amount)
                {
                    cachedText = Faction + "\n" + Math.Round(Amount, 2,
                    MidpointRounding.AwayFromZero).ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                    cachedFaction = Faction;
                    cachedAmount = Amount;
                }

                return cachedText;
            }
        }

        private string cachedText, cachedFaction;
        private double cachedAmount;
    }

    internal struct TabletRectangle
    {
        internal double X, Y, Width, Height;
    }

    // No engine types or calls. Width and measure must use the same units.
    internal static class TabletRules
    {
        internal static List<TabletPage> InspectionPages(List<string> issues, Func<string, double> measure,
        double width)
        {
            if (issues == null)
                return new List<TabletPage>();
            // The heading always owns the first line. Subsequent pages contain two issue lines.
            var lines = new List<string>
            {
                TextTable.Get(issues.Count == 0 ? TextKeys.CounterfeitNoFaults : TextKeys.CounterfeitFaults)
            };
            lines.AddRange(Wrap(issues.Count == 0 ? TextTable.Get(TextKeys.CounterfeitSound) : string.Join(", ",
                issues), measure, width));
            return LinePages(lines);
        }

        internal static bool IsTablet(string name) => name == "negociation_tablet" || (name
            ?.EndsWith("_negociation_tablet", StringComparison.Ordinal) ?? false);
        internal static TabletRectangle Layout(double width, double height, double pivotX, double pivotY,
            double pixelsPerUnit, bool flipX, bool flipY)
        {
            if (width <= 0 || height <= 0 || pixelsPerUnit <= 0)
                throw new ArgumentOutOfRangeException(nameof(width));
            return new TabletRectangle
            {
                X = (714.5 * width / 960 - pivotX) / pixelsPerUnit * (flipX ? -1 : 1),
                Y = (334.5 * height / 540 - pivotY) / pixelsPerUnit * (flipY ? -1 : 1),
                Width = 67 * width / 960 / pixelsPerUnit,
                Height = 33 * height / 540 / pixelsPerUnit
            };
        }

        internal static List<TabletPage> Pages(string id, string faction, double amount,
            IEnumerable<string> crossed, Func<string, double> measure, double width)
        {
            if (measure == null || width <= 0)
                throw new ArgumentOutOfRangeException(nameof(width));
            var pages = new List<TabletPage>
            {
                new TabletPage
                {
                    Id = id,
                    Faction = StandingRules.Clean(faction),
                    Amount = amount
                }
            };
            foreach (string caption in crossed)
            {
                pages.AddRange(LinePages(Wrap(caption, measure, width)));
            }

            return pages;
        }

        private static List<TabletPage> LinePages(List<string> lines)
        {
            var pages = new List<TabletPage>();
            for (int i = 0; i < lines.Count; i += 2)
                pages.Add(new TabletPage { Caption = lines[i] + (i + 1 < lines.Count ? "\n" + lines[i + 1] : "") });
            return pages;
        }

        private static List<string> Wrap(string caption, Func<string, double> measure, double width)
        {
            if (measure == null || width <= 0)
                throw new ArgumentOutOfRangeException(nameof(width));
            var lines = new List<string>();
            string line = "";
            foreach (string word in StandingRules.Clean(caption).Split(new[] { ' ' },
                StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && measure(line + " " + word) <= width)
                {
                    line += " " + word;
                    continue;
                }

                if (line.Length > 0)
                {
                    lines.Add(line);
                    line = "";
                }

                // Split a word that is too wide; always make progress for a wide glyph.
                foreach (char c in word)
                {
                    if (line.Length > 0 && measure(line + c) > width)
                    {
                        lines.Add(line);
                        line = "";
                    }

                    line += c;
                }
            }

            if (line.Length > 0)
                lines.Add(line);
            return lines;
        }
    }
}
