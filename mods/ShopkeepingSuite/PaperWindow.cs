using System;
using System.Collections.Generic;
using System.Globalization;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static partial class PaperWindow
    {
        internal const string HeadingId = "heading", HintId = "reopen_hint", StampId = "closed_stamp",
        ClosedLabelId = "closed_label";
        internal const string PreviewButtonId = "preview_button", PreviewLabelId = "preview_label";
        private static string Escape(string value) => (value ?? "").Replace("<", "\u2039").Replace(">", "\u203a");
        internal static string Fit(string value, bool wide)
        {
            value = (value ?? "").Replace('\r', ' ').Replace('\n', ' ');
            float width = wide ? 142 : 196;
            float size = PaperRules.LabelSize(value, width);
            return "<size=" + size.ToString("0.###", CultureInfo.InvariantCulture) + ">"
                + Escape(PaperRules.Label(value, width)) + "</size>";
        }

        private static string Colour(string text) => "<color=#" + PaperRules.Ink + ">" + (text ?? "").Replace("#"
            + WindowRules.Green, "#" + PaperRules.Green).Replace("#" + WindowRules.Red, "#" + PaperRules.Red)
            + "</color>";
        private static string Label(WindowRow row) => row.Section ? Escape(row.Label) : row.Note ? Fitted(row.Label,
            196, 8) : Fit(row.Sum || (row.Group == "standing" && row.Value.Length == 0)
            ? row.Label.ToUpperInvariant() : row.Label, false);
        internal static string[] RowIds(WindowRow row, int i)
        {
            if (row.ElementIds == null || row.ElementIndex != i || row.ElementStanding != row.StandingRow
            || row.ElementGroup != row.Group)
            {
                row.ElementIndex = i;
                row.ElementStanding = row.StandingRow;
                row.ElementGroup = row.Group;
                row.ElementIds = row.StandingRow ? new[]
                {
                    "label_" + i,
                    "start_" + i,
                    "today_" + i,
                    "now_" + i
                }

                : row.Group == "standing_changes" ? new[]
                {
                    "label_" + i
                }

                : new[]
                {
                    "label_" + i,
                    "value_" + i
                };
            }

            return row.ElementIds;
        } // Create and Update share this plan. Every id in it is made on that page.

        internal static List<string> ElementIds(WindowPage page)
        {
            var ids = new List<string>
            {
                HeadingId,
                HintId
            };
            ids.Add(PreviewButtonId);
            ids.Add(PreviewLabelId);
            if (page.Tab == 0)
            {
                ids.Add(StampId);
                ids.Add(ClosedLabelId);
            }

            for (int i = 0; i < page.Rows.Count; i++)
                ids.AddRange(RowIds(page.Rows[i], i));
            return ids;
        }

        private static string Today(WindowRow row) => row.Colour == null ? Escape(row.Today) : "<color=#"
            + row.Colour + ">" + Escape(row.Today) + "</color>";
        private static string Fitted(string text, float width, float maximum = 9) => "<size=" + Math.Min(maximum,
            PaperRules.LabelSize(text, width)).ToString("0.###", CultureInfo.InvariantCulture) + ">"
            + Escape(PaperRules.Label(text, width)) + "</size>";
        private static string FullLabel(WindowRow row) => Fitted(row.Label, 266);
        private static string Value(WindowRow row) => string.IsNullOrEmpty(row.Colour) ? row.Value : "<color=#"
            + row.Colour + ">" + row.Value + "</color>";
        internal static void Update(PaperView paper, WindowPage page)
        {
            paper.ObservePage(page);
            paper.SetText(page, HeadingId, Colour(Escape(page.Title.ToUpperInvariant())));
            paper.SetText(page, HintId, Colour(Escape(SuiteWindow.ReopenHint())));
            paper.SetVisible(page, PreviewButtonId, SearchPreview.ButtonVisible);
            paper.SetVisible(page, PreviewLabelId, SearchPreview.ButtonVisible);
            paper.SetText(page, PreviewLabelId, Colour(Escape(SearchPreview.ButtonLabel)));
            if (page.Tab == 0)
            {
                bool stamp = SuiteWindow.DayState.Stamp(SuiteWindow.CurrentDay());
                paper.SetVisible(page, StampId, stamp);
                paper.SetVisible(page, ClosedLabelId, stamp);
                paper.SetText(page, ClosedLabelId, "<color=#" + PaperRules.Red + ">"
                    + Escape(TextTable.Get(TextKeys.DayClosed, SuiteWindow.CurrentDay())) + "</color>");
                if (!rotationFailed)
                {
                    try
                    {
                        paper.TurnOnce(page, StampId, -17);
                        paper.TurnOnce(page, ClosedLabelId, -17);
                    }
                    catch (Exception error)
                    {
                        RotationFault(error);
                        try
                        {
                            paper.Upright();
                        }
                        catch (Exception)
                        {
                        } // Best effort if the engine rectangle itself has failed.
                    }
                }
            }

            for (int i = 0; i < page.Rows.Count; i++)
            {
                WindowRow row = page.Rows[i];
                string[] ids = RowIds(row, i);
                paper.SetText(page, ids[0], Colour(row.StandingRow ? Fitted(row.Header && !row.DailyStanding
                    ? row.Label.ToUpperInvariant() : row.Label, 104) : row.Group == "standing_changes"
                    ? FullLabel(row) : page.Tab == 2 ? Fitted(row.Label, 124) : Label(row)));
                if (row.StandingRow)
                {
                    paper.SetText(page, ids[1], Colour(StandingCell(row, 0)));
                    paper.SetText(page, ids[2], Colour(StandingCell(row, 1)));
                    paper.SetText(page, ids[3], Colour(StandingCell(row, 2)));
                }
                else if (ids.Length > 1)
                    paper.SetText(page, ids[1], Colour(page.Tab == 2 ? Fit(row.Value, true) : Value(row)));
            }
        }

        internal static PaperView Create(List<WindowPage> pages, int initial)
        {
            if (!PaperRules.Fits(pages))
                return null;
            EnsureShape();
            CheckPictures();
            PaperUI paper = null;
            try
            {
                paper = PaperUI.Create(SuiteWindow.Id + ".paper", SuiteMod.Id + ":rnk_suite_paper", 0, 0, SuiteMod.Id);
                if (paper == null)
                    throw new InvalidOperationException("PaperUI.Create returned no paper");
                paper.SetChrome(false, false, false, true);
                AddPages(paper, pages);
                return Show(paper, pages, initial);
            }
            catch
            {
                if (paper != null)
                {
                    try
                    {
                        paper.Close();
                    }
                    catch (Exception)
                    {
                    }
                }

                throw;
            }
        }

        private static string StandingCell(WindowRow row, int column)
        {
            string text = column == 0 ? row.Start : column == 1 ? row.Today : row.Now;
            if (!row.DailyStanding)
                return column == 1 ? Today(row) : Escape(text);
            string colour = row.Header || text == "-" ? null : column == 0 ? PaperRules.Green : column == 1
                ? PaperRules.Red : row.Colour;
            return colour == null ? Escape(text) : "<color=#" + colour + ">" + Escape(text) + "</color>";
        }

        private static void AddPages(PaperUI paper, List<WindowPage> pages)
        {
            foreach (WindowPage page in pages)
            {
                paper.AddPage(page.Title, null);
                string Sprite(string name) => SuiteMod.Id + ":rnk_suite_" + name;
                paper.AddIconButton(297, 2.5f, 14, 15, Sprite("close"), null, "close", "close", Sprite("close_hover"));
                paper.AddIconButton(PaperRules.FlipLeftX, 380, 16, 16, Sprite("flip_left"), null, "left",
                    "flip_left", Sprite("flip_left_hover"));
                paper.AddIconButton(PaperRules.FlipRightX, 380.5f, 14, 15, Sprite("flip_right"), null, "right",
                    "flip_right", Sprite("flip_right_hover"));
                paper.AddLine(24, 22, 290, 22, 2, PaperRules.Ink, "none", null);
                paper.AddText(24, 27, 266, 20, Colour(Escape(page.Title.ToUpperInvariant())), "title", HeadingId,
                    "center", 11.5f);
                paper.AddLine(24, 50, 290, 50, 2, PaperRules.Ink, "none", null);
                AddRows(paper, page);
                paper.AddText(24, 350, 266, 18, Colour(Escape(SuiteWindow.ReopenHint())), "handwritten", HintId,
                    "center", 9);
                paper.AddIconButton(73, 367, 168, 12, Sprite("preview_button"), SearchPreview.Toggle,
                    PreviewButtonId, null, Sprite("preview_button_hover"));
                paper.AddText(73, 367, 168, 12, Colour(Escape(SearchPreview.ButtonLabel)), "label", PreviewLabelId,
                    "center", 7.5f);
                if (page.Tab == 0)
                {
                    float[] stamp = PaperRules.StampGeometry();
                    paper.AddImage(stamp[0], stamp[1], stamp[2], stamp[3], Sprite("stamp"), "fit", StampId);
                    paper.AddText(PaperRules.LetteringX, PaperRules.LetteringY, PaperRules.StampWidth,
                        PaperRules.LetteringHeight, "", "stamp", ClosedLabelId, "center", 8);
                }
            }
        }

        private static void AddRows(PaperUI paper, WindowPage page)
        {
            for (int i = 0; i < page.Rows.Count; i++)
            {
                WindowRow row = page.Rows[i];
                string[] ids = RowIds(row, i);
                float y = row.Y, height = page.Pitch;
                if (row.StandingRow)
                {
                    paper.AddText(24, y, 104, height, Colour(Fitted(row.Header && !row.DailyStanding
                    ? row.Label.ToUpperInvariant() : row.Label, 104)), "body", ids[0], "left", 9);
                    paper.AddText(130, y, 50, height, Colour(StandingCell(row, 0)), "body", ids[1], "right", 9);
                    paper.AddText(183, y, 52, height, Colour(StandingCell(row, 1)), "body", ids[2], "right", 9);
                    paper.AddText(238, y, 52, height, Colour(StandingCell(row, 2)), "body", ids[3], "right", 9);
                }
                else if (row.Group == "standing_changes")
                    paper.AddText(24, y, 266, height, Colour(FullLabel(row)), "body", ids[0], "left", 9);
                else
                {
                    float labelWidth = page.Tab == 2 ? 124 : 196;
                    paper.AddText(24, y, row.Section ? 266 : labelWidth, height, Colour(page.Tab == 2
                        ? Fitted(row.Label, 124) : Label(row)), row.Section ? "label" : "body", ids[0], "left",
                        row.Section ? 7.5f : row.Note ? 8 : 9);
                    paper.AddText(24 + labelWidth, y, 266 - labelWidth, height, Colour(page.Tab == 2
                        ? Fit(row.Value, true) : Value(row)), "body", ids[1], "right", row.Note ? 8 : 9);
                }

                if (row.Sum)
                    paper.AddLine(24, y - 2, 290, y - 2, .5f, PaperRules.Ink, "none", null);
                if (row.Section)
                    paper.AddLine(24, y + height - 2, 290, y + height - 2, .5f, PaperRules.Ink, "none", null);
                if (row.Sum && page.Tab < 2)
                {
                    paper.AddLine(24, y + height, 290, y + height, .5f, PaperRules.Ink, "none", null);
                    paper.AddLine(24, y + height + 2, 290, y + height + 2, .5f, PaperRules.Ink, "none", null);
                }
            }
        }

        private static void CheckPictures()
        { // The game's paper API otherwise draws missing sprites as beige sheets/blue boxes.
            foreach (string name in new[]
            {
                "paper",
                "close",
                "close_hover",
                "flip_left",
                "flip_left_hover",
                "flip_right",
                "flip_right_hover",
                "stamp",
                "preview_button",
                "preview_button_hover"
            }

            )
            {
                UnityEngine.Sprite sprite = PaperAssets.FromMod(SuiteMod.Id, "rnk_suite_" + name);
                if (sprite == null)
                    throw new InvalidOperationException("missing Suite paper picture: " + name);
                if (name == "paper" && (sprite.rect.width != 314 || sprite.rect.height != 402))
                    throw new InvalidOperationException("Suite paper picture must be 314 by 402");
            }
        }

        private static PaperView Show(PaperUI paper, List<WindowPage> pages, int initial)
        {
            var stampTurn = new StampTurn(paper);
            var view = new PaperView
            {
                Alive = () => paper.IsAlive,
                Visible = () => paper.IsVisible,
                Current = () => paper.CurrentPage,
                Text = (id, text) => paper.SetText(id, text),
                Visibility = (id, visible) => paper.SetVisible(id, visible),
                Rotate = stampTurn.Rotate,
                Upright = stampTurn.Upright,
                Close = () => paper.Close()
            };
            paper.PageShown += (_, index) =>
            {
                try
                {
                    if (index >= 0 && index < pages.Count)
                    {
                        SuiteWindow.Page = pages[index].Tab;
                        stampTurn.PageShown();
                        view.PageShown();
                        Update(view, pages[index]);
                    }
                }
                catch (Exception error)
                {
                    SuiteMod.Fault("paper page shown", error);
                }
            };
            // A failed Show/navigation may close a partial paper; that is not a
            // player closing the report and must not consume its reopening hint.
            bool ready = false;
            paper.Closed += _ =>
            {
                if (ready)
                    SuiteWindow.PaperClosed();
            };
            paper.Show();
            Action<int> navigate = Navigation(paper, NavigationMethod(), () => paper.CurrentPage);
            view.Select = navigate;
            navigate(initial);
            ready = true;
            return view;
        }
    }
}
