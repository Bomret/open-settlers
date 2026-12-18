# Storehouse

How the program stands a storehouse, what its keeper is, how a settler waits in it, and what its take-down does. The storehouse
is the building type `0xa` ([Food buildings](food-buildings.md)); its handler is entry `0xa` of the handler table `0x42cd1d`.
Addresses and routine names are in the [Program index](program-index.md#simulation). The castle is the other storage; its start is in
[Castle](castle.md), the waiting list in [Settlers](settlers.md#the-request), and the table of storage items in
[Item tables](item-tables.md).

**Emulated.** The harness stands a finished storehouse and runs it (`tools/GhidraDump/README.md`, "The scenario settings"):
`src/Adapters.Tests/storehouse-stands.txt` holds a stood storehouse with its stock, its waiting settlers, and its switch
bytes, the first turn of a finished site's handler and its keeper's arrival, and the same with a full table.
`src/Adapters.Tests/storehouse-takedowns.txt` holds the take-down of a storehouse, and the scenario `capture-castle` of
`src/Adapters.Tests/military-capture.txt` the capture of a castle with settlers in it, each run to the end of the burn.

## The first turn

**Status:** confirmed (`0x42ecc7`), **emulated**.

The handler `0x42ecc7` has no part with the castle's handler (`Building_HandleCastle`, `0x42e7e0`): the instruction before it is an
unconditional jump and only the table reaches it. A finished building's item has bit 4 of byte 5 clear until the handler's first
turn. That turn:

1. Takes a storage item from the table (`Table120_Allocate`, `0x45dd1c`). Where the slot would lie at or past the table's limit
   (the word `+0x264`), it changes nothing and ends: the building asks again at each of its turns, so a full table delays the
   storehouse for good and no keeper is ever asked for.
2. Writes the item: byte 0 is the building's owner (the two low bits of its byte 4), the word at 2 the building's flag slot, and the
   word at 4 the building's slot. The allocator has cleared the rest. The building's pointer at `+0xe` becomes the item, its word at 8
   becomes `0xffff`, and bit 4 of its byte 5 is set.
3. Posts the message of code 7 to the owner, with the building's node as its position (`Msg_Post`, `0x431c31`).

The first turn then returns (`0x42ed85` to `0x42ed8d`) and runs no tail; a full table returns at the same place. Only a turn with bit 4
set tests the bits 6 and 7 of byte 5 at `0x42ed8e` and runs on into the tail at `0x42edb9`. The disassembly of `0x42ecc7` to `0x42ef40` in
the Ghidra project shows it.

The turns after the first (bit 4 set) ask for settlers:

- With neither bit 7 nor bit 6 of byte 5 set (no worker inside, none on the way), the handler asks `Building_RequestWorker`
  (`0x42be63`) for a settler of job 0, the carrier. The settler that arrives becomes the storehouse's keeper.
- With bit 6 set, byte 1 of the item with bits 1 and 3 clear, and the item's word at `+0x40` (the settlers without a job it
  holds) 0, the handler counts down the owner's word `+0x160`, which starts at 5, and asks for a settler of job 21 each time it
  runs out and starts again at 5. **Inferred:** bits 1 and 3 of byte 1 are the switches "empty out goods" and "empty out
  settlers", and a storehouse that empties out asks for no settler. Bit 2 of that byte bars the storage from new settlers ([New settlers](new-settlers.md#making-one-settler)). **Unknown:** bit 0 of that byte.
- Its tail (`0x42edb9`, run by every turn that has bit 4 set) adds the item's word at `+0x22` to the owner's word `+0x180`, and clears the link of the building's node where it names a settler
  that stands elsewhere. **Inferred.**

## The keeper

**Status:** confirmed (`0x43cbac`), **emulated**.

The start routine of job 0 (entry 0 of `Settler_JobStartTable`, `0x43ca54`) is `0x43cbac`. For a settler that comes home (mode
`0xfe`) it goes on at `Settler_EnterStorage` (`0x43cd06`). For a carrier that the storehouse asked for it:

- clears the link word of the building's node,
- sets bytes `+0x42` (to `0xc0`) and `+0x44` (to `0x80`) of the building's flag item (the node to the south-east of the building),
- makes the settler a castle settler: job 4, state `0xc`, timer `0x3f`.

The keeper keeps his count with the carriers: the player's word for job 0 still counts him. The building takes bit 6 of byte 5 and
the keeper's slot in its word at 10 when a settler enters (the entering code `0x4398ea`, [Settlers](settlers.md#the-walk)); `Settler_PassDoor`
(`0x43c96b`) sets no bit of the building and runs the job's start routine.
The flag's `+0x44` bit 7 is the mark the search for a storage reads ([The searches](#the-searches)). **Inferred:** it is also the switch "accept goods", and
`+0x42` bit 7 the switch "accept settlers"; the slices that port the switches decide the bits.

## A settler waiting in the storehouse

**Status:** confirmed (`0x43cd06`, `0x43cc5f`, `0x438eeb`), **emulated**.

A settler that comes home to a storage enters it as `Settler_EnterStorage` says: its state becomes 1, its mode 0, and the item's
slot goes into its word at `+0xe`. A settler of job 21 enters through `Settler_EnterStorageJob21` (`0x43cc5f`), which also adds 1 to the
item's word at `+0x40`. Its turn in state 1 (`Settler_WaitInStorage`, `0x438eeb`) puts it into the item's list of waiting
settlers of its job (the word at `+0x42` plus twice the job). Where bit 3 of the item's byte 1 is set and the item's word at `+0x4a`
holds less than 3, the settler leaves instead: its mode becomes `0xfd`, the word counts it, and the list head is cleared where it
names him. The word at `+0x4a` is the item's count of settlers leaving.

## The take-down

**Status:** confirmed (`0x4617fd` and the loop `0x461b22` to `0x461c3e`), **emulated**.

`Building_Remove` (`0x4617fd`) has a branch for the building types `0x60` (the castle) and `0x28` (the storehouse), after the
territory update where the type is `0x60`. Where bit 4 of the building's byte 5 is set (the item stands) it:

1. Counts the goods in the item's request fields lost (`Good_CountLost`, `0x462c8d`) and takes the words at `+0x20` and `+0x22`
   of the item off the total of resource 1 (`+0x4c` of the game state).
2. Frees the item (`Table120_Free`, `0x45e012`). The goods in stock are gone with it.
3. Walks the settler table up to its high-water mark. A settler whose node is the building's and whose state is 1 or 15 is
   a settler of the storage. The first twelve go to state `0x1c` (they leave and walk home). Each further one is freed
   (`Table16_Free`, `0x45e273`). A freed knight (job 22 to 26) takes its weight, 1 shifted left by its level, off the player's
   strength (`+0x11a`, the subtraction at `0x461bdf`), and every freed settler lowers the player's count of its job (the word at
   `+0x2` times the job less `0x3a` before the player block).

The common part that follows sends the worker home: the keeper (the settler the word at 10 names) loses his job, takes state `0x1c`
or `0x19`, and goes home. The building burns as every building does (byte 5 bit 5, the countdown word `0x7ff`, the clock in the word
at `+0xe`), and its flag's request bytes `+0x42` and `+0x44` are cleared.

**Emulated:** a castle of player 1 with 19 settlers in its item (`capture-castle`) and a storehouse with 16 and with 7
(`down-store-many`, `down-store-few`). The recordings show:

- Of the settlers of the node, the twelve first in slot order escape (state `0x1c`) and the rest are freed. A storehouse's keeper
  is the first of them (he is no settler of state 1 or 15, and the worker branch sends him home).
- A freed knight takes off the weight of its level: 1 for a level 0 knight, 4 for level 2, 8 for level 3. A freed settler of
  another job takes none.
- The player's strength falls by the sum and the counts of the jobs fall by one for each freed settler. The castle bit (byte 2
  bit 0) of the player is set before and after the burn: the take-down does not clear it.
- The burning building's slot is free after the countdown has run out; the escaped settlers have walked on by then.

## The searches

**Status:** confirmed (`0x45d3ea`, `0x42965c`), **emulated** (`src/Adapters.Tests/storage-searches.txt`).

The program finds a storage by the mark on its flag, bit 7 of the flag's byte `+0x44`: the castle's placement (`0x442704`) writes `+0x42 = 0xc0` and
`+0x44 = 0x80` into the castle's flag, and the keeper's start (above) writes the same two bytes into a storehouse's flag. A storehouse with no keeper
yet has an unmarked flag, so no search reaches it.

- **A good with no request** (`Flag_StorageSearch`, `0x45d3ea`, called from the goods turn): the search runs level by level over the roads that hold a
  carrier, from north to east, and answers the first neighbouring flag whose `+0x44` has bit 7 set (the building's flag word), whichever player's
  storage that is. It answers none at once where the flag it starts at is itself marked, so a good on a storage's own flag, the castle's too, has
  no destination: it takes the road that holds a carrier ([Goods](goods.md#the-road-of-a-good-that-reaches-no-storage)) and looks again at the next
  flag. **Emulated:** `surplus-storehouse`, a log on the flag between the castle's flag and a storehouse's gets the storehouse's flag (the road to it
  leaves the flag to the north, which the search reads before the west road to the castle), and a log on the storehouse's or on the castle's flag
  gets none.
- **The hand-out to the requests** (`Storage_HandOutGoods`, `0x42965c`, [Materials for a building site](construction-materials.md#the-castles-hand-out)):
  for each step of the drawn order and each player, from player 3 down to player 0, the routine lists the player's storage items in slot order that
  hold the step's good and whose second outstanding slot (`+0x3b`) is free, and races them in one search. Each listed storage's flag starts a
  level-by-level search of its own over the roads that hold a carrier, and a flag the searches reach is labelled with the storage whose search
  reached it first (within a level, the earlier listed storage's flags first), so one storage's search never steps onto a flag another has reached.
  A storage keeps the best rank above 15 its own flags found. After each level that reached a new flag, every storage's best rank grows by a
  quarter and one (up to 255), and a storage at 255 searches no further. Then each storage that found a request hands out, from the last listed
  down to the first: the request's rank becomes 0, the site counts one more good on its way, the stock falls by one, and the good goes into the
  storage's first free outstanding slot with the destination. **Emulated:** `site-tie` (the castle and a storehouse both hold planks and the site's
  flag is one flag from each: the earlier listed, the castle, serves it) and `site-storehouse` (the castle's planks taken to 0: the storehouse serves
  the plank steps and its stock falls), and `sites-both` (two sites, the castle serving the one at the flag it labels first and the storehouse the one beyond its flag, in each
  cycle: each storage's best rank, the label of the first search to reach a flag, and the last listed storage's hand-out first).
- **The empty-out branch** of the routine (bit 1 of the item's byte 1) is not ported (a later slice of the scope).

## In the engine

`StorageTable` (ADR 0027) holds the items. Its `Limit` is the slot limit; the engine sets none, because the program's value is inferred, so only a test
makes the table full. The storehouse is a placeable building (`BuildingPlacement.Types`, after the large castle), and its site is served and built as any
large building's is.

- **The handler** is `CastleRoster.HandleStorehouse`. The first turn takes the item from the table (a full table changes nothing, and the building asks again
  at each turn), anchors the building and its flag in it, sets the status bit 4 (`Building.AtWork`) and the fill bytes of the building to full, so that each good
  handed in is stocked (`CarrierBehavior`, for every storage). The turns after ask for the keeper, a settler of job 0 and no tool
  (`CastleRoster.KeeperRequest`), while no worker is inside or on the way. The message 7 is not posted. The item takes a zero stock
  (`StorageTable.Allocate`), so that each good handed in is counted in it. The first turn ends before the tail (`0x42ed8d`), as the program does.
- **The tail** (`0x42edb9`) is `CastleRoster.Tail`, which the castle's handler ends in too. The countdowns are two: the castle's own `+0x174` (the repeated request
  for a knight, before the tail, not ported) and the tail's `+0x160` (`PlayerBlocks.JoblessCountdown`), which falls where a worker is inside and the item holds no
  settler without a job, and where it was 0 starts again at 5 and asks for a settler of job 21. That request's search of the other storages is not ported yet,
  and the switches' mask is not either. The item's gold goes into the player's sum of castle gold (`PlayerBlocks.CastleGold`), so the gold behind the morale counts every storage of the player,
  and the node's settler link is cleared where it names a settler that stands elsewhere. **Emulated:** `gold-storehouse` in `src/Adapters.Tests/military-gold.txt`
  (a castle with 3 gold and a storehouse with 7: the gold total and the morale rise with the 10). The emulator stands the storehouse's first turn at the stand, so its tail
  runs one building turn earlier than the engine's; `MilitaryGoldTests` compares the lines from the pass 97 on.
- **The keeper** is the start routine of job 0 (`CarrierRules.Start`): the carrier the building asked for (the building's worker slot names him) clears the node's
  link, marks the flag as a storage's (`Flag.IsStorage`), and becomes the goods settler of the storage (job 4, state 12, timer `0x3f`). **Stand-in:** a settler that walks into a
  storage and is not the one its request picked (`Building.Asked`, set where the request picks a settler, `0x42be63`) is no worker of it: `WalkBehavior.Enter` sets no bit 6 and
  leaves bit 7 as it stands for him, so a storehouse that waits for its keeper keeps asking for him (before the request) or keeps its keeper on the way (after it), and the
  start routine does nothing for a settler that the building's worker slot does not name (`CarrierRules.Start`). The program's entering code
  (`0x4398ea`) sets bit 6 for every entrant, the door routine `0x43c96b` sets no bit, and no address shows the distinction, so both guards are the engine's own.
- **The flag's mark** reads as the two bytes the keeper's start writes (`FlagEncoder.StorageMark`). `StorehouseStandsTests` replays the scenarios
  `site-keeper` and `site-table-full` and compares the building's bytes, the item's owner, flag, and building words, the keeper's bytes up to his start,
  and the flag's two bytes with `stand-stock` (`site-keeper` keeps no flag token, so the flag's bytes stand on that capture). The keeper's turns in state 12 are not ported.
- **A layout** stands a finished storehouse with its keeper walked in from the castle, as the other layout workers are (`WalkBehavior.StandWorkerInHut`).
  Its first turn runs at the first pass.
- **The searches** are ported over every storage of the player. `GoodsTransport` reads the storage mark of a flag (`Flag.IsStorage`, which `PlaceCastleHandler`
  sets for the castle's flag and the keeper's start for a storehouse's) for the search of a good with no request (`GoodsTransport.StorageSearch`), and `StorageDistribution`
  races the listed storages (`FlagRequestSearch.Race`, which the good's own search runs with one start). **Stand-in:** the engine lays a handed-out good on the storage's own flag at once, on its
  first empty place, and keeps no outstanding slots, so it lists no storage whose flag holds no empty place and a storage is never held out of the
  list by two goods that wait for the storage's settler. The original's settler carries the good out about 130 passes later, so the recordings are
  compared up to the first such lay. A storehouse with no keeper does not hand out in the original either way, since no keeper takes the good out;
  the engine's stand-in hands out whatever the item holds.
- **The take-down**, the switches, and the capture are not ported: the slices of the storehouse scope port them.
