using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stacking
{
    // A bounded record of the data actually printed, not of the two live items.
    // Probes use the same readers without building another record or log text.
    internal sealed class DifferenceDetail
    {
        private readonly List<Part> parts;
        internal readonly string Reason, TagKey;
        internal bool Failed => parts == null;

        private readonly struct Part
        {
            internal readonly string Group, Field, Child;
            internal readonly int Index;
            internal readonly object First, Second;
            internal Part(string group, string field, object first, object second, string child, int index)
            {
                Group = group;
                Field = field;
                First = first;
                Second = second;
                Child = child;
                Index = index;
            }
        }

        internal struct Writer
        {
            private readonly DifferenceDetail detail;
            private readonly bool collect;
            private bool matches;
            private int count;
            internal Writer(DifferenceDetail detail, bool collect)
            {
                this.detail = detail;
                this.collect = collect;
                matches = true;
                count = 0;
            }
            internal bool Matches => matches && count == detail.parts.Count;
            internal void Add<T>(string group, string field, T first, T second,
                string child = null, int index = 0)
            {
                count++;
                if (collect)
                {
                    detail.parts.Add(new Part(group, field, first, second, child, index));
                    return;
                }
                foreach (Part part in detail.parts)
                    if (part.Group == group && part.Field == field && part.Child == child && part.Index == index
                        && SameValue(part.First, first) && SameValue(part.Second, second))
                        return;
                matches = false;
            }
        }
        private static bool SameValue<T>(object stored, T current)
        {
            // Value and tag probes need no boxing; captured records own the boxed
            // values only for the few lines that were actually written.
            if (typeof(T) == typeof(object) || typeof(T) == typeof(string))
                return SameValue(stored, (object)current);
            return stored is T value && EqualityComparer<T>.Default.Equals(value, current);
        }

        internal DifferenceDetail(string reason)
        {
            Reason = reason;
            if (reason.StartsWith("the tag ", StringComparison.Ordinal))
                TagKey = reason.Substring("the tag ".Length);
        }
        private DifferenceDetail(string reason, List<Part> parts) : this(reason)
        {
            this.parts = parts;
        }
        internal static DifferenceDetail Capture(GameItem a, GameItem b, string reason,
            bool? ignoreBottleFeatures = null)
        {
            var detail = new DifferenceDetail(reason, new List<Part>());
            var writer = new Writer(detail, true);
            DifferenceData.Read(a, b, detail, ref writer, ignoreBottleFeatures);
            return detail;
        }
        internal bool Matches(GameItem a, GameItem b)
        {
            if (Failed)
                return true;
            var forward = new Writer(this, false);
            DifferenceData.Read(a, b, this, ref forward);
            if (forward.Matches)
                return true;
            var reverse = new Writer(this, false);
            DifferenceData.Read(b, a, this, ref reverse);
            return reverse.Matches;
        }
        internal string Format()
        {
            var lines = new List<string>();
            if (Reason == "item types")
            {
                foreach (string side in new[] { "only the first", "only the second" })
                {
                    var types = new List<string>();
                    foreach (Part part in parts)
                        if (part.Group == side)
                            types.Add(Show(part.Field));
                    types.Sort(StringComparer.Ordinal);
                    if (types.Count > 0)
                        lines.Add(side + " has " + string.Join(", ", types));
                }
            }
            else
                foreach (Part part in parts)
                    lines.Add((part.Group == null ? "" : Show(part.Group) + " ") + part.Field
                        + (part.Child == null ? "" : "." + part.Child)
                        + (part.First == null && part.Second == null ? ""
                            : " (first " + Show(part.First) + ", second " + Show(part.Second) + ")"));
            return string.Join("; ", lines);
        }
        private static bool SameValue(object a, object b)
        {
            if (a is float leftFloat && b is float rightFloat)
                return BitConverter.SingleToInt32Bits(leftFloat) == BitConverter.SingleToInt32Bits(rightFloat)
                    || FeatureComparison.TextEqual(a, b);
            if (a is double leftDouble && b is double rightDouble)
                return BitConverter.DoubleToInt64Bits(leftDouble) == BitConverter.DoubleToInt64Bits(rightDouble)
                    || FeatureComparison.TextEqual(a, b);
            if (a is string left && b is string right)
            {
                int count = Math.Min(40, left.Length);
                return count == Math.Min(40, right.Length) && string.CompareOrdinal(left, 0, right, 0, count) == 0;
            }
            return Equals(a, b);
        }
        private static string Show(object value)
        {
            if (value == null)
                return "<null>";
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (text.Length > 40)
                text = text.Substring(0, 40);
            return text.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        }
    }
}
