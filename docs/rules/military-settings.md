# Military settings

This note records the settings of a player that the military buildings and the first castle read: the attackers, the occupation and the
kept minimum of each of four lines, and the number of defenders the castle wants. It covers their start values, the clicks of the
panels that change them, and the castle's handler that keeps its defenders. Addresses and routine names are in the
[Program index](program-index.md#simulation). The buildings that ask for knights are in [Military buildings](military-buildings.md).

**Emulated.** The start values, the castle's handler, and the reading of the hinterland occupation were emulated (`src/Adapters.Tests/Military/castle-defenders.txt`, `src/Adapters.Tests/Military/hinterland-occupation.txt`, below). The panel clicks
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
(`ProgramTablesImporter.MilitaryDefaults`) and refuses a program whose setup stores something else, or a line byte whose occupation is above 4 or whose kept minimum is above its occupation (as the basic set's reader does). The basic set states its own in
`content/basic/rules/buildings.jsonc`.

## The castle's handler

**Status:** confirmed for the routine's reads and writes and for the three cases, emulated for the sequences. The routine's countdown is
**not ported**. Its tail is ported (`CastleRoster.Tail`, [Storehouse](storehouse.md#in-the-engine)).

The first castle's handler (`Building_HandleCastle`, `0x42e7e0`) runs at each pass of the building table for a finished castle. It compares
the wanted count (`+0x18a`) with the count standing (`+0x18c`) and takes one case:

- **Equal:** it exchanges the levels of two knights where that makes the defence stronger. The defender of the highest level in the castle's
  list (the newest of equal levels) takes the job of the lowest waiting knight, and that knight takes the defender's, where the defender's level is at
  least two above it.
- **Fewer wanted than standing:** it sends the newest defender back. The settler leaves the building's list and waits in the castle again, and the
  standing count falls by 1.
- **More wanted than standing:** it posts the waiting knight of the highest level as a defender. Where none waits, it makes a waiting
  jobless settler a knight of the first level where the stock holds a sword and a shield, as the knights' request does
  ([Military buildings](military-buildings.md#the-request-for-a-knight)), and takes 1 off the item's word `+0x40` (the settlers without a job) with the sword
  and the shield. The new defender enters the state `0x4b` with a timer of 6000.

A defender in the state `0x4b` keeps the castle: its timer wraps draw from the generator like the knights inside a building, with the limit table
read at twice the knight's level.

The routine has a countdown (`+0x174`) that repeats the request for a knight from other storages. A game of one storage never
meets it. The routine ends in the tail that both storage handlers share (`0x42edb9`). The tail asks for a jobless settler and adds
the storage's gold to the player's sum (`+0x180`). The morale step reads that sum
([Gold and morale](military-gold.md#the-morale-step)).

**Emulated:** `src/Adapters.Tests/Military/castle-defenders.txt` records a guard hut and the castle in five scenarios: 3 defenders from the start
(900 passes), 3 and then 5 from pass 300, 5 and then 1 from pass 500, 5 wanted with no sword and no shield in the castle (600 passes), and a
castle whose first two knights are promoted (job bytes written by hand: levels 3 and 2) with 3 defenders and then 2 from pass 600 (900 passes).
The player word was written before a pass, as a click does. The lines hold the castle's knights in the slots 6, 7, and 8, the hut's bytes,
the nodes the player owns, the generator's words, and the words of the castle's storage; the scenario without weapons lists the jobless word
at each pass it moves. `KnightWalkTests` replays them with `SetSetting` commands at the same passes. The promoted scenario reaches the swap
(equal counts, a waiting knight of level 0 and a defender of level 2, slot 7: the defender's job and the waiting knight's exchange at pass 659;
the level 3 knight of slot 6 is inside the guard hut in the state `0x46` by then) and the limit read at twice the level (compared at level 2 only: the
promotion turn of the defender of slot 7). `src/Adapters.Tests/Military/hinterland-occupation.txt`
records a watchtower in two scenarios of 400 passes with the hinterland occupation written as the player word at `-4`: 0 from the start
(the watchtower wants 1 knight, not its default 2) and 3 and then 0 from pass 60 (it wants 4, then 1). The tests replay them with `SetSetting` of `hinterland-occupation`, so a building that
reads another line's occupation, or the catalog's fixed room, differs from the original.

**No weapons.** A castle that wants more defenders than stand, holds no waiting knight, and holds no sword or no shield clears the word of
the waiting jobless settler at each pass and makes no knight of it (the scenario without weapons: the jobless word of the storage is 0 after
the pass in which it would have been read, and no building's request finds a jobless settler). This is the original's behavior
(`0x42e98f`), confirmed by the emulator, and the engine's `PostDefender` clears the word as it does.

## Which games change

A castle's defenders enter every game of both sets: the settings start at 3 defenders, so the castle posts its first knights as defenders in
state `0x4b` at its first passes. The effects:

- The knights' turns in that state draw from the generator, so a game's generator words, the settlers' states, and every outcome that
  follows the generator (the geologist's signs) differ from a game without defenders.
- A building asks the castle for a knight and finds none waiting while the three knights are defenders. A game that needs a knight for a
  building sets the castle's defenders to 1 or gets knights from jobless settlers and weapons.
- The digest mixes the defenders (`Defenders[0]`) only where the count is not zero, so a game whose castle posts defenders has a digest that
  differs from one made before the defenders were ported, and a game whose castle posts none keeps its digest. The play scripts that pin a digest
  say so in their headers.
- A castle that wants more defenders than its knights and holds no sword or no shield (the case above) takes the jobless word at each pass.
  No building can then take a jobless settler for its work: a game that spends the castle's weapons on tools, or starts with none, and keeps
  more defenders wanted than knights, starves the buildings of workers until the weapons or knights arrive. A game that keeps its defenders at
  or below its knights, or holds a sword and a shield, is not touched.

## In the engine

- `MilitarySetting` names a setting, its range, and the line it belongs to. `MilitarySettings` holds the values of a player from the tables'
  defaults (`RuleTables.MilitaryDefaults`) and refuses a value out of its range, and an occupation below its kept minimum or a kept minimum
  above its occupation. The engine's `SetSetting` command (`Command.Military`) sets a value in one step: the click's step of 1 is a control of the
  views.
- `PlayerBlocks.Military` holds the settings of each player, and `PlayerBlocks.Defenders` the count standing. `CastleRoster.HandleCastle` is the
  handler.
- A building asks for the knights of the player's hinterland occupation: `BuildingEntry.OccupationRoom` is its room table, 5 values, and
  `KnightsWantedAt` reads it. A building reads the occupation of the line at its enemy distance. The basic set's
  `occupationRoom` states the table in data and is refused on a building without `knightRoom`.
- The attackers setting picks the knights of the attack: the weak take the lowest levels, the strong the highest ([The attack](military-attack.md#the-launch)).
  The kept minimums are read by the attack's count and launch.
- The history of the castle names each change as `name=value` (`SettingSet`), and of the knights it names `DefenderPosted`, `DefenderReleased`,
  and `DefendersSwapped`.
- A castle in a game of the History Edition set wants 3 defenders from the start. The tables the tests play (`TestProgram.Tables`) hold
  the install's start values with no defenders, so that the recordings of the original's other scenarios, which start from a zeroed player
  block, hold.
