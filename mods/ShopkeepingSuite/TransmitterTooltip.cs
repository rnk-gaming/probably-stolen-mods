using System;
using LocalMods;

namespace ShopkeepingSuite
{
    internal static class TransmitterTooltip
    {
        internal static Func<string, string> FactionName = id => StoreReputation.GetFactionNameByID(id);

        internal static void Tooltip(RichTextBuilder builder, GameItem item)
        {
            try
            {
                if (!Settings.On("enabled") || Settings.Disabled.Contains("tooltip_transmitter") || item == null
                    || !(item.identifier?.StartsWith("local.moduleforge.", StringComparison.Ordinal) ?? false)
                    || !Marks.Tag(item, "TRANSMITTER_TARGET_TAG"))
                    return;
                string id = Marks.StringTag(item, "TRANSMITTER_TARGET_TAG");
                if (string.IsNullOrWhiteSpace(id))
                    return;
                string name = FactionName(id);
                // The game returns NONE for an unknown faction; do not guess a display name.
                if (string.IsNullOrWhiteSpace(name) || name == "NONE")
                    return;
                string line = TextTable.Get(TextKeys.TooltipTransmitterLine, name);
                string hint = TextTable.Get(TextKeys.TooltipTransmitterHint);
                SuiteRuntime.AddLine(builder, line);
                SuiteRuntime.AddLine(builder, hint);
            }
            catch (Exception error)
            {
                SuiteMod.Fault("transmitter tooltip", error);
            }
        }
    }
}
