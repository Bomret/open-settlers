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
(`src/Adapters.Tests/knight-walks.txt`, below).

## Terms of the building's bytes

The building's item holds the bytes that the sections below name. The engine keeps them as typed fields.

- **Status byte:** byte 5 of the item. Its bit 4 is **Occupied**, set when the first knight arrives. Its two low bits are the enemy distance.
  Its bits 2, 6, and 7 are named where they are used. Bits 2 and 7 are the flags of the request. Bit 6 has no recovered meaning.
- **Counts:** byte 8 of the item. The low nibble is the number of knights on the way, and the high nibble is the number of knights inside.
  The value `0xff` marks the first castle.
- **Settler inside:** the word at 10 of the item, the slot of the first settler in the building's list. The word 0 means none.
- **Setting:** an index into the room table, from 0 to 4. It is the high nibble of the player's byte at `-4`, plus the enemy distance.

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
meaning, and the engine never sets it. The handler then stores a small number, 2, 4, or 8, in a scratch word.
The five bytes of the first half of each table, for the settings 0 to 4, are:

| Type | Bytes for the settings 0 to 4 | Bytes with the table-half bit set | Scratch word |
| --- | --- | --- | --- |
| 0xb | 1, 1, 2, 2, 3 | 1, 1, 1, 1, 2 | 2 |
| 0x15 | 1, 2, 3, 4, 6 | 1, 1, 2, 3, 4 | 4 |
| 0x16 | 1, 3, 6, 9, 12 | 1, 2, 4, 6, 8 | 8 |

The largest byte of the first half is the number of knights the manual names for the building: 3, 6, and 12. The engine takes it as the
room of the type, its **knight room** (`BuildingEntry.KnightRoom`). It is the fact the type's entry holds. The handlers' other
numbers are the same table's largest byte with the table-half bit set, so the scratch word is that smaller room. The request for a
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

## The end of the construction

**Status:** confirmed for the call, **inferred** for what it writes.

`0x43ef20` ends a site's construction ([Construction](construction.md#the-finished-building-asks-for-its-worker)). For the types 0xb, 0x15, and 0x16 it then calls `0x45f402`
with the building's item, its column, and its row. The routine scans three groups of nodes around the building, of 60, 12, and 18
nodes. It reads a table of offsets at `0x45f565` over the spiral table at game state `+0xc4`.
At the first group in which a node has an owner other than the building's player it stops. It writes the number of the group
counting down into the two low bits of the status byte: 3 for the first group, 2 for the second, and 1 for the third.
Where no node has another owner it writes 0. A node with no owner counts for nothing.

The two bits are the enemy's distance the manual describes on PDF page 41, the icon on the flag flown on the
building. They are the building's two bits, and the flag item is not touched. The castle placement (`0x442630`, `0x442704`) calls the routine too.

The engine keeps no such bits. It draws no flag with a distance and keeps the status byte only as far as its other bits are ported.
So the comparison with the emulator leaves these two bits out. A building of the engine has no owner other than its player in range
until a second player exists. Reading them is the work of the slice that draws the flag.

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
- `BuildingPlacement.Types` lists the original's types the placement builds, and `BuildingPlacement.PlaceableOf` adds the types a content set's catalog adds. The build panel, the placement command, the drawing, and the layout's
  `buildings` entry take that list ([Layouts](layouts.md)).
- A finished military building asks the castle for knights (`CastleRoster.HandleMilitary`, `RequestKnight`). A knight that arrives occupies it
  (`KnightRules.Start`). A layout can stand knights inside at once ([Territory](territory.md#occupied-buildings-in-a-layout)). The engine keeps no border bits.
- `BuildingEntry.KnightsWanted` is the byte of the room table at the setting 1: 1, 2, or 3 for the three types. The basic set's `knightsWanted` has the default 1 and is refused on a building without `knightRoom`.
- `Building.KnightsComing` is the low nibble of byte 8. `KnightInside` is the state of a knight inside.

## The request for a knight

**Status:** confirmed for the routine, **inferred** for the reading of the player bytes as an occupation setting.

The three handlers jump to one tail (`0x42f0d5`, `Building_HandleMilitary`) with the byte they picked in the register and the scratch word
(2, 4, or 8). The byte is the number of knights the building wants. The setting is the high nibble of the player's byte at `-4`
plus the building's enemy distance (0 to 3). It gains 5 where bit 4 of player byte 2 is set. No recovered code sets that bit.

`0x42055e` writes the four bytes `0x10, 0x21, 0x32, 0x43` for each player in the game. So a building with no enemy near (distance 0) reads
the table at the setting 1. A building with an enemy at distance 3 reads the setting 4. The first setting gives the **default occupation**: 1 knight
in a guard hut, 2 in a watchtower, and 3 in a large castle (`BuildingEntry.KnightsWanted`). The engine keeps no enemy distance, so it asks for that number.

The tail adds the building's two counts, the knights on the way and the knights inside. Where the sum is below the wanted number
and bit 2 of the status byte is clear, the tail calls `Building_RequestWorker` (`0x42be63`) with the job -1. It sets bit 2
where the call finds nothing. The retry scan of the main pass clears bit 2 again, so a building with no knight to come asks again
([Settlers](settlers.md#the-pass)).

Where more knights stand inside than the building wants, the tail sends the knight of the lowest level out
(state 7, byte 11 `0xfe`, byte 8 less `0x10`). This is **not ported**, because it belongs to the knights' walk home. Where bit 6 of the status byte is set,
the tail also writes the rank of the flag's request (byte `0x45`). This is **not ported**.

**The hand-out.** `0x42be63` with a negative job searches the flags as for a worker. At a storage's flag it takes the waiting knight of the highest
level. It reads the storage's words at `0x76`, `0x74`, `0x72`, `0x70`, and `0x6e` (the jobs 26 to 22) in that order, and clears the word.

Where none waits, the search takes a waiting settler without a job (word `0x6c`) if the storage holds a sword and a shield (words `0x36` and `0x38`).
It makes the settler job 22, takes the sword and the shield, and lowers the storage's word `0x40`. The player counts of settlers and knights
(`-0x10`, `-0xe`, `+0x11a`) move.

In both cases the building's byte 8 gains 1 (a knight on the way) and bit 7 of its status byte is cleared. The settler takes mode
`0xff`, the building's flag as target, and state 15. The storage's counter at `0x4a` gains 1. The knight then leaves the castle and walks as a worker
does ([Settlers](settlers.md#walking-home), the walk to a hut). It takes state 15, then steps, then state 2 along the roads, then the step into the building at its flag
(`0x43c7c2`), and then state 4.

**Emulated:** `src/Adapters.Tests/knight-walks.txt` records the scenarios. They hold the three castle knights, the building's bytes, the nodes the player owns, and the castle storage's words.
The storage's words are the swords, the shields, the counter at `0x4a`, the jobless word, and the knight words at `0x6e` to `0x76`. They also hold the generator's words, over 2400 passes.
The knight's states on the way are those of every worker.

## The knight's arrival

**Status:** confirmed.

State 4 at the door runs the job's start routine. For the jobs 22 to 26 it is `0x43d6e9` (`Knight_Start`). With byte 11 `0xfe` the knight goes into
the storage as every job does. A building that burns sends it home (state 0x19). Otherwise it clears its node's settler word and pushes itself on the building's
list. The word 10 of the building takes its slot, and its own word 14 takes the old head.

Where byte 8 of the building is `0xff` (the first castle), the knight takes state `0x4b`. A military building adds `0x0f` to byte 8, so one knight fewer is on the way and one more is inside.
The knight takes state `0x46`, `0x47`, or `0x48` by the building's type, with the timer 6000.

Where bit 4 of the status byte (**Occupied**) was clear, the routine sets it and posts a message to the player. It writes the
flag's request bytes (`0x42` 0, `0x44` 8, `0x45` 0) and copies the settler counts of the four players. It calls `Territory_Update` for the building's node
([Territory](territory.md)), and then it compares the counts again (`0x43dc87`). The later knights only join the list and the counts.
The engine runs the update for the first knight. It ports none of the messages, the flag bytes, or the counts.

## The knights inside

**Status:** confirmed, **emulated** (`src/Adapters.Tests/knight-walks.txt`). The file holds the knights' bytes and the generator's words through 2400 passes inside, past many timer wraps.

The states `0x46`, `0x47`, `0x48`, and `0x4b` (`0x43949a`, `0x4394cd`, `0x439500`, `0x439533`) read the job's level and take a limit
from the dwords at `0x439569` (4000, 2000, 1000, 500, 250, 125, 62, 31, 0). They then jump through the entries of `0x43958d`: five routines, `0x439635` to
`0x4398e9`. The limit is the dword at the fifth place (guard hut), the third (watchtower), or the second (large castle), plus the level.

A routine takes the clock units since the knight's last turn off its timer, as the idle knight's routine in the castle does
([Woodcutting](woodcutting.md#the-random-generator)). Where that wraps the timer, it draws until a draw is below the limit. That draw promotes the knight (job plus one, timer 6000).
Each draw above the limit adds 6000 to the timer until the timer wraps. The routine of the last level returns at once.

The player's counts of knights move on a promotion (`+0x11a`, `-0xe`, `-0xc`). This is **not ported**. The engine runs the turn (`KnightRules.Inside`), so the generator's sequence moves
with the knights inside, as the original's does.

## The attack arrival (not ported)

State `0x34` (`0x43013b`, `Knight_ArriveAtFlag`) is a knight on the flag of a military building. It is reached from the knight's free walk (state `0x35`, the attack and
reinforcement walk, M9). It is not the walk of a requested knight, which walks as a worker (state 2) and enters at the flag (state 4).

A building of another player is conquered there. The owner changes, `Territory_Update` runs at `0x430b61`, and the neighbours' buildings are taken down.
An own building with fewer knights than its room takes the knight as a reinforcement. The engine's `KnightWalks` (state `0x35`) is the walk home of a knight, which is the free walk ([Removal](removal.md#taking-a-military-building-down)).
