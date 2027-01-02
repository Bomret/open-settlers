# Castle

This note records how the program places a player's first building, the castle, what the placement writes, and
what the castle holds when it stands. Addresses and routine names are in the
[Program index](program-index.md#castle-and-build-sites); the judgment of a node is in
[Build sites](build-sites.md); the item tables are in [Item tables](item-tables.md).

## Where the castle comes from

**Status:** confirmed.

A mission start places the castle by itself. `Game_Start` (`0x41ee84`) calls `0x41eeeb` after the map exists, and
`0x41eeeb` calls the routine at `0x41f1f4` for each of the four players. That routine reads the player's start
position (two bytes at state `+0x1e6` to `+0x1ed`, a column and a row for each player), and when the column byte is
not negative it copies the position to the player block (`+0xfc`, `+0xfe`), centers the view, judges the node with
the build-site evaluator, and calls the placement routine `0x442704`.

A free game places none. `Game_SetStartParams` (`0x468717`) stores 0xff in all four position pairs for a free game,
so `0x41f1f4` skips every player, and the player has no castle until he asks for one. A computer player sites its castle by
itself ([The castle's siting](computer-executor.md#the-castles-siting)) and calls `0x442704`. The click handler's build
action 5 (`0x440d23`) calls `0x442630`. That routine judges the node under the cursor with the evaluator and
places the castle only when the node state is 7 and the site is 5; otherwise it asks for the error sound and
changes nothing else. After the check it holds the same placement as `0x442704`: the two copies differ in what
they do for the view and the sound.

Until the castle stands, every other build action is out of reach: the evaluator holds a player whose castle bit
is not set to the unowned nodes. `Castle_Place` sets that bit. The flag button (`0x442244`) places a flag only where the site is not 0 (emulated: `flag-verdicts.txt`). The
engine refuses every command but `CommandKind.PlaceCastle` before the castle stands, and refuses a second castle.

## What the placement writes

**Status:** confirmed for the map and the tables, **inferred** for the player fields. **Emulated:** the harness
(`castle:N:S0,S1,S2:L:x,y`) ran `0x442704` on five generated maps after the evaluator judged the node; the engine's
map matches it byte for byte in the six layers of the canonical form and in the number of nodes it changes, 217
every time (`src/Adapters.Tests/Storage/castle-placements.txt`, each line under a `# <name> <command>` line that names the
command that prints it; a run of it again, reduced as the file's preamble states, gives the line).
`flag-verdicts.txt` and `castle-sites.txt` come from the same `:sites` commands, so the `kinds=` of a castle's block in
the second equals the judged counts of the `pairs=` of its block in the first (`BuildSiteTests` compares them).

- It takes the first free slot of the storage table (`Table120`), the building table (`Table18`), and the flag
  table (`Table70`) and links them: the building holds the storage, the storage holds the building and the flag,
  and the flag holds the building. The player keeps the three slot numbers. Where one of the three tables is full, the placement gives back
  the slots it took and writes nothing, so no castle stands (`0x442704`, and the same in `0x442630`). **Emulated** for a full flag table
  ([Flags](flags.md#the-limit)).
- It sets bit 0 of the player block's byte 2, the castle bit, and bit 3 of its byte 3, and
  adds 20 to the player's weight counter (`+0x116`, [The weight counter](computer-executor.md#the-weight-counter)) that the first settlers (below) also draw on.
- The castle's node takes the object code 4 and the flag bits 0x42 (ORed in), and its resource byte takes the building's slot number. For the first castle that
  is 1, because a dummy holds slot 0 (`0x421530`). The engine's building table has no dummy, so there it is 0. A resource deposit or a lake detail on the node
  is lost.
- The flag stands one column east and one row south of the castle: the object code 1, the flag bits 0x90 (ORed
  in), and the flag's slot number in the resource byte.
- The node and its six neighbors take the height that the evaluator handed on (the low 5 bits of the height byte).
- The player owns the castle's node and every node within 8 steps (the first 217 nodes of the spiral table): the
  top three bits of each unowned node's height byte become the player's number plus 4. The routines that do it are
  `0x45e375` ([Territory](territory.md)); the engine runs the same update (`Territory`) once the castle stands in the building table. A node another
  player owns keeps its owner.
- 20 settlers are created in the castle, one of each of these jobs: 1 of job byte 0x10, 5 of 0x54, 3 of 0x58, and
  one each of 0x48, 0x14, 0x18, 0x1c, 0x08, 0x0c, 0x2c, 0x50, 0x50, 0x24, 0x24 (as the emulator listed the first byte of
  each new item of the settler table, in the order of their slots). The engine creates them in that order with the
  state 1 (the first with the state 10), the castle's node, and the clock of the placement
  ([Settlers](settlers.md)); the tools they carry are taken from the stock below.

## The start stock

**Status:** confirmed for the table, the arithmetic, and the level of a free game; the tools the settlers take are **inferred**.

The storage item holds 26 counts of goods. The placement fills them from a table of five rows of 26 numbers: the
stock at the levels 0, 10, 20, 30, and 40. A player's start stock level (player byte `+0x162`, 0 to 49) selects
the two rows around it (rows 3 and 4 at the levels from 30, and row 4 twice from 40) and a weight of the tenths
of the level times 0x199a out of 65536. Each count is the lower row's value plus the product of the difference
and the weight divided by 65536, one more where the fraction of that division is above one half, all in
16-bit arithmetic. The engine reads the five rows from the install's `Siedler1.exe` at run time, at `0x442e8a`
through the section headers of the executable (`ProgramTablesImporter`). The engine holds no copy. The harness verb `stockrows`
prints the rows, and `ProgramTablesTests` compares a digest of the rows read with the emulator's.

The 26 counts start at the word at 6 of the storage item, so the entry e (counted from 0) is the good e + 1; a log, the good 7,
counts in the entry 6 (the word at `0x12`). The engine keys the castle's stock by the entries of the content catalog, with a place for
every good of the catalog that starts at 0 (`StorageItem`), and the importer names each count of a row by the stable name of its good.
The placement (`StartStock.At`) then takes from the result what the castle's own construction and the 20 settlers use, by stable
name: 7 plank (entry 7, good 8), 2 stone (entry 9, good 10), 1 shovel (entry 15), 4 hammer (entry 16), 1 each of fishing-rod and
hatchet (entries 17 and 20), 2 saw (entry 21), 3 pickaxe (entry 22), and 3 each of sword and shield (entries 24 and 25) (the tools
the settlers carry out are among them). **Confirmed:** the placement (`Castle_Place`, `0x442704`) takes the planks and the stones
itself: after the interpolation it lowers the word at `0x14` of the storage item by 7 and the word at `0x18` by 2, and it sets the
player bytes `+0x164` to 7 and `+0x165` to 2. **Inferred:** the rest of the vector, the tools, is the difference between the
interpolated rows and the stock the emulator leaves, not read from the subtractions of `0x442704`'s callees. **Emulated:** at the levels 0, 5, 9, 10, 25, 40, and 49
the stock the emulator leaves is the interpolated row less this; the levels from 40 give one stock.

The mission start applies more changes by mission number (`+0x354`); the free game applies none.

**Where the level comes from.** The level is the free-game setting byte at state `+0x37a`. `FreeGame_RandomizeOpponents`
(`0x4692d4`) draws it whenever the free-game screen opens (`FreeGame_OpenScreen`, `0x4692aa`). The 19th of its draws, scaled to 0 to 40, is the
level of player 0 ([Map start](map-start.md#the-opponents-from-the-seed) lists the draws). **Emulated:** the harness (`opponents:S0,S1,S2`) gave the level for three seeds, which the engine's
`StartStock.LevelOf` reproduces.

The player then sets the level on the screen. **Confirmed:** start-screen action 14 (`StartScreen_SetBar`, entry `0x4690aa`,
slot 14 of the table at `0x468148`) points at `+0x37a`. The bar code it shares with the other bar actions (`0x46919a`) takes the
height of the click on the bar, 0 at the bar's top, clamps it to 0 to 40, and writes 40 less it. So a click at the top sets 40
and a click at the bottom sets 0. The actions 15 to 17, 20 to 22, 25 to 27, 30 to 32, and 35 to 37 set the screen's other bars
through the same code. The seed thus gives only the level the screen opens with. The writers of `+0x37a` are
`FreeGame_RandomizeOpponents`, the save loader (`Load_ReadGame`, `0x4604ed`), and the bar code at `0x46919a`, which lies
outside every function of the dump.

## In the engine

`GameFactory.Create` takes the program's tables (`RuleTables`), the map, and the game's setup. Each player's castle holds the stock of
the start stock level its setup names (`PlayerSetup.StockLevel`), which a layout's castle entry sets with `stockLevel`
([Layouts](layouts.md#the-castles-start-parameters)). A player whose setup names none takes the game's level. That is the launch flag
`--stock` (`LaunchArgs.Stock`), which stands in for the bar of the free-game screen, or else the level the seed draws
(`MapViewState.StockLevel`). Each computer player of a listed `--opponents` names its own level, and with
`--opponents seed` the level comes from the seed's draws ([The opponents from the seed](map-start.md#the-opponents-from-the-seed)). `CommandKind.PlaceCastle`
with the node in `Command.X` and `Command.Y` places the castle through `BuildSite.Evaluate` and
`CastlePlacement.Apply`, and refuses the castle where the flag table is full. The castle takes the first free item of the storage table (`Game.Storages`), and `PlayerBlocks` holds the castle bit and the castle's node. A layout's castle can name its goods (`Command.Stock`,
[Layouts](layouts.md#the-castles-goods)). It then holds those in place of the start stock, an engine **stand-in**. The game changes the map's layers it was
given. The placement also adds the castle in the next free building slot (slot 0 when it comes first, later when a second party's building is listed before it) and the 20 settlers (`Game.Buildings`, `Game.Settlers`). A layout's castle
can name its settlers (`Command.Settlers`, [Layouts](layouts.md#the-castles-settlers)). It then holds its castle settler and those
in place of the 20, an engine **stand-in**.
The digest holds the castle, the stock, the buildings, and the settlers, and each storage past a player's first ([Storehouse](storehouse.md)); a waiting settler's storage is its item's slot. Departures: the storage item's
other fields and the item tables' other fields, the player's flag bits, and the mission changes are not held.

**Stand-in:** the map view picks the node of a click as the node whose drawn point (lifted by its height) lies
nearest to the click (`MapPicking`). The rule of the original's cursor is not recovered, so a click near the edge
of a triangle may pick another node than the original does.
