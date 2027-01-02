using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ShopkeepingSuite
{
    internal static partial class LedgerRules
    {
        internal static string Serialise(LedgerState state) => Format(state, false);
        internal static string Full(LedgerState state) => Format(state, true);
        private static string Format(LedgerState state, bool wide) => "v1|"
            + state.Day.ToString(CultureInfo.InvariantCulture) + "|"
            + state.Days.ToString(CultureInfo.InvariantCulture) + "|" + Pack(state.Today, wide) + "|"
            + Pack(state.Run, wide) + "|" + Pack(state.Yesterday, wide) + "|"
            + state.YesterdayDay.ToString(CultureInfo.InvariantCulture);
        internal static string SerialiseStanding(LedgerState state) => state.StandingDay < 0 ? "" : "v1|"
            + state.StandingDay.ToString(CultureInfo.InvariantCulture) + "|" + PackStanding(state.Standing);
        internal static void ParseStanding(LedgerState state, string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            try
            {
                if (text.Length > 524288)
                    throw new FormatException();
                string[] p = text.Split('|');
                if (p.Length != 3 || p[0] != "v1" || !int.TryParse(p[1], out int day) || day < 0)
                    throw new FormatException();
                var values = UnpackStanding(p[2]);
                state.StandingDay = day;
                state.Standing = values;
            }
            catch (Exception error)
            {
                SuiteMod.Fault("saved standing tally", error);
            }
        }

        private static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text ?? ""));
        private static string Decode(string text) => Encoding.UTF8.GetString(Convert.FromBase64String(text));
        private static string PackStanding(Dictionary<string, StandingTally> values) => string.Join(",",
            values.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => Encode(p.Key) + ":"
            + Encode(p.Value.Name) + ":" + p.Value.Gained.ToString("R", CultureInfo.InvariantCulture) + ":"
                + p.Value.Lost.ToString("R", CultureInfo.InvariantCulture) + ":" + (p.Value.HasStart
                ? p.Value.Start.ToString("R", CultureInfo.InvariantCulture) : "")));
        private static Dictionary<string, StandingTally> UnpackStanding(string text)
        {
            var result = new Dictionary<string, StandingTally>(StringComparer.Ordinal);
            if (text.Length == 0)
                return result;
            foreach (string entry in text.Split(','))
            {
                string[] p = entry.Split(':');
                if (p.Length != 4 && p.Length != 5)
                    throw new FormatException();
                string id = Decode(p[0]), name = Decode(p[1]);
                if (id.Length < 1 || id.Length > 128 || name.Length > 128 || result.Count >= 256
                    || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double gained)
                    || !Finite(gained) || gained < 0 || !double.TryParse(p[3], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double lost) || !Finite(lost) || lost < 0)
                    throw new FormatException();
                bool hasStart = p.Length == 5 && p[4].Length > 0;
                double start = 0;
                if (hasStart && (!double.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture,
                    out start) || !Finite(start)))
                    throw new FormatException();
                result.Add(id, new StandingTally
                {
                    Name = name,
                    Gained = gained,
                    Lost = lost,
                    Start = start,
                    HasStart = hasStart
                });
            }

            return result;
        }

        // An older Suite discards the whole record if any entry exceeds an int.
        private static long StoredAmount(string key, long value) =>
            key is StationIncome or StationPayments or PermitGoods or AppraisalFees or StorePurchase
                ? value : Cap(value);

        private static string Pack(Totals totals, bool wide) => string.Join(",", totals.Sums.OrderBy(p => p.Key,
            StringComparer.Ordinal).Select(p => p.Key + ":" + (wide ? p.Value : StoredAmount(p.Key, p.Value))
                .ToString(CultureInfo.InvariantCulture)));
        private static Totals Unpack(string text, bool wide)
        {
            var result = new Totals();
            if (text.Length == 0)
                return result;
            foreach (string line in text.Split(','))
            {
                int at = line.IndexOf(':');
                if (at < 1)
                    throw new FormatException();
                string key = line.Substring(0, at);
                if (!Keys.Contains(key) && (!key.StartsWith("service_", StringComparison.Ordinal)
                    || ServiceName(key).Length > 96))
                    throw new FormatException();
                if (!long.TryParse(line.Substring(at + 1), NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out long value) || value < 0 && key != "margin"
                    || !wide && value != StoredAmount(key, value))
                    throw new FormatException();
                result.Sums.Add(key, value);
                if (result.Sums.Count > MaxEntries || result.Sums.Keys.Count(k => k.StartsWith("service_",
                    StringComparison.Ordinal)) > 32)
                    throw new FormatException();
            }

            return result;
        }

        internal static LedgerState Parse(string text) => ReadRecord(text, false);
        internal static LedgerState ReadRecord(string text, bool wide)
        {
            try
            {
                if (string.IsNullOrEmpty(text) || text.Length > 65536)
                    return new LedgerState();
                string[] p = text.Split('|');
                if ((p.Length != 6 && p.Length != 7) || p[0] != "v1" || !int.TryParse(p[1], out int day) || day < 0
                    || !int.TryParse(p[2], out int days) || days < 0)
                    return new LedgerState();
                int yesterdayDay = -1; // Older notes did not keep this date; do not guess across gaps.
                if (p.Length == 7 && (!int.TryParse(p[6], out yesterdayDay) || yesterdayDay < -1))
                    return new LedgerState();
                if (yesterdayDay >= day)
                    yesterdayDay = -1;
                var state = new LedgerState
                {
                    Day = day,
                    YesterdayDay = yesterdayDay,
                    Days = days,
                    Today = Unpack(p[3], wide),
                    Run = Unpack(p[4], wide),
                    Yesterday = Unpack(p[5], wide)
                };
                return state;
            }
            catch (Exception)
            {
                return new LedgerState();
            }
        }

        internal static string ServiceKey(string id) => "service_"
            + Convert.ToBase64String(Encoding.UTF8.GetBytes(id ?? ""));
        internal static string ServiceName(string key)
            => Encoding.UTF8.GetString(Convert.FromBase64String(key.Substring(8)));
    }
}
