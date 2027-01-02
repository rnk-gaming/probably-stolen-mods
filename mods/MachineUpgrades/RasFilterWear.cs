using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MachineUpgrades
{
    internal static class RasFilterWear
    {
        private const string Tag = "MACHINE_UPGRADES_RAS_FILTER_DAY_V1";

        internal static int Spent(GameItem machine, int day, int filter) =>
            Read(machine, day).TryGetValue(filter, out int spent) ? spent : 0;

        internal static void Record(GameItem machine, int day, int filter, int loss)
        {
            var counts = Read(machine, day);
            counts.TryGetValue(filter, out int spent);
            counts[filter] = checked(spent + loss);
            string entries = string.Join(";", counts.Select(pair =>
                FormattableString.Invariant($"{pair.Key}:{pair.Value}")));
            // This tag is private to the mod. The saved base state is also where we read it.
            machine.ModifyTag(Tag, tag => tag.Enable().SetInt(day).SetString(entries), skipValidate: true);
        }

        private static Dictionary<int, int> Read(GameItem machine, int day)
        {
            var counts = new Dictionary<int, int>();
            if (!machine.state.TryGetTag(Tag, out TagState tag) || !tag.IsEnabled() || tag.GetInt() != day)
                return counts;
            foreach (string entry in tag.GetString().Split(';'))
            {
                string[] parts = entry.Split(':');
                if (parts.Length == 2 && TryInt(parts[0], out int filter) && TryInt(parts[1], out int spent))
                    counts[filter] = spent;
            }
            return counts;
        }

        private static bool TryInt(string value, out int number) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }
}
