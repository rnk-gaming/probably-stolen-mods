Off the Books: Machine Upgrades 3.5.1
RnK Gaming

WHAT IT DOES
You upgrade eleven machines by dragging materials onto a machine, as you upgrade the
game's Fridge. The available upgrades depend on the machine: storage, efficiency,
performance, quality, or a special upgrade such as the Animal Cage's Reinforced Bars.
Only the game's own materials are used. The mod needs no other mod.

HOW TO USE IT
Drag a material onto the machine. The machine's tooltip shows the levels under
"Upgrade:". With a mod that stacks the materials, a stack dropped on a machine is used
for as many upgrade steps as it has material for, one after the other, and the rest of
the stack stays where it was. A compacted material (block, tray, box or spool) is used
for every upgrade step it covers. Switch off the setting "Several upgrade steps per
dropped stack or compacted material" to get one step per drop.
Tinkerer's 20% chance that the material used is not consumed applies. What is not
consumed stays in the block, tray, box or spool, and the drop continues.

Compacted materials can also be used for several of the game's own upgrade steps and
repairs in one drop. The setting "Several of the game's own upgrade steps per dropped
compacted material" is switched on by default. Switched off, a compacted material
supplies one piece per drop.

THE UPGRADES
The same material gives the same effect where possible:
- Metal Ingot: Storage, +1 row per ingot, up to 12 rows. On machines with power, each
  ingot also raises the nightly energy use by 1.
- Electronic Parts (Common): Efficiency, +5% per step, 40 steps (200%).
- Wire: Performance.
Efficiency does not reduce a machine's energy use below 1. Low Power Mode can still set
the energy use to 0.
In the lists below, 40 x 5% means 40 upgrade steps of 5% each.

Furnace
- Storage (Metal Ingot), 6 steps: Input and Output 9x6 -> 9x12.
- Efficiency (Electronic Parts (Common)), 40 x 5%.
- Quality (Advanced Flux Agent), 20 x 10%.
- Batches (an empty Furnace), 5 steps: +1 batch per night each. A Turbo Booster runs
  all batches.

3D Printer
- Storage (Metal Ingot), 7 steps: Input 9x6 -> 9x12, Output 9x5 -> 9x12.
- Efficiency, 40 x 5%. Performance (Wire), 20 x 5%.
- Quality (Gun Parts), 25 x 4%.

Recycler
- Storage (Metal Ingot), 7 steps: Input and Output 7x5 -> 7x12.
- Efficiency (Electronic Parts (Common)), 40 x 5%.
- Performance (Wire), 8 x 25%: 4 to 12 items per night.
- Quality (Glass Cullet), 20 x 5%.
- Quality beyond a recipe's maximum yield has no further effect on that recipe.

Deconstructor
- Storage (Metal Ingot), 8 steps: Input 6x4 -> 6x12, Output 13x8 -> 13x12.
  Output reaches 12 rows at step 4; Input keeps expanding through step 8.
- Efficiency (Electronic Parts (Common)), 40 x 5%.
- Performance (Wire), 20 x 5%: 16 to 32 parts per night.
- Quality (Module Extractor (Basic)), 20 x 10%; the bonus to yield is half the Quality bonus.

Hydroponic System (also the Old Hydroponic System)
- Storage (Metal Ingot), 6 steps: Produce Output 9x6 -> 9x12.
- Efficiency, 40 x 5%. Performance (Wire), 20 x 10%.
- Quality (Chemical Supplies (Common)), 40 x 5%.
- Performance and Quality give half the listed bonuses on this machine.
- Upgrades have no effect inside Probably a Farm Story's Integrated Farm and cannot
  be added there.

Moisture Farm
- Efficiency, 40 x 5%. Performance (Wire), 20 x 5%.
- Quality (Water Filter), 150 x 1%: Pure Water at 150%.

Water Purifier
- Efficiency, 40 x 5%. Performance (Wire), 20 x 5%.
- Quality (Water Filter), 200 x 1%: Pure Water at 200%.

Evaporator
- Efficiency, 40 x 5%. Performance (Wire), 20 x 5%.

Cryptographic Desequencer
- Efficiency (PowerBloc), 8 x 25%.
- Performance (Module Extractor (Basic)), 8 x 25%.
- Output (an empty Cryptographic Desequencer), 3 steps: +1 copy of each finished card
  per step (x4 at most). The first card goes to the output slot; the extra copies go
  to the shop's storage.

Chem Finisher
- Storage (Metal Ingot), 8 steps: Output 6x4 -> 6x12.

Animal Cage
- Reinforced Bars (Module Extractor), three steps. Each step takes one third off the
  nightly wear; all three steps stop it. A used Module Extractor with a use left works;
  a spent or advanced one does not. Each step uses one extractor. The tooltip shows the
  steps made and the next material.
- Part of a night's wear carries to the next night: with one step, three nights that
  would each cost one durability cost two in total. Upgrade steps and the carried part
  are saved.

A Furnace or Desequencer used as an upgrade must be empty (an instruction note is fine)
and have no Module Bay Expansion Kit. The upgrades it has from this mod are lost, and its
value moves to the upgraded machine.

SETTINGS
All settings are in the Mods list and in Options, under Off the Books: Machine Upgrades.
- "Several upgrade steps per dropped stack or compacted material": switched on by
  default. Switched off, a loose stack is used for one step per drop and a compacted
  material supplies one piece per drop.
- "Several of the game's own upgrade steps per dropped compacted material": switched
  on by default. Switched off, the game's own upgrades and repairs use one piece per drop.
- "Animal Cage: Reinforced Bars": switched on by default. Switched off, the cage has
  its usual wear and cannot be upgraded. Steps already made stay saved and work again
  when the setting is switched on.

WHAT IT CHANGES
- Upgrade levels are stored on the machine in your save.
- Each upgrade adds the material's value to the machine, like the game's Fridge.
- Tinkerer's 20% chance that the material used is not consumed applies.

BEFORE YOU REMOVE THIS MOD
Empty upgraded machines first. Without the mod the storage returns to its usual size,
and items in the extra rows can be lost.
The Recycler's Input and Output return to 7x5. The Deconstructor's Input returns to
6x4 and its Output to 13x8.
A machine keeps the higher energy use of its Storage upgrade (one per level) after
the mod is removed.
An Animal Cage returns to its usual nightly wear. Its saved Reinforced Bars steps
remain on the cage and work again if the mod is put back.

OTHER MODS
- Probably a Farm Story: the Furnace's extra batches also apply to Ironfruit smelting.

WHEN SOMETHING SEEMS WRONG
Player.log shows a line starting with [Machine Upgrades] when the mod meets a fault.

TRANSLATIONS
Translations are very welcome: every text is in Localization/en.csv. Send a translated
copy on GitHub: https://github.com/rnk-gaming/probably-stolen-mods/discussions/59
