Off the Books: Machine Upgrades 3.4.1

WHAT IT DOES
You upgrade nine machines by dragging materials onto the closed machine item, as you
upgrade the game's Fridge. The available upgrades depend on the machine: storage,
efficiency, performance, quality, or a special upgrade such as the Animal Cage's
Reinforced Bars. Only the game's own materials are used. The mod needs no other mod.

HOW TO USE IT
Drag a material onto the machine. The machine's tooltip shows the levels under
"Upgrade:". With a mod that stacks the materials, a stack dropped on a machine adds
as many upgrade steps as it has material for, one after the other, and the rest of the
stack stays where it was. Switch this off with "A dropped stack can complete several
upgrade steps" to get one step per drop.

THE UPGRADES
The same material gives the same effect where possible:
- Metal Ingot: Storage, +1 row per ingot, up to 12 rows. On machines with power, each
  ingot also raises the nightly energy use by 1.
- Electronic Parts (Common): Efficiency, +5% per step, 40 steps (200%).
- Wire: Performance.
Efficiency does not reduce a machine's energy use below 1. Low Power Mode can still set
it to 0.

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

Hydroponic System (also the Old Hydroponic System)
- Storage (Metal Ingot), 6 steps: Produce Output 9x6 -> 9x12.
- Efficiency, 40 x 5%. Performance (Wire), 20 x 10%.
- Quality (Chemical Supplies (Common)), 40 x 5%.
- Performance and Quality count half on this machine.
- Upgrades have no effect inside Probably a Farm Story's Integrated Farm and cannot
  be added there.

Moisture Farm
- Efficiency, 40 x 5%. Performance (Wire), 20 x 5%.
- Quality (Water Filter), 150 x 1%: Pure Water at 150%.

Water Purifier
- Efficiency, 40 x 5%. Performance (Wire), 20 x 5%.
- Quality (Water Filter), 200 x 1%: 100% pure water at 200%.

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
- Reinforced Bars (Module Extractor), 3 steps. Each takes one third off the usual
  nightly durability loss; all three stop it. A used extractor with a use left works;
  a spent or advanced extractor does not. Each step uses one extractor, with the
  Tinkerer chance to keep it. The tooltip shows the bought steps and the next material.
- Fractions carry to the next night: at one step, three nights that would each cost
  one durability cost two in total. Upgrade steps and partial durability loss are saved.

A Furnace or Desequencer used as an upgrade must be empty (an instruction note is fine)
and have no Module Bay Expansion Kit. Its own upgrades from this mod are lost, and its
value moves to the upgraded machine.

WHAT IT CHANGES IN A SAVE AND IN THE ECONOMY
- Upgrade levels are stored on the machine in your save.
- Each upgrade adds the material's value to the machine, like the game's Fridge.
- The Tinkerer perk's 20% chance to keep the material applies.

IF YOU USE OTHER MODS
- Probably a Farm Story: the Furnace's extra batches also apply to its Ironfruit
  smelting.

SETTINGS
The settings are in the Mods list and Options, under Off the Books: Machine Upgrades.
- "A dropped stack can complete several upgrade steps": on by default, one step per
  drop when off.
- "Reinforced Bars" for the Animal Cage: on by default. When off, the cage has its usual
  wear and cannot be upgraded. Bought steps stay saved and work again when switched on.

BEFORE YOU REMOVE THIS MOD
Empty upgraded machines first. Without the mod the grids return to their usual size,
and items in the extra rows can be lost.
A machine keeps the higher energy use of its Storage upgrade (one per level) after
the mod is removed.
An Animal Cage returns to its usual nightly wear. Its saved Reinforced Bars steps
remain on the cage and work again if the mod is put back.

WHEN SOMETHING SEEMS WRONG
Player.log shows a line starting with [Machine Upgrades] when the mod meets a fault.

TRANSLATIONS
Translations are very welcome: every text is in Localization/en.csv. Send a translated
copy on GitHub: https://github.com/rnk-gaming/probably-stolen-mods/issues
