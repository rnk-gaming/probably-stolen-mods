using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using static BugReport.ReportText;

namespace BugReport
{
    internal enum Intent { Show, Copy, Send }

    internal static class Delivery
    {
        internal const int Timeout = 120;
        private const string Address = "https://bug-report.off-the-books.workers.dev/v1/report";
        private static UnityWebRequest pending;
        private static int generation;
        private static Intent current;
        private static string previousStatus;
        internal static readonly Draft Form = new();

        internal static bool Begin(Intent intent, double now, int errors)
        {
            if (!Form.CheckSnapshot(intent == Intent.Send, now, errors))
            {
                ReportMod.Guard("closing stale preview", ReportWindow.CloseReview);
                SetStatus(Get(TextKeys.Stale));
                return false;
            }
            current = intent;
            previousStatus = Form.Status;
            if (intent != Intent.Send || Form.Ready == null)
                SetStatus(Get(TextKeys.Preparing), true);
            return true;
        }

        internal static void Start(Intent intent, int page = 0)
        {
            if (!ReportMod.Active || !Form.CanPrepare || (intent == Intent.Send && !Form.CanSend))
                return;
            try
            {
                if (!Begin(intent, Time.realtimeSinceStartupAsDouble, ReportMod.Errors.Total))
                    return;
                int job = ++generation;
                if (Form.Ready != null && intent == Intent.Send)
                {
                    Send();
                    return;
                }
                Collectors snapshot = Form.Ready == null ? new Collectors(Form, ReportWindow.HasNotes) : null;
                if (snapshot != null && Form.Selected.HasFlag(Part.Patches))
                {
                    if (ModHelper.StartCoroutine(ReportMod.Id, Gather(job, snapshot, page)) == null)
                        Failed("starting patch list", new InvalidOperationException());
                }
                else
                    Work(job, snapshot, page);
            }
            catch (Exception error) { Failed("preparing report", error); }
        }

        private static IEnumerator Gather(int job, Collectors snapshot, int page)
        {
            IEnumerator batches = snapshot.CollectPatches();
            while (job == generation)
            {
                try
                {
                    if (!batches.MoveNext())
                    {
                        Work(job, snapshot, page);
                        yield break;
                    }
                }
                catch (Exception error)
                {
                    Failed("gathering patches", error);
                    yield break;
                }
                yield return null;
            }
        }

        private static void Work(int job, Collectors snapshot, int page)
        {
            Intent intent = current;
            Cleaner privacy = ReportMod.Privacy;
            Report report = Form.Ready;
            string text = null;
            bool shortened = false;
            Exception failure = null;
            if (!ModHelper.RunInBackground(ReportMod.Id, token =>
            {
                try
                {
                    if (token.IsCancellationRequested)
                        return;
                    report ??= snapshot.Prepare(privacy);
                    if (intent == Intent.Show)
                        text = report.ReadPage(page);
                    if (intent == Intent.Copy)
                        text = report.CopyText(out shortened);
                }
                catch (Exception error) { failure = error; }
            }, () =>
            {
                if (job != generation || !ReportMod.Active)
                    return;
                if (failure != null || report == null)
                {
                    Failed("preparing report", failure);
                    return;
                }
                Form.Ready = report;
                try
                {
                    if (intent == Intent.Send)
                        Send();
                    else if (intent == Intent.Copy)
                        Copy(text, value => GUIUtility.systemCopyBuffer = value, shortened);
                    else
                    {
                        SetStatus(previousStatus);
                        ReportWindow.Preview(page, text);
                    }
                }
                catch (Exception error) { Failed("using report", error); }
            }))
                Failed("starting background work", new InvalidOperationException());
        }

        internal static void Copy(string text, Action<string> clipboard, bool shortened = false)
        {
            clipboard(text);
            string confirmation = Get(shortened ? TextKeys.Shortened : TextKeys.Copied);
            SetStatus(Form.Received ? Form.Receipt + " " + confirmation : confirmation);
        }

        internal static void CopyCode() => CopyCode(value => GUIUtility.systemCopyBuffer = value);

        internal static void CopyCode(Action<string> clipboard)
        {
            if (!Form.Received || Form.Busy)
                return;
            clipboard(Form.ReceiptCode);
            SetStatus(Form.Receipt + " " + Get(TextKeys.CodeCopied));
        }

        internal static void CancelPreview(bool reopening = false)
        {
            if (Form.Busy && (current == Intent.Show || (reopening && current == Intent.Copy)))
            {
                generation++;
                SetStatus(previousStatus);
            }
        }

        private static void Send()
        {
            SetStatus(Get(TextKeys.Sending), true);
            if (ModHelper.StartCoroutine(ReportMod.Id, Post(Form.Ready, generation)) == null)
                Failed("starting POST", new InvalidOperationException());
        }

        private static IEnumerator Post(Report report, int job)
        {
            UnityWebRequestAsyncOperation operation;
            try
            {
                pending = new UnityWebRequest(Address, "POST");
                // A fixed raw upload supplies Content-Length. Never forward the report on a redirect.
                pending.uploadHandler = new UploadHandlerRaw(report.Body);
                pending.downloadHandler = new DownloadHandlerBuffer();
                pending.SetRequestHeader("Content-Type", "application/octet-stream");
                pending.redirectLimit = 0;
                pending.timeout = Timeout;
                operation = pending.SendWebRequest();
            }
            catch (Exception error)
            {
                ReportMod.Fault("starting POST", error);
                DisposeRequest();
                SetStatus(Get(TextKeys.Failed));
                yield break;
            }
            yield return operation;
            if (job != generation)
                yield break;
            Reply reply;
            try
            {
                reply = Reply.Parse(pending.responseCode, pending.downloadHandler.text, report.Code);
            }
            catch (Exception error)
            {
                ReportMod.Fault("reading reply", error);
                reply = new Reply();
            }
            Finish(reply);
        }

        internal static void Finish(Reply reply)
        {
            DisposeRequest();
            try
            {
                Form.Posted = reply.State switch
                {
                    Outcome.Unknown or Outcome.NoAnswer => true,
                    Outcome.Closed or Outcome.SlowDown => Form.Posted,
                    _ => false
                };
                if (reply.State == Outcome.Conflict)
                    Form.Ready.ChangeCode(Report.NewCode());
                if (reply.State == Outcome.Refused)
                    Debug.LogWarning("[BugReport] Refused: " + ReportMod.Privacy.Clean(reply.Reason));
                if (reply.State == Outcome.Received)
                {
                    Form.ReceiptCode = Form.Ready.Code.Insert(8, "-").Insert(4, "-");
                    Form.Receipt = Get(TextKeys.Received, Form.ReceiptCode);
                }
                SetStatus(reply.State switch
                {
                    Outcome.Received => Form.Receipt,
                    Outcome.Refused => Get(TextKeys.Refused),
                    Outcome.Conflict => Get(TextKeys.Conflict),
                    Outcome.TooLarge => Get(TextKeys.Large),
                    Outcome.SlowDown => reply.Minutes == 1 ? Get(TextKeys.OneMinute)
                        : Get(TextKeys.Slow, reply.Minutes),
                    Outcome.Closed => Get(TextKeys.Closed),
                    Outcome.NoAnswer => Get(TextKeys.Unknown),
                    _ => Get(TextKeys.Unrecognised)
                });
            }
            catch (Exception error) { Failed("finishing report", error); }
        }

        internal static void Failed(string where, Exception error)
        {
            ReportMod.Fault(where, error ?? new InvalidOperationException());
            SetStatus(Get(error is ReportTextTooLongException ? TextKeys.Long : TextKeys.Failed));
        }

        private static void SetStatus(string status, bool busy = false)
        {
            Form.Busy = busy;
            Form.Status = status;
            ReportMod.Guard("updating window", ReportWindow.Refresh);
        }

        internal static void Stop()
        {
            generation++;
            if (pending != null)
                Form.Posted = true;
            DisposeRequest();
            if (Form.Busy)
                SetStatus(Get(Form.Posted ? TextKeys.Unknown : TextKeys.Failed));
        }

        private static void DisposeRequest()
        {
            UnityWebRequest request = pending;
            pending = null;
            if (request != null)
                ReportMod.Guard("disposing request", request.Dispose);
        }
    }
}
