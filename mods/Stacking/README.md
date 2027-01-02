# Off the Books: Stacking

![Off the Books: Stacking](../../pictures/off-the-books-stacking-976x544.png)

Matching goods stack in one slot, with a limit for each kind.

| | |
|---|---|
| Mod id | `rnk.stacking` |
| Version | 1.24.2 |
| Needs | Nothing. Works with Station Economy when it runs. |

## What you get

- **What stacks:** goods in general, including food, ammunition, household goods, substances, materials, medicine and key cards. The exceptions are below.
- **How many:** a limit for each kind of goods. From the start it is 20 for materials, 10 for medical items, food, household goods, substances and access cards, 50 for ammunition and 5 for everything else.
- **Where:** the shop, its showcase and the back room, Storage Bays including those of other mods, Smuggler's Bays, Machine Bays, crates including the [Module Forge](https://steamcommunity.com/sharedfiles/filedetails/?id=3837427779) Order Crate, what you carry on a night out, and backpacks that have the stack size upgrade. In the showcase the game counts a stack as one item of its kind, and its value in full.
- **Using a stack:** a stack sells and counts as the number of items in it. A machine takes what it needs, a lock takes one card, and a customer who wants variety takes one item. Requests and barters, including Underground Exchange deals, take what they ask for and leave the rest.
- Activating a stack uses one unit. Using an item changes that one item, which then lies apart from the stack; the stack keeps the rest. Something used on a stack changes one item of it. If the use changes nothing, the stack stays together. Split the stack first if a mod's item asks for confirmation in a window of its own. When a use changes or moves an item, unused units go where the stack lay, then to the shop's storage. What finds no room stays on the used item and shares its change or move; the log says which goods and how many units stayed.
- Goods with durability stack when their durability is equal. A seller's stated wear can be ignored when it matches the real wear or is missing. Using one wears one unit, which then lies beside the stack. If there is no room there, the unused units go to the shop's storage. What finds no room stays on the used item and takes the wear with it; the log says which goods and how many units stayed.
- Glass Shards stack; wrapping one makes one shiv. Electronic Parts used on a stack of Corrupted Modules repair one after another; a setting switches this off. Junk used on a reactor lowers its maximum integrity by 5 for each repair.
- **Splitting:** scroll while you drag. An item split off a stack keeps its picture and size.
- **Scrap Compactor, Parts Organizer and Wire Spooler:** a tool used on a stack of its materials takes the whole stack, until the tool is full. Full compacted materials (blocks, trays, boxes and spools with 20 pieces) stack inside the tools. A block, tray, box or spool that becomes full there joins a matching stack.
- **Upgrade materials:** items dropped on a Storage Bay, machine or backpack are used for the upgrades from Storage Upgrades, Machine Upgrades or Backpacks first, including several selected items together. The rest stays where it was. To store an upgrade material, drop it in the container's window.
- **Sorting:** use an inventory's sort buttons to stack matching items first, by the same rules and stack limits as dropping one on another. The number on each stack shows its count. Pinned items stay as they are. Undo moves items back; it does not split the stacks again. This has its own switch in the settings, on by default.
- **Fridge:** goods stack in both zones of an owned fridge, under the category limits. Drop matching goods on each other there or sort a zone; the number on each stack shows its count.
- Clean and stolen goods stay apart, and so do different heat or purity. Empty bottles and other empty liquid containers of one kind stack, whatever they held.

## What stacks

- Containers and items with contents or an inventory inside.
- Items you switch on or set up from their slot.
- Liquor, lottery tickets and scratch cards.
- Cigarettes added by a tobacco mod.

## Options

In the Mods list and in Options, under **Off the Books: Stacking**. Category limits run from 1 to 99, also for food, ammunition, household goods, substances and other items. Choose where stacking is allowed, the backpack limit from 1 to 5, and whether backpacks need their stack size upgrade. Full compacted materials (20 pieces) of a kind can stack, with their own limit. Extra items stack anyway, except containers and items with contents. Excluded items form no new stacks. The setting "Keep stacking on with [Station Economy](https://steamcommunity.com/sharedfiles/filedetails/?id=3838352344)" keeps goods stacking while that mod's own stacking switch is off.

## Good to know

- Split your stacks, including stacks of compacted materials, before you switch off or remove the mod. Without it a stack is one item.
- Works on its own.

## Other mods

- **With Station Economy** it requires [Off the Books: Station Economy Compatibility](https://steamcommunity.com/sharedfiles/filedetails/?id=3846399504), which also tells what differs.
- **Compatible with** [Probably a Farm Story](https://steamcommunity.com/sharedfiles/filedetails/?id=3832249311): goods still stack after a visit to a seller.
- **Compatible with** [Off the Books: Backpacks](https://steamcommunity.com/sharedfiles/filedetails/?id=3846397093): a backpack takes stacks once it has the stack size upgrade from that mod. Without that mod, switch off the setting that asks for the upgrade and every backpack takes them.
- **Compatible with** [Faucet Filter](https://steamcommunity.com/sharedfiles/filedetails/?id=3833421581): a stack dropped on its faucet gives one unit and keeps the rest.
- **Not compatible with** other stacking mods. Run one at a time, except with Station Economy: see the line above.
- Want to try it with another mod? Make a copy of your save first, and tell me on GitHub how it went.

The full player's guide is [dist/README.txt](dist/README.txt).

## Install

Subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3846399246) and Steam does the rest. Approve the mod and switch it on in the game's
Mods menu, then restart the game.

## Problems and ideas

Found a bug, or have an idea? Subscribe to [Off the Books: Bug-report](https://steamcommunity.com/sharedfiles/filedetails/?id=3866486741) and press F11 in the game. The report includes your mod list and Player.log, which I need to find the bug.
