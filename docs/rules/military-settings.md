# Military settings

This note records the settings of a player that the military buildings and the first castle read: the attackers, the occupation and the
kept minimum of each of four lines, and the number of defenders the castle wants. It covers their start values, the clicks of the
panels that change them, and the castle's handler that keeps its defenders. Addresses and routine names are in the
[Program index](program-index.md#simulation). The buildings that ask for knights are in [Military buildings](military-buildings.md).

**Emulated.** The start values and the castle's handler were emulated (`src/Adapters.Tests/castle-defenders.txt`, below). The panel clicks
were read from the code and not emulated: their effect is a write of one value in the player block, which the engine's command
makes in one step.

## The settings

**Status:** confirmed for the player block's fields, their ranges, and their writers. The names are **inferred** (INV-0006): the program
holds no text for them.

A player block holds, in front of its first field, four bytes of one **line** each. The high nibble of a byte is the **occupation** the
player wants for the buildings of that line (0 to 4, an index into a building's room table, [Military buildings](military-buildings.md#the-request-for-a-knight)).
The low nibble is the **kept minimum** (0 to 4): the number of knights the line's buildings keep when they send knights out. The
lines run from the byte at `-4` to the byte at `-1`, from the buildings far from an enemy to the buildings at the front. The engine names
them the hinterland, the third line, the second line, and the front line (**inferred**). A building's line is its enemy distance, 0 to 3
([Military buildings](military-buildings.md#the-request-for-a-knight)).

Two more fields hold the rest:

- **Attackers:** bit 1 of the player block's byte 2. Set means strong attackers, clear weak attackers. It is read by the attack, which this
  note does not cover.
- **Castle defenders:** the word at `+0x18a`, the number of knights the first castle keeps as its defence. A second word at `+0x18c` counts
  those now standing in the castle's list.

| Setting | Range | Start value | Clicks that write it |
|---|---|---|---|
| attackers | 0 or 1 | 0 (weak) | `0x4478e2` clears the bit, `0x44791c` sets it |
| occupation, each line | 0 to 4 | 1, 2, 3, 4 | `0x448c72` lowers by 1 (refused at the kept minimum), `0x448cc7` raises by 1 (refused at 4) |
| kept minimum, each line | 0 to 4 | 0, 1, 2, 3 | `0x448d10` lowers by 1 (refused at 0), `0x448d55` raises by 1 (refused at the occupation) |
| castle defenders | 1 to 99 | 3 | `0x447699` lowers by 1 (refused at 1), `0x4476cc` raises by 1 (refused at 99) |

The occupation never falls below the kept minimum of its line, and the kept minimum never rises above its occupation. Each click that
changes a value also redraws the panel (it writes the panel's redraw word `0x1f`, or `0x2d` for the attackers and the defenders).

**Start values.** The player setup (`0x42055e`) stores the four line bytes (the occupations 1 to 4 and the kept minima 0 to 3, from the
hinterland to the front line) and the word of the castle's defenders (3). It stores no choice of attackers: the setup clears the player byte
that holds the bit, so the attackers start weak. The importer reads the stored values from the program's code
(`ProgramTablesImporter.MilitaryDefaults`) and refuses a program whose setup stores something else. The basic set states its own in
`content/basic/rules/buildings.jsonc`.

## The castle's handler

**Status:** confirmed for the routine's reads and writes and for the three cases, emulated for the sequences. The routine's countdown and
tail are **not ported**.

The first castle's handler (`Building_HandleCastle`, `0x42e7e0`) runs at each pass of the building table for a finished castle. It compares
the wanted count (`+0x18a`) with the count standing (`+0x18c`) and takes one case:

- **Equal:** it exchanges the levels of two knights where that makes the defence stronger. The defender of the highest level in the castle's
  list (the newest of equal levels) takes the job of the lowest waiting knight, and that knight takes the defender's, where the defender's level is at
  least two above it.
- **Fewer wanted than standing:** it sends the newest defender back: the settler leaves the building's list, waits in the castle again, and the
  standing count falls by 1.
- **More wanted than standing:** it posts the waiting knight of the highest level as a defender. Where none waits, it makes a waiting
  jobless settler a knight of the first level where the stock holds a sword and a shield, as the knights' request does
  ([Military buildings](military-buildings.md#the-request-for-a-knight)). The new defender enters the state `0x4b` with a timer of 6000.

A defender in the state `0x4b` keeps the castle: its timer wraps draw from the generator like the knights inside a building, with the limit table
read at twice the knight's level.

The routine has a countdown (`+0x174`) that repeats the request for a knight from other storages, and a tail that asks for a jobless
settler and sums the gold the castle holds (`+0x180`). A game of one storage never meets the first, and the gold has no reader yet.

**Emulated:** `src/Adapters.Tests/castle-defenders.txt` records a guard hut and the castle in three scenarios of 900 passes: 3 defenders from
the start, 3 and then 5 from pass 300, and 5 and then 1 from pass 500. The player word was written before a pass, as a click does. The lines
hold the castle's knights in the slots 6, 7, and 8, the hut's bytes, the nodes the player owns, the generator's words, and the words of the
castle's storage. `KnightWalkTests` replays them with `SetSetting` commands at the same passes.

## In the engine

- `MilitarySetting` names a setting, its range, and the line it belongs to. `MilitarySettings` holds the values of a player from the tables'
  defaults (`RuleTables.MilitaryDefaults`) and refuses a value out of its range, and an occupation below its kept minimum or a kept minimum
  above its occupation. The engine's `SetSetting` command (`Command.Military`) sets a value in one step: the click's step of 1 is a control of the
  views.
- `PlayerBlocks.Military` holds the settings of each player, and `PlayerBlocks.Defenders` the count standing. `CastleRoster.HandleCastle` is the
  handler.
- A building asks for the knights of the player's hinterland occupation: `BuildingEntry.OccupationRoom` is its room table, 5 values, and
  `KnightsWantedAt` reads it. The engine keeps no enemy distance, so every building reads the hinterland's occupation. The basic set's
  `occupationRoom` states the table in data and is refused on a building without `knightRoom`.
- The attackers have a value and no reader: the attack is not built.
- The history of the castle names each change as `name=value` (`SettingSet`), and of the knights it names `DefenderPosted`, `DefenderReleased`,
  and `DefendersSwapped`.
- A castle in a game of the History Edition set wants 3 defenders from the start. The tables the tests play (`TestProgram.Tables`) hold
  the install's start values with no defenders, so that the recordings of the original's other scenarios, which start from a zeroed player
  block, hold.
