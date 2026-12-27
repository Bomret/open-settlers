# Military buildings

This note records the three military building types of the program: the guard hut, the watchtower, and the large castle. It covers
their size, materials, doors, and drawing, and the room each has for knights. It also covers the call that ends their construction, the
request for a knight, the knight's arrival, and the knights inside. How an occupied building claims territory is in [Territory](territory.md).
Addresses and routine names are in the [Program index](program-index.md#simulation).
The placement, the materials, and the builder are in [Build sites](build-sites.md), [Materials](construction-materials.md), and
[Construction](construction.md).

**Emulated.** The table values of the first sections were not emulated. A peek of the tables with the emulator
(`tools/GhidraDump/emulate.py`) would give the same bytes the importer reads from `Siedler1.exe` at run time. The tests that read the
install pin them (`ProgramTablesTests`). The request, the arrival, and the knights inside were emulated
(`src/Adapters.Tests/Military/knight-walks.txt`, below).

## Terms of the building's bytes

The building's item holds the bytes that the sections below name. The engine keeps them as typed fields.

- **Status byte:** byte 5 of the item. Its bit 4 is **Occupied**, set when the first knight arrives. Its two low bits are the enemy distance.
  Its bits 2, 6, and 7 are named where they are used. Bits 2 and 7 are the flags of the request. Bit 6 has no recovered meaning.
- **Counts:** byte 8 of the item. The low nibble is the number of knights on the way, and the high nibble is the number of knights inside.
  The value `0xff` marks the first castle.
- **Settler inside:** the word at 10 of the item, the slot of the first settler in the building's list. The word 0 means none.
- **Setting:** an index into the room table, from 0 to 4. It is the occupation of the building's line: the high nibble of the player's byte
  at `-4 + distance`, where the distance is the enemy distance of the status byte. The handlers load that byte with one indexed load
  (`0x42ef83`, `0x42f007`, `0x42f08b`, below), so the distance indexes the four line bytes and is no number added to a nibble
  ([Military settings](military-settings.md)).

## The three types

**Status:** confirmed for the table values, the handler entries, and the drawn objects. The names are **inferred** (INV-0006). The
next section gives the evidence.

The handler of a finished type is entry *type* of the jump table `Building_TypeJumpTable` (`0x42cd1d`). The handler of a site is
entry *type* plus `0x20`.

| Type | Name | Size | Planks, stones | Door, standing and constructing | Order word, steps | Finished handler | Site handler |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0xb | guard hut | small | 1, 1 | 18 and 1 | `2`, `0x1000` and `0x1000` | `0x42ef4c` | `0x42d55f` (entry `0x2b`) |
| 0x15 | watchtower | large | 2, 3 | 15 and 1 | `0x1c`, `0x800` and `0x556` | `0x42efd0` | `0x42d328` (entry `0x35`) |
| 0x16 | large castle | large | 5, 5 | 20 and 1 | `0x1f0`, `0x400` and `0x2ab` | `0x42f054` | `0x42d328` (entry `0x36`) |

- The size is the byte of `Building_SizeTable` (`0x42d307`): 1 small, 2 large.
- A small site goes through the site handler `Building_HandleConstruction` (`0x42d55f`). A large site goes first through
  `Building_HandleLargeConstruction` (`0x42d328`), as every type of that size does
  ([Materials](construction-materials.md#the-building-passs-turn-of-a-site)). So a guard hut site is built without a
  digger, and a watchtower and a large castle site wait for one ([Digging](digging.md)).
- The planks and stones are the two bytes of `Building_NeedsTable` (`0x449f18`), read by `Building_Place` (`0x449a63`).
- The doors are the bytes of `Building_DoorSpeeds` (`0x43c92b`) at the type and at the type plus `0x20`. The constructing door is 1
  for every type.
- The order word of `Builder_MaterialOrder` (`0x43f0ba`) has a set bit for each turn that takes a stone. The guard hut takes a plank,
  then a stone. The watchtower takes two planks, then three stones. The large castle takes four planks, then five stones, then the
  fifth plank.
- The steps are the two words of `Builder_BlowSteps` (`0x43f0fa`). The guard hut takes 16 blows. The watchtower takes 16 before
  the word reaches `0x8000` and 24 after. The large castle takes 32 and 48.
- The builder of the large castle takes the second figure, which the mask at `0x43ceb4` selects
  ([Construction](construction.md#the-builders-turn)). The builder of the others does not.
- The three types ask for no worker. Their handlers load no job ([Food buildings](food-buildings.md#the-six-types)).

### The evidence for the names

**Status:** **inferred.** The manual of the install, `THE SETTLERS - Manual-EN.pdf`, calls the three buildings the guard hut, the
watch tower, and the castle. PDF page 40 says "have your settlers construct a guard hut, a watch tower and a castle". PDF page 41 says a hut can
contain 3 knights, a watch tower 6 knights, and a castle 12 knights. PDF page 53 says that guard huts cannot be
constructed in the mountains. The program carries no name for a type. The handlers' room (below) gives the order of the three.
The room of 3, 6, and 12 knights matches the guard hut, the watchtower, and the castle in the manual's order. The sizes small, large, and
large match the manual's pictures. The program's first castle is the type `0x18`. So the engine calls the third type the large castle
to tell it from the first castle, a name of its own.

## The room for knights

**Status:** the tables are confirmed. Their reading as a building's room is **inferred**.

Each of the three handlers reads two things before it does the rest. It picks a byte from a table of ten bytes. The handler of the guard
hut loads the table at `0x42efc6`, the watchtower's handler loads `0x42f04a`, and the large castle's handler loads `0x42f0cb`.
The index is the setting (a number from 0 to 4), plus 5 where a table-half bit of the building is set. That bit has no recovered
meaning, and the engine never sets it. The handler then stores a small number, 2, 4, or 8, in a scratch word: the gold the building holds
([Gold and morale](military-gold.md#what-a-military-building-holds)).
The five bytes of the first half of each table, for the settings 0 to 4, are:

| Type | Bytes for the settings 0 to 4 | Bytes with the table-half bit set | Scratch word (the gold room) |
| --- | --- | --- | --- |
| 0xb | 1, 1, 2, 2, 3 | 1, 1, 1, 1, 2 | 2 |
| 0x15 | 1, 2, 3, 4, 6 | 1, 1, 2, 3, 4 | 4 |
| 0x16 | 1, 3, 6, 9, 12 | 1, 2, 4, 6, 8 | 8 |

The largest byte of the first half is the number of knights the manual names for the building: 3, 6, and 12. The engine takes it as the
room of the type, its **knight room** (`BuildingEntry.KnightRoom`). It is the fact the type's entry holds. The scratch word is no smaller
room for knights: it is the gold the building holds (`BuildingEntry.GoldRoom`), which the manual names as 2, 4, and 8 (page 79). The request for a
knight (below) reads the setting and the byte. The manual (PDF page 41) says the height of the flag
flown on the building shows its occupation rate.

## What the site needs of the node

**Status:** confirmed for the evaluator, **inferred** for the use of its result in the click.

The evaluator `BuildSite_Evaluate` (`0x44b6e6`) and its helper `BuildSite_EvaluateBuilding` (`0x44bd72`) do not know the type.
They judge a node, and `BuildSite_Evaluate` leaves a site value ([Build sites](build-sites.md#the-site)). A node with a mountain around it
leaves the site 2, which the build overlay draws as a mine. Sites 3 and 4 are the small and the large building's. The click that
chooses a building from the panel is not recovered ([Build sites](build-sites.md)). So the engine reads the size rule the food types
use: a small type needs a site of 3 or 4, and a large type needs a site of 4. A guard hut is small, so it is refused in the mountains, as the
manual's PDF page 53 says. A watchtower and a large castle need the site of a large building. This is a **stand-in** for the panel's
check.

## The drawing

**Status:** confirmed.

`Building_Draw` (`0x44e329`) draws a building by its type byte through the jump table at `0x44e3aa`. The stub of each military type
(`0x44ec2f`, `0x44f5dd`, and `0x44f6b0`) tests the settler inside. With the word 0 it draws one
object and nothing else: 171 for the guard hut, 158 for the watchtower, and 152 for the large castle, the entries of the finished table
`0x44fd16`. With the word not 0 it draws more. The knight inside is a settler of the engine and draws as one. A site draws as every site does
([Construction](construction.md#drawing-a-site)). It draws the ground (object 144), then the base (object 145), then the scaffold of the
table at `0x44fcfe`, then the finished object grown over it. The scaffold objects are 186 for the guard hut (the huts' small scaffold),
179 for the watchtower, and 175 for the large castle.

**The flag's mark.** **Status:** confirmed. With a knight inside (word 10 of the building not 0) each stub draws a second object after the building:
the object 182 plus 4 times the enemy distance plus the clock's phase (the counter at `+0x206` shifted right by 3, masked to 0 to 3), the entries 502 to
517 through `0x44de9a`. It stands at the node's column times 8 less 14 (guard hut, `0x44ec8f`), plus 13 (watchtower, `0x44f63d`), or less 12 (large
castle, `0x44f72d`), and the node's row plus 2, less 18, or less 21, raised by the knights inside: 2 pixels each in the guard hut, 1 in the watchtower,
and 1 for each 2 in the large castle (the high nibble of byte 8, shifted right by 3, 4, or 5). **Engine:** `ObjectDraws.DistanceMarkOf` builds a
`DistanceMarkDraw`; the History Edition source draws the entries by `ObjectSprites.DistanceMarkEntry`, the basic set draws `mark/<distance>/<phase>`
stand-ins. The engine places the mark for the three original types only (the offsets are the stubs' own constants, and no catalog entry holds a
mark placement); a type a catalog adds flies none. The cross on an attackable building is the mark at the enemy distance 3 ([The attack](military-attack.md#the-cross)).

## The end of the construction

**Status:** confirmed, **emulated** for what it writes (the next section).

`0x43ef20` ends a site's construction ([Construction](construction.md#the-finished-building-asks-for-its-worker)). For the types 0xb, 0x15, and 0x16 it then calls `0x45f402`
with the building's item, its column, and its row. The routine scans three groups of nodes around the building, of 60, 12, and 18
nodes. It reads a table of offsets at `0x45f565` over the spiral table at game state `+0xc4`.
At the first group in which a node has an owner other than the building's player it stops. It writes the number of the group
counting down into the two low bits of the status byte: 3 for the first group, 2 for the second, and 1 for the third.
Where no node has another owner it writes 0. A node with no owner counts for nothing.

## The enemy distance

**Status:** confirmed, **emulated**.

The two bits are the enemy's distance the manual describes on PDF page 41, the icon on the flag flown on the
building. They are the building's two bits, and the flag item is not touched. The castle placement (`0x442630`, `0x442704`) calls the routine too.

The engine keeps the two bits as `Building.EnemyDistance`. `Territory.ScanEnemyDistance` runs the scan over the offsets the importer reads from `0x45f565` (`EnemyScan`),
when a building is finished, placed finished by a layout, or captured. `Territory.Update` rescans every castle and military building in reach (territory.md).
**Emulated:** `src/Adapters.Tests/Military/enemy-distances.txt` (the `mission` verb with `dist`: the buildings of a second party after each placement, and the castle where no other
owner stands near), `src/Adapters.Tests/Military/castle-placement-distances.txt` (the `mission` verb with `distfirst`: the castle at its placement with another party's land in the first,
second, and third group), and `src/Adapters.Tests/Military/construction-scan.txt` (the `construct` verb with the click `e@`: the status bits of a site's building when its construction ends,
with another party's land in the first group). The importer test compares the 60, 12, and 18 offsets with the emulator's. The recordings put another
party's land in the first, second, and third group of the castle and in the first group of a finished site's building. No recording holds a finished site's building with
no other owner in reach or with the other party's land in the second or third group: the scan is the same over the same offsets as the castle's.

## The first castle is another type

The first castle is the type `0x18`. Its jump-table entry is `0x42e7e0`, and its type byte is `0x60` standing and `0xe0` under
construction ([Castle](castle.md)). It is a storage, and the program branches on its type in the removal, the walk of the settlers, and
the building pass. The large castle, the type `0x16`, is none of these. Its object on the node is the large building's, as every large
type has, and the remove click takes it down as a building ([Removal](removal.md)). The engine tells them by stable name and by the facts
of their entries (INV-0014). `BuildingEntry.IsStorage` is true for the first castle only.

## In the engine

- `BuildingType.GuardHut`, `BuildingType.Watchtower`, and `BuildingType.LargeCastle` name the types. `BuildingTables` gives them their codes
  and the evidence for their names. `ProgramTablesImporter` reads their size, needs, doors, order, steps, and knight room.
- `BuildingEntry.KnightRoom` is the room of a type: 0 for a type that is no military building.
- `content/basic/rules/buildings.jsonc` states stand-in values for the basic set, read by `StandInRules`. They are of the project's own
  making and differ from the program's.
- `BuildingPlacement.Types` lists the original's types the placement builds. `BuildingPlacement.PlaceableOf` adds the types a content set's catalog adds. The build panel, the placement command, the drawing, and the layout's
  `buildings` entry take that list ([Layouts](layouts.md)).
- A finished military building asks the castle for knights (`CastleRoster.HandleMilitary`, `RequestKnight`). A knight that arrives occupies it
  (`KnightRules.Start`). A layout can stand knights inside at once ([Territory](territory.md#occupied-buildings-in-a-layout)). `Building.EnemyDistance` holds the border bits.
- `BuildingEntry.OccupationRoom` is the room table of a type, the five values the occupation indexes, and `KnightsWantedAt` reads one. A finished building
  asks for the value at the occupation of the line of its enemy distance ([Military settings](military-settings.md)), 1, 2, or 3 at the start for the three types
  of the program's tables. The basic set's `occupationRoom` states the table and is refused on a building without `knightRoom`.
- `Building.KnightsComing` is the low nibble of byte 8. `KnightInside` is the state of a knight inside, named by its `KnightPost`.

## The request for a knight

**Status:** confirmed for the routine and for the reading of the player bytes as an occupation setting (the clicks of the panels write them,
[Military settings](military-settings.md)).

The three handlers jump to one tail (`0x42f0d5`, `Building_HandleMilitary`) with the byte they picked in the register and the scratch word
(2, 4, or 8). The byte is the number of knights the building wants. Each handler reads the setting before it jumps: the high nibble of the player's byte
at `-4 + distance`, the building's enemy distance (0 to 3, the two low bits of its status byte) as the index of the load (`mov al, [ebx + esi - 4]` at
`0x42ef83` in the guard hut's handler, `0x42f007` in the watchtower's, `0x42f08b` in the large castle's). It gains 5 where bit 4 of player byte 2 is set. No recovered code sets that bit.

`0x42055e` writes the four line bytes (occupations 1 to 4, kept minima 0 to 3) for each player in the game
([Military settings](military-settings.md)). So a building with no enemy near (distance 0) reads the table at the setting 1. A building with an enemy
at distance 3 reads the setting 4. The setting 1 gives the **default occupation**: 1 knight in a guard hut, 2 in a watchtower, and 3 in a large
castle. The room tables of the program give 1, 1, and 1 at the setting 0, 2, 3, and 6 at the setting 2, 2, 4, and 9 at the setting 3, and 3, 6, and 12
at the setting 4 (`BuildingEntry.OccupationRoom`).
The engine reads the table at the occupation of the line at the building's enemy distance (`Building.EnemyDistance`, `Players.Military.OccupationOf`).

The tail adds the building's two counts, the knights on the way and the knights inside. Where the sum is below the wanted number
and bit 2 of the status byte is clear, the tail calls `Building_RequestWorker` (`0x42be63`) with the job -1. It sets bit 2
where the call finds nothing. The retry scan of the main pass clears bit 2 again, so a building with no knight to come asks again
([Settlers](settlers.md#the-pass)).

Where bit 6 of the status byte is set, the tail also keeps the building's gold and writes the rank of the flag's request for gold (byte `0x45`):
[Gold and morale](military-gold.md#the-request-for-gold).

## The knight sent out

**Status:** confirmed, **emulated**.

Where more knights stand inside than the building wants, the tail sends the knight of the lowest level out
(state 7, byte 11 `0xfe`, byte 8 less `0x10`), where the node of the building's flag (the south-east neighbor) holds no settler. It picks the lowest job byte (`& 0x7c`),
the newest of the list first, with a strict compare. The knight leaves the list, takes mode `0xfe` and the next state 2, and walks home as a worker does. The tail tests
no road, no storage, and no player: the same code runs for each building.
**Emulated:** the scenario `watchtower-surplus-lowest` of `src/Adapters.Tests/Military/military-tail.txt` (a road to the castle); the scenario `watchtower-no-road` of
`src/Adapters.Tests/Military/knight-no-road.txt` (the road is taken down after the three knights stand inside: the knight steps out in state 7, and its next states are 5 with mode
`0xfe` again, where the knight with a road walks on in state 2); the scenario `second-party-surplus` of `src/Adapters.Tests/Military/second-party-passes.txt` (a second party's
guard hut, which has no road at all: the knight steps out in state 7 and is then in state 5). The engine's `CastleRoster.SendKnightOut` sends the knight the same way in each case.

The second party's occupation bytes decide whether its building sends anyone out. The mission start writes `0x44444444` for player 1: occupation 4 on every line, so the
building wants its full room at every enemy distance, and holds all its knights. **Emulated:** the scenarios `second-party-full-room-distance-1`, `-2`, and `-1-near` of
`second-party-passes.txt` (120 passes, no knight moves).

**The hand-out.** `0x42be63` with a negative job searches the flags as for a worker. At a storage's flag it takes the waiting knight of the highest
level. It reads the storage's words at `0x76`, `0x74`, `0x72`, `0x70`, and `0x6e` (the jobs 26 to 22) in that order, and clears the word.

Where none waits, the search takes a waiting settler without a job (word `0x6c`) if the storage holds a sword and a shield (words `0x36` and `0x38`).
It makes the settler job 22, takes the sword and the shield, and lowers the storage's word `0x40`. The player counts of settlers and knights
(`-0x10`, `-0xe`, `+0x11a`) move.

In both cases the building's byte 8 gains 1 (a knight on the way) and bit 7 of its status byte is cleared. The settler takes mode
`0xff`, the building's flag as target, and state 15. The storage's counter at `0x4a` gains 1. The knight then leaves the castle and walks as a worker
does ([Settlers](settlers.md#walking-home), the walk to a hut). It takes state 15, then steps, then state 2 along the roads, then the step into the building at its flag
(`0x43c7c2`), and then state 4.

**Emulated:** `src/Adapters.Tests/Military/knight-walks.txt` records the scenarios. They hold the three castle knights, the building's bytes, the nodes the player owns, and the castle storage's words.
The storage's words are the swords, the shields, the counter at `0x4a`, the jobless word, and the knight words at `0x6e` to `0x76`. They also hold the generator's words, over 2400 passes.
The knight's states on the way are those of every worker.

## The knight's arrival

**Status:** confirmed.

State 4 at the door runs the job's start routine. For the jobs 22 to 26 it is `0x43d6e9` (`Knight_Start`). With byte 11 `0xfe` the knight goes into
the storage as every job does. A building that burns sends it home (state 0x19). Otherwise it clears its node's settler word and pushes itself on the building's
list. The word 10 of the building takes its slot, and its own word 14 takes the old head.

Where byte 8 of the building is `0xff` (the first castle), the knight takes state `0x4b` with the timer 6000, the player's count of
standing defenders (`+0x18c`) rises by 1, and the routine ends (`0x43d788` to `0x43d7c9`): the castle is no first entry. A defender that won
at the castle's flag comes back this way ([The fight](military-fight.md#at-the-end-at-a-flag)). A military building adds `0x0f` to byte 8, so one knight fewer is on the way and one more is inside.
The type byte picks the state through a compare chain at `0x43d7e8` ([program index](program-index.md), `Knight_Start`). A guard hut (type byte `0x2c`) gives state `0x46`. A watchtower (type byte `0x54`) gives state `0x47`. Every other military type gives state `0x48`. The knight's timer is 6000.
The engine calls the state of a knight inside its post (`KnightPost`). The posts are the guard hut, the watchtower, the large castle, and the castle defender (`0x4b`). The engine follows the program's chain (`KnightRules.StateOf`): the guard hut gives its own post, the watchtower its own, and every other military type, a type a content set adds included, the large castle's post (`0x48`).

Where bit 4 of the status byte (**Occupied**) was clear, the routine sets it and posts a message to the player. It writes the
flag's request bytes (`0x42` 0, `0x44` 8, `0x45` 0) and copies the settler counts of the four players. It calls `Territory_Update` for the building's node
([Territory](territory.md)), and then it compares the counts again (`0x43dc87`). The later knights only join the list and the counts.
The engine runs the update for the first knight. It ports none of the messages, the flag bytes, or the counts.

## The knights inside

**Status:** confirmed, **emulated** (`src/Adapters.Tests/Military/knight-walks.txt`). The file holds the knights' bytes and the generator's words through 2400 passes inside, past many timer wraps.

The states `0x46`, `0x47`, `0x48`, and `0x4b` (`0x43949a`, `0x4394cd`, `0x439500`, `0x439533`) read the job's level and take a limit
from the dwords at `0x439569` (4000, 2000, 1000, 500, 250, 125, 62, 31, 0). They then jump through the entries of `0x43958d`: five routines, `0x439635` to
`0x4398e9`. The limit is the dword at the fifth place (guard hut), the third (watchtower), or the second (large castle), plus the level.

A routine takes the clock units since the knight's last turn off its timer, as the idle knight's routine in the castle does
([Woodcutting](woodcutting.md#the-random-generator)). Where that wraps the timer, it draws until a draw is below the limit. That draw promotes the knight (job plus one, timer 6000).
Each draw above the limit adds 6000 to the timer until the timer wraps. The routine of the last level returns at once.

The player's counts of knights move on a promotion (`+0x11a`, `-0xe`, `-0xc`): `PlayerBlocks.KnightPromoted`
([Gold and morale](military-gold.md#the-knights-counts-and-their-weight)). The engine runs the turn (`KnightRules.Inside`), so the generator's
sequence moves with the knights inside, as the original's does.

## A second party's buildings

**Status:** confirmed, **emulated** (`src/Adapters.Tests/Military/mission-placements.txt`, the verb `mission:` of the emulator harness).

The start of the training mission 6 (`Game_PlacePlayers`, `0x41eeeb`) sets up an enemy as a second party, player 1, with no castle. Before
its first building it gives the node `(0x14, 0x1a)` and its six neighbors to player 1, which sets their owner bits. It sets the castle bit of
player 1's block, which is byte 2 bit 0. `Castle_Place` sets the same bit for a placed castle, but player 1 has no castle. It sets the word 0 to 1.
It sets the owned nodes (`+0x112`) to 7, a second counter (`+0x116`) to `0x1d`, and the knights' strength (`+0x11a`) to 0. It sets its occupation settings (`-4`)
to `0x44444444`: occupation 4 and kept minimum 4 on every line. In the same branch it writes
`0x40404040` to player 0's settings (occupation 4, kept minimum 0), after the castles' placement and before the second party's setup; both writes are in the mission 6
branch only, so a free game keeps the setup's values of `0x42055e` ([Military settings](military-settings.md)). It then places four military
buildings through `Mission_PlaceMilitary` (`0x41f2d2`): a guard hut, a large castle, a watchtower, and a guard hut.

The mission start sets no other bit of player 1's byte 2. The mark that a player is in the game, bit 6, comes from the player setup
`0x42055e`, which sets it for each player whose start-parameter byte is not 0. The record of training mission 6 gives player 1 a
start byte of 0 ([New settlers](new-settlers.md#the-cap)), so the second party is not in the game: it makes no settlers, and it counts
in neither the settler cap nor the morale share. **Status:** confirmed.

`Mission_PlaceMilitary` takes the node from the player's block (`+0xfc`, `+0xfe`) and the type from the game state (`+0x27a`). It judges the node and places the building through
`Building_Place` (`0x449a63`), which writes its flag with the player's number. The building takes the object code 2 for the guard hut and 3 for
the other types, and the progress word 1 for the guard hut and 0 for the others. Its status gets the occupied bit and loses the site bit. For
each place of the room (3, 6, or 12) the routine creates a knight of job 22 inside: the player's bits are in byte 0 (`0x59` for player 1), the
state is `0x46`, `0x47`, or `0x48` by type, the timer 6000, the stamp 0, the node the building's. Each knight points to the one before it,
the building's word at 10 holds the last, and byte 8 gains `0x10` for each. The player's knight counts (`-0xe`, `+0x11a`) rise by one for
each. The routine ends with `Territory_Update` for the building's node, which gives the second party its land and, where both parties'
claims meet, each node to the party of the higher weight, to player 0 on a tie ([Territory](territory.md#the-owner-assignment)).

**Emulated:** a game of the seed 1234,5678,9ABC with the castle at 15,5, then the guard hut at 20,26, the large castle at 14,22, the
watchtower at 18,20, and the guard hut at 23,27. The recording holds the item bytes, the knights' 16 bytes, the owned-node counts of the four
players, the knight counts, and the nodes that changed hands. The large castle's claim reaches the castle's land across the map's edge
(player 0 holds 214 nodes after it, not 217).

**The request for a knight finds none for a second party.** The search of `Building_RequestWorker` (`0x42be63`) tests no player. It starts at
the building's flag and follows land roads. A road joins only flags of one player's land, so the search reaches only the
storages of the building's own player ([Settlers](settlers.md#the-request)). The player in the building's item picks the
block whose counts the request moves. The second party has no storage, so its building asks and finds nobody.

**The player's color.** `Gfx_DrawSettler` (`0x406610`) draws the overlay in the color `0x40` plus 4 times a number. The draw (`0x44fff3`)
takes that number from the first word of the settler's record, the player bits of byte 0 of its item (`0x43f537`, `Carrier_FigureWord`
`0x43f8ae`), and exchanges 1 and 2. Player 1 draws in color `0x48`, player 2 in `0x44`. A flag draws the object `0x80` plus its frames plus the
top two bits of its item's byte 3 shifted right by 4 (`Render_DrawFlag`, `0x44db26`), and `Flag_Place` (`0x4422c5`) stores the placing
player there shifted left by 6: the flag has four frames for each player, with no exchange.

### In the engine

- The layout's `buildings` entry takes `player` 0 or 1 ([Layouts](layouts.md#a-second-partys-buildings)). `BuildingPlacement.PlaceFinished`
  with a player other than 0 gives the nodes round the building that have no owner to the player (`Territory.Give`) before it judges the node
  for that player, and takes them back where it refuses. The other party's land refuses the node. **Stand-in:** the engine does so for every
  building of the second party, where the original does it for the mission's first. A second party's finished building keeps the progress word
  of the placement.
- The game's setup (`GameStart`, passed to `GameFactory.Create`; a layout names it through `Layout.Setup`: a player with building entries and no
  castle entry is a second party) fixes the players in the game, its economy players (`PlayerBlocks.IsInGame`, the command gate; the original's byte 2
  bit 6 is `PlayerBlocks.HasGameBit`, which a replay world may leave clear), as the player setup `0x42055e` does, and marks each second party apart from them (`PlayerBlocks.IsSecondParty`). A second
  party is not in the game: `PlayerBlocks.IsInGame` is false for it, and the placement admits its buildings through `IsSecondParty`, which it tests before the
  in-game test. The engine keeps no castle bit. A second party is told apart by its second-party mark. A castle is told apart by the player's storage (`StorageTable.Of(player).Castle`). A second party has no
  storage, so it has no castle. Every rule that treats the second party apart tests this mark. A game with no setup has player 0 alone.
- `Garrison.StandKnights` creates the knights of a building of a second party (`Settler.Player`), as above, and counts them in
  `PlayerBlocks.Strength` and `PlayerBlocks.KnightsAt` of the player (`+0x11a`, `-0xe` to `-6`). A building without a stated list takes the
  full room of level 0.
- `CastleRoster.RequestKnight` and `RequestWorker` find nobody for a building of a second party: it has no storage.
- The setup gives a second party the settings `0x41eeeb` writes (occupation 4 and kept minimum 4 on every line) when the game starts; a game
  with no second party keeps its digest. The engine does not write player 0's `0x40404040`, which only the mission 6 branch writes.
- The morale step (`0x42b18d`) runs for each of the four player blocks in player order, whether the player is in the game or not; the share
  counts the players in the game, which leaves the second party out.
- **Not ported:** the player's other counts of settlers. The second counter (`+0x116`) is the weight counter ([The weight counter](computer-executor.md#the-weight-counter)). The engine holds it, and the mission start's `0x1d` for a second party (`PlayerBlocks.Weight`).

## The attack arrival

The fight that follows the arrival is in [The fight](military-fight.md), and the capture and the reinforcement in [The capture](military-fight.md#the-capture).

State `0x34` (`0x43013b`, `Knight_ArriveAtFlag`) is a knight on the flag of a military building. It is reached from the knight's free walk (state `0x35`, the attack and
reinforcement walk, M9). The engine ports the attack's launch and the walk to the state `0x34` ([The attack](military-attack.md)), and the capture and the reinforcement (`FightBehavior.AtFlag`). It is not the walk of a requested knight, which walks as a worker (state 2) and enters at the flag (state 4).

A building of another player is conquered there. The owner changes, `Territory_Update` runs at `0x430b61`, and the neighbours' buildings are taken down.
An own building with fewer knights than its room takes the knight as a reinforcement. The engine's `KnightWalks` (state `0x35`) is the walk home of a knight, which is the free walk ([Removal](removal.md#taking-a-military-building-down)).
