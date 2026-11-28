using System;
using System.Runtime.CompilerServices;
using LocalMods;

namespace Backpacks
{
    internal static partial class Pockets
    {
        internal static Func<GameItem, bool> IsToolbox = item => item.IsTag("TOOLBOX_TAG");
        // Whether `inner` lies somewhere inside `outer`. A bag that already holds this
        // backpack must not go into the backpack's own slot: the two would hold each
        // other and drop out of everything else.
        internal static Func<GameItem, GameItem, bool> Inside = (inner, outer) =>
            PocketRules.Above<GraphNodeStorage>(inner, outer, node => node.parents, 2000);

        internal static bool Accept(GameItem candidate, GameItem backpack, bool toolbox)
        {
            try
            {
                if (candidate == null || Inside(backpack, candidate))
                    return false;
                return toolbox ? PocketRules.ToolboxItem(IsToolbox(candidate), Storage.Owned(candidate),
                    candidate == backpack)
                    : PocketRules.PocketItem(backpack?.identifier, candidate.identifier, Storage.Owned(candidate),
                        candidate == backpack);
            }
            catch (Exception error)
            {
                Storage.Fault("checking backpack slot item", error);
                return false;
            }
        }

        // Our side bag slots, for the patch that lets a bag keep the way it was held.
        internal static readonly ConditionalWeakTable<GameSlotInventory,
            object> SideBagSlots = new ConditionalWeakTable<GameSlotInventory, object>();

        private static GameSlotInventory Slot(GameItem backpack, bool toolbox)
        {
            var slot = new GameSlotInventory(2, 2);
            // The game gives the machinery look to the slots a panel holds when the panel is
            // made. Give later slots the same look when they are created.
            Storage.Guard("styling a backpack slot", () => slot.SetMachineryStyle());
            slot.SetTooltipName(SlotName(toolbox));
            if (!toolbox)
                slot.SetBackgroundFadeSprite("Items/items_backpack2", "fanny_pack");
            if (!toolbox)
                Storage.Guard("marking a side bag slot", () => SideBagSlots.Add(slot, new object()));
            // A closed-container drop can land here before targeting: an eligible
            // small bag still becomes a Compartment. Open the backpack to pocket it.
            slot.mayInventoryAddItemFunc = (candidate, inventory) => Accept(candidate, backpack, toolbox);
            return slot;
        }

        internal static string ToolboxName(int bought) => bought > 0 ? TextTable.Get(TextKeys.SlotToolbox)
            : TextTable.Get(TextKeys.SlotToolboxUnbuilt);
        internal static string SlotName(bool toolbox) => toolbox ? TextTable.Get(TextKeys.SlotToolbox)
            : TextTable.Get(TextKeys.SlotSideBag);

        internal static bool AcceptAttachedToolbox(GameItem candidate, GameItem backpack)
        {
            try
            {
                return Storage.Read(backpack, ToolboxTag) > 0 && Accept(candidate, backpack, true);
            }
            catch (Exception error)
            {
                Storage.Fault("checking reserved toolbox slot", error);
                return false;
            }
        }
    }
}
