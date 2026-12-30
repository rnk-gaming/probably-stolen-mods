using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static BugReport.Delivery;
using static BugReport.ReportText;

namespace BugReport
{
    internal static class ReportWindow
    {
        private const string Main = ReportMod.Id + ".form";
        private const string Review = ReportMod.Id + ".review";
        private static readonly Dictionary<Part, CustomUIElement> Boxes = new();
        private static CustomUIWindow window;
        private static CustomUIElement kind, input, counter, status, show, send, copy, code;
        internal static bool HasNotes { get; private set; }
        private static CustomUIWindow review;
        private static readonly CustomUIElement[] Labels = new CustomUIElement[6];
        private static CustomUIElement previous, next, pageNumber, previewCopy, confirmation;
        private static int currentPage;

        private static CustomUIBuilder Create(string id, string title) =>
            CustomUIManager.Instance.CreateWindow(id, title, StoreUIManager.Instance == null ? "menu" : "meta")
                .SetSize(720, 640).Center().SetDraggable(true).SetCloseOnEscape();

        internal static void Open() => ReportMod.Guard("opening window", () =>
        {
            if (!ReportMod.Active || CustomUIManager.Instance == null)
                return;
            if (window?.IsAlive == true)
            {
                window.BringToFront();
                return;
            }
            CancelPreview(reopening: true);
            ReportText.Start(ReportMod.Fault);
            Form.Reopen();
            if (!Form.Busy && Form.Ready == null)
                HasNotes = Collectors.ReadNotes() != null;
            var builder = Create(Main, Get(TextKeys.Title)).OnClose(Closed);
            builder.BeginScrollFlexible();
            kind = builder.AddDropdown(new[] { Get(TextKeys.Bug), Get(TextKeys.Request) }, Form.Request ? 1 : 0,
                value => ReportMod.Guard("choosing report kind", () => Choose(value == 1))).Last;
            ErrorLine(builder);
            AddText(builder);
            Boxes.Clear();
            AddBox(builder, Part.Log, TextKeys.Log);
            AddBox(builder, Part.PreviousLog, TextKeys.PreviousLog);
            AddBox(builder, Part.Settings, TextKeys.Settings);
            AddBox(builder, Part.Patches, TextKeys.Patches);
            if (HasNotes)
                AddBox(builder, Part.Notes, TextKeys.Notes);
            builder.AddLabel(Get(TextKeys.Always)).AddLabel(Get(TextKeys.Privacy)).End();
            builder.BeginRow(6f, TextAnchor.MiddleCenter);
            show = Button(builder, TextKeys.Show, () => Start(Intent.Show), 226);
            send = Button(builder, TextKeys.Send, () => Start(Intent.Send), 94);
            copy = Button(builder, TextKeys.Copy, () => Start(Intent.Copy), 138);
            Button(builder, TextKeys.Close, Close, 94);
            builder.End().BeginRow(6f, TextAnchor.MiddleCenter);
            code = Button(builder, TextKeys.CopyCode, Delivery.CopyCode, 138);
            status = Plain(builder.End(), "");
            window = builder.Show();
            Refresh();
        });

        private static void ErrorLine(CustomUIBuilder builder)
        {
            ErrorWatch errors = ReportMod.Errors;
            if (errors.Total == 0)
                return;
            string summary = errors.Total == 1 ? Get(TextKeys.Error) : Get(TextKeys.Errors, errors.Total);
            int most = 0;
            string name = null;
            foreach (var pair in errors.Counts)
                if (pair.Value > most)
                {
                    most = pair.Value;
                    name = pair.Key;
                }
            if (name != null && ReportMod.Privacy != null)
                summary = Get(TextKeys.From, summary, most, ReportMod.Privacy.Clean(name));
            Plain(builder, summary);
        }

        private static void AddText(CustomUIBuilder builder)
        {
            input = builder.AddInput(Prompt(), onTyping: text => ReportMod.Guard("typing", () =>
            {
                Form.Edit(text, Form.Request, Form.Selected);
                if (Form.Text != text)
                    input.SetString(Form.Text);
                Edited();
            })).Last.SetPreferredSize(-1, 114).SetFlexible(1, 0);
            TMP_InputField field = input.input;
            // TMP counts UTF-16 units. Draft enforces the format's code-point limit, including pasted text.
            field.characterLimit = Report.TextLimit * 2;
            field.richText = false;
            field.textComponent.richText = false;
            field.textComponent.parseCtrlCharacters = false;
            ReportMod.Guard("multi-line field", () =>
            {
                field.lineType = TMP_InputField.LineType.MultiLineNewline;
                field.textComponent.alignment = TextAlignmentOptions.TopLeft;
                field.textComponent.enableWordWrapping = true;
            });
            input.SetString(Form.Text);
            counter = builder.AddLabel("").Last;
        }

        private static string Prompt() => Get(Form.Request ? TextKeys.RequestPrompt : TextKeys.BugPrompt);

        private static void Choose(bool request)
        {
            if (Form.Busy || request == Form.Request)
                return;
            Form.Choose(request);
            foreach (var box in Boxes)
                box.Value.SetBool(Form.Selected.HasFlag(box.Key));
            if (input.input.placeholder is TMP_Text placeholder)
                placeholder.text = Prompt();
            Edited();
        }

        private static void AddBox(CustomUIBuilder builder, Part part, string key)
        {
            Boxes[part] = builder.AddToggle(Get(key), Form.Selected.HasFlag(part),
                value => ReportMod.Guard("choosing attachment", () =>
                {
                    Form.Edit(Form.Text, Form.Request, value ? Form.Selected | part : Form.Selected & ~part);
                    Edited();
                })).Last;
        }

        private static void Edited()
        {
            CloseReview();
            Refresh();
        }

        internal static void Refresh()
        {
            if (window?.IsAlive != true)
                return;
            RefreshPreview();
            string count = Get(TextKeys.Counter, Form.Characters, Report.TextLimit);
            counter.SetText(string.IsNullOrWhiteSpace(Form.Text) ? count + "   " + Get(TextKeys.Empty) : count);
            status.SetText(Form.Valid ? Form.Status : Get(TextKeys.Invalid));
            input.SetInteractable(!Form.Busy);
            kind.SetInteractable(!Form.Busy);
            foreach (var box in Boxes.Values)
                box.SetInteractable(!Form.Busy);
            show.SetInteractable(Form.CanPrepare);
            copy.SetInteractable(Form.CanPrepare);
            code.SetInteractable(Form.Received && !Form.Busy);
            send.SetInteractable(Form.CanSend);
        }

        internal static void Preview(int page, string text)
        {
            if (window?.IsAlive != true || Form.Ready == null)
                return;
            currentPage = page;
            if (review?.IsAlive != true)
            {
                var builder = Create(Review, Get(TextKeys.Show)).OnClose(() =>
                {
                    review = null;
                    CancelPreview();
                });
                builder.BeginScrollFlexible();
                for (int i = 0; i < Labels.Length; i++)
                    Labels[i] = Plain(builder, "");
                builder.End().BeginRow(6f, TextAnchor.MiddleCenter);
                previous = Button(builder, TextKeys.Previous, () => Start(Intent.Show, currentPage - 1), 112);
                pageNumber = builder.AddLabel("").Last;
                next = Button(builder, TextKeys.Next, () => Start(Intent.Show, currentPage + 1), 86);
                previewCopy = Button(builder, TextKeys.Copy, () => Start(Intent.Copy), 138);
                Button(builder, TextKeys.Close, CloseReview, 90);
                confirmation = Plain(builder.End(), "");
                review = builder.Show();
            }
            var labels = new Pages(text, 4000);
            for (int i = 0; i < Labels.Length; i++)
                Labels[i].SetText(i < labels.Count ? labels.Page(i) : "");
            RefreshPreview();
            review.BringToFront();
        }

        private static void RefreshPreview()
        {
            if (review?.IsAlive != true || Form.Ready == null)
                return;
            int count = Form.Ready.PageCount;
            previous.SetInteractable(!Form.Busy && currentPage > 0);
            next.SetInteractable(!Form.Busy && currentPage + 1 < count);
            previewCopy.SetInteractable(Form.CanPrepare);
            pageNumber.SetText(Get(TextKeys.Page, currentPage + 1, count));
            confirmation.SetText(Form.Status);
        }

        private static CustomUIElement Plain(CustomUIBuilder builder, string text)
        {
            CustomUIElement label = builder.AddLabel("").Last;
            label.text.richText = false;
            label.text.parseCtrlCharacters = false;
            label.text.enableWordWrapping = true;
            label.text.overflowMode = TextOverflowModes.Overflow;
            return label.SetText(text);
        }

        private static CustomUIElement Button(CustomUIBuilder builder, string key, Action click, float width) =>
            builder.AddButton(Get(key), () => ReportMod.Guard(key, click)).Last.SetFixedWidth(width);

        private static void Closed()
        {
            window = null;
            CancelPreview();
            kind = input = counter = status = show = send = copy = code = null;
            Boxes.Clear();
            ReportMod.Guard("closing preview", CloseReview);
        }

        internal static void CloseReview()
        {
            if (review?.IsAlive == true && CustomUIManager.Instance != null)
                CustomUIManager.Instance.CloseWindow(Review);
        }

        internal static void Close()
        {
            if (CustomUIManager.Instance != null)
                CustomUIManager.Instance.CloseWindow(Main);
            Closed();
        }
    }
}
