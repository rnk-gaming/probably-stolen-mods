namespace Perks
{
    // Keep each daily record atomic. Invalid or old records start fresh, never partially.
    internal sealed class DailyState
    {
        internal int Day, Sales, Fees;
        internal DailyState Copy() => (DailyState)MemberwiseClone();
        internal string Text() => Day + ";" + Sales + ";" + Fees;
        internal static DailyState Parse(string text, int day)
        {
            string[] parts = (text ?? "").Split(';');
            if (parts.Length == 3 && int.TryParse(parts[0], out int foundDay) && foundDay == day
                && int.TryParse(parts[1], out int sales) && sales >= 0
                && int.TryParse(parts[2], out int fees) && fees >= 0 && fees <= Rules.DailyFeeCap)
                return new DailyState { Day = day, Sales = sales, Fees = fees };
            return new DailyState { Day = day };
        }
    }

    internal sealed class AugState
    {
        internal int Day;
        internal bool ExtraTried;
        internal string Text() => Day + ";" + (ExtraTried ? "1" : "0");
        internal static AugState Parse(string text, int day)
        {
            string[] parts = (text ?? "").Split(';');
            if (parts.Length == 2 && int.TryParse(parts[0], out int foundDay) && foundDay == day
                && (parts[1] == "0" || parts[1] == "1"))
                return new AugState { Day = day, ExtraTried = parts[1] == "1" };
            return new AugState { Day = day };
        }
    }
}
