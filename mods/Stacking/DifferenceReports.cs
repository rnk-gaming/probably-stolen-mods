using System;
using System.Collections.Generic;

namespace Stacking
{
    internal static partial class EngineRules
    {
        private static readonly Dictionary<string, List<DifferenceDetail>> differenceReports =
            new Dictionary<string, List<DifferenceDetail>>();
        internal static Func<DifferenceDetail, string> FormatDifference = detail => detail.Format();

        internal static void ReportDifference(GameItem a, GameItem b, string reason)
        {
            // Reading raw fields is necessary to recognise a new detail. Keep at most
            // five records, and format text only after the duplicate and limit checks.
            try
            {
                if (!differenceReports.TryGetValue(a.identifier, out List<DifferenceDetail> records))
                {
                    records = new List<DifferenceDetail>();
                    differenceReports.Add(a.identifier, records);
                }
                if (records.Count == 5)
                    return;
                // A reason whose detail could not be read once is not read again: the
                // game asks many times a second, and a second fault would cost each time.
                foreach (DifferenceDetail previous in records)
                    if (previous.Reason == reason && previous.Failed)
                        return;
                DifferenceDetail detail = null;
                string text = null;
                try
                {
                    foreach (DifferenceDetail previous in records)
                        if (previous.Reason == reason && previous.Matches(a, b))
                            return;
                    detail = DifferenceDetail.Capture(a, b, reason);
                    text = FormatDifference(detail);
                }
                catch (Exception error)
                {
                    Fault("the stacking difference report", error);
                    foreach (DifferenceDetail previous in records)
                        if (previous.Reason == reason && previous.Failed)
                            return;
                    detail = new DifferenceDetail(reason);
                }
                records.Add(detail);
                Report("differs:" + a.identifier + ":" + records.Count,
                    a.identifier + " did not stack because the two items differ in " + reason
                    + (text == null || text.Length == 0 ? "." : ": " + text + "."));
            }
            catch (Exception error)
            {
                // Reporting must never change the merge answer, even if its logger fails.
                Fault("the stacking difference report", error);
            }
        }
    }
}
