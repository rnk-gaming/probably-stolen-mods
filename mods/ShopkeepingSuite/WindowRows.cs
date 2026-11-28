using System.Collections.Generic;

namespace ShopkeepingSuite
{
    internal sealed class WindowRow
    {
        internal string Label, Value, Colour, Group, ServiceId;
        internal bool Sum;
        internal string Start, Today, Now;
        internal bool StandingRow, Header, Caption;
        internal bool Section, Note, DailyStanding;
        internal float Y;
        internal long Amount;
        internal WindowRow(string label, string value, string group, string colour = null, bool sum = false)
        {
            Label = label ?? "";
            Value = value ?? "";
            Group = group;
            Colour = colour;
            Sum = sum;
        }

        internal string[] ElementIds;
        internal int ElementIndex;
        internal bool ElementStanding;
        internal string ElementGroup;
    }

    internal sealed class WindowPage
    {
        internal int Tab, Part;
        internal string Title;
        internal List<WindowRow> Rows;
        internal float Pitch = 14;
    }
}
