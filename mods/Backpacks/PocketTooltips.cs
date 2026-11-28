using System;
using LocalMods;

namespace Backpacks
{
    internal static partial class Pockets
    {
        internal static string Tooltip(string id, int count, int[] progress, bool toolbox)
        {
            int[] recipe = PocketRules.Recipe(id, count, toolbox);
            string needs = UpgradeProgress.Describe(PocketRules.Materials, recipe, progress);
            string detail = recipe == null ? TextTable.Get(TextKeys.TooltipLimit) : TextTable.Get(TextKeys.TooltipNext,
                needs);
            return toolbox ? TextTable.Get(count > 0 ? TextKeys.TooltipToolboxYes : TextKeys.TooltipToolboxNo, detail)
                : TextTable.Get(TextKeys.TooltipSideBags, count, PocketRules.Maximum(id), detail);
        }

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            try
            {
                if (item == null || !Backpacks.Supported(item.identifier))
                    return;
                for (int track = 0; track < 2; track++)
                {
                    bool toolbox = track == 1;
                    if (toolbox ? !PocketRules.Toolbox(item.identifier) : PocketRules.Maximum(item.identifier) == 0)
                        continue;
                    string key = toolbox ? "backpack_toolbox_enabled" : "backpack_pockets_enabled";
                    Storage.Line(builder, Backpacks.Disabled(key, Tooltip(item.identifier,
                        StorageRules.Clamp(Storage.Read(item, toolbox ? ToolboxTag : PocketsTag), 0, toolbox ? 1 : 4),
                        Progress(item, toolbox ? ToolboxProgressTags : PocketProgressTags), toolbox)));
                }
            }
            catch (Exception error)
            {
                Storage.Fault("backpack slots tooltip", error);
            }
        }
    }
}
