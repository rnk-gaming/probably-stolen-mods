# Off the Books: Stacking

![Off the Books: Stacking](../../pictures/off-the-books-stacking-976x544.png)

Matching goods stack in one slot, with a limit for each kind.

| | |
|---|---|
| Mod id | `rnk.stacking` |
| Version | 1.16.0 |
| Needs | Nothing. Works with Station Economy when it runs. |

## What you get

- **What stacks:** goods in general, including food, ammunition, household goods, substances, materials, medicine and key cards. The exceptions are below.
- **How many:** a limit for each kind of goods. From the start it is 20 for materials, 10 for medical items, food, household goods, substances and access cards, 50 for ammunition and 5 for everything else.
- **Where:** the shop, its showcase and the back room, storage bays, smuggler's bays, machine bays, crates, what you carry on a night out, and backpacks that have the stack size upgrade. In the showcase the game counts a stack as one item of its kind, and its value in full.
- **Using a stack:** a stack sells and counts as the number of items in it. A machine takes what it needs, a lock takes one card, a request or a barter takes what it asks for and leaves the rest.
- Activating a stack uses one unit. Using an item changes that one item, which then lies apart from the stack; the stack keeps the rest. Something used on a stack changes one item of it. If the use changes nothing, the stack stays together. Split the stack first if a mod's item asks for confirmation in a window of its own. When a use changes or moves an item, unused units go where the stack lay, then to the shop's storage. What finds no room stays on the used item and shares its change or move; the log says which goods and how many units stayed.
- Goods with durability stack when their durability is equal. Using one wears one unit, which then lies beside the stack. If there is no room there, the unused units go to the shop's storage. What finds no room stays on the used item and takes the wear with it; the log says which goods and how many units stayed.
- **Splitting:** scroll while you drag. An item split off a stack keeps its picture and size.
- Clean and stolen goods stay apart, and so do different purities. Empty bottles and other empty liquid containers of one kind stack, whatever they held.

## What stacks

- Containers and items with contents or an inventory inside.
- Items you switch on or set up from their slot.
- Liquor, lottery tickets and scratch cards.
- Cigarettes added by a tobacco mod.

## Options

In the Mods list and in Options, under **Off the Books: Stacking**. Category limits run from 1 to 99 and apply to food, ammunition, household goods, substances and other items as well. Choose where stacking is allowed. Stack full packs of materials: full packs (20 units) of the same material stack, with a separate stack limit. Extra items override the usual item refusals; containers and items with contents are still refused. Extra items can use this mod's rule alongside an existing stack rule. Excluded items form no new stacks and take no more units, including items on the extra list. These two lists apply when [Station Economy](https://steamcommunity.com/sharedfiles/filedetails/?id=3838352344) is not running.

## Good to know

- Split your stacks, including stacks of packs, before you switch off or remove the mod. Without it a stack is one item.
- It works alone. With Station Economy it lets that mod do the stacking and adds its own places and limits.
- Apart from Station Economy, run one stacking mod at a time.

## Other mods

- **Compatible with** [Station Economy](https://steamcommunity.com/sharedfiles/filedetails/?id=3838352344): detected automatically. Station Economy then does the stacking, and this mod adds its own places and limits. Goods stack whether Station Economy's own item stacking switch is on or off; its switch shows on while this mod keeps stacking on, and the setting "Keep stacking on with Station Economy" switches that off. Every unit of a stack in the showcase counts towards the tier of buyer who visits.
- **Compatible with** [Probably a Farm Story](https://steamcommunity.com/sharedfiles/filedetails/?id=3832249311): goods still stack after a visit to a seller.
- **Compatible with** [Off the Books: Backpacks](https://steamcommunity.com/sharedfiles/filedetails/?id=3846397093): a backpack takes stacks once it has the stack size upgrade from that mod. Without that mod, switch off the setting that asks for the upgrade and every backpack takes them.
- **Not compatible with** another mod that stacks items, apart from Station Economy. Run one at a time.
- Want to try it with another mod? Make a copy of your save first, and tell me on GitHub how it went.

The full player's guide is [dist/README.txt](dist/README.txt).

## Install

Subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3846399246) and Steam does the rest. Approve the mod and switch it on in the game's
Mods menu, then restart the game.

## Problems and ideas

Open an [issue](https://github.com/rnk-gaming/probably-stolen-mods/issues). That is where I keep track of things.
