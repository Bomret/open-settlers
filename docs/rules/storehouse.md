# Storehouse

This note states how the program stands a storehouse, what its keeper is, how a settler waits in it, and what its take-down
does. The storehouse is the building type `0xa` ([Food buildings](food-buildings.md)). Its handler is entry `0xa` of the
handler table `0x42cd1d`. Addresses and routine names are in the [Program index](program-index.md#simulation). The castle is
the other storage. Its start is in [Castle](castle.md), the waiting list in [Settlers](settlers.md#the-request), and the table
of storage items in [Item tables](item-tables.md).

**Emulated.** The harness stands a finished storehouse and runs it (`tools/GhidraDump/README.md`, "The scenario settings").
The recordings lie in these files:

- `src/Adapters.Tests/Storage/storehouse-stands.txt` holds a stood storehouse with its stock, its waiting settlers, and its switch
  bytes. It also holds the first turn of a finished site's handler and its keeper's arrival, and the same with a full table.
- `src/Adapters.Tests/Storage/storage-switches.txt` holds the panel's six buttons and the emptying of the castle's goods and settlers.
- `src/Adapters.Tests/Storage/keeper-carry-out.txt` holds the hand-outs of a castle and of a storehouse, their keepers' ways out and in, and the direct path.
- `src/Adapters.Tests/Buildings/storehouse-takedowns.txt` holds the take-down of a storehouse.
- `src/Adapters.Tests/Storage/slot-releases.txt` holds the outstanding slots and the keeper's good when a storehouse or a served site goes, and at a refuse
  press on the goods switch.
- The scenario `capture-castle` of `src/Adapters.Tests/Military/military-capture.txt` holds the capture of a castle with settlers in it.

Each take-down and capture recording runs to the end of the burn.

## The first turn

**Status:** confirmed (`0x42ecc7`), **emulated**.

The handler `0x42ecc7` is separate from the castle's handler (`Building_HandleCastle`, `0x42e7e0`). The instruction before it
is an unconditional jump, and only the table reaches it. The two handlers share the tail at `0x42edb9`. A finished building's
item has bit 4 of byte 5 clear until the handler's first turn. That turn:

1. Takes a storage item from the table (`Table120_Allocate`, `0x45dd1c`). The slot can lie at or past the table's limit (the
   word `+0x264`). Then the turn changes nothing and ends. The building asks again at each of its turns, so a full table
   delays the storehouse for good, and no keeper is ever asked for.
2. Writes the item:
   - Byte 0 is the building's owner (the two low bits of its byte 4).
   - The word at 2 is the building's flag slot.
   - The word at 4 is the building's slot.

   The allocator has cleared the rest. The building's pointer at `+0xe` becomes the item, its word at 8 becomes `0xffff`,
   and bit 4 of its byte 5 is set.
3. Posts the message of code 7 to the owner, with the building's node as its position (`Msg_Post`, `0x431c31`).

The first turn then returns (`0x42ed85` to `0x42ed8d`) and runs no tail. A full table returns at the same place. Only a turn
with bit 4 set tests the bits 6 and 7 of byte 5 at `0x42ed8e`. It then runs on into the tail at `0x42edb9`. The disassembly of
`0x42ecc7` to `0x42ef40` in the Ghidra project shows it.

The turns after the first (bit 4 set) ask for settlers:

- Bits 6 and 7 of byte 5 mean that a worker is inside or on the way. With neither set, the handler asks
  `Building_RequestWorker` (`0x42be63`) for a settler of job 0, the carrier. The settler that arrives becomes the
  storehouse's keeper.
- With bit 6 set, the handler checks byte 1 of the item and the item's word at `+0x40`. That word counts the settlers
  without a job that the item holds. It must be 0, and bits 1 and 3 of byte 1 must be clear. Then the handler counts down the
  owner's word `+0x160`. Where the word was 0, it starts again at 5, and the handler asks for a settler of job 21.
- Bits 1 and 3 of byte 1 are the switches "empty out goods" and "empty out settlers". A storehouse that empties out asks for
  no settler (the mask `0x0a` at `0x42ede2`, [The switches](#the-switches)).
- Bit 2 of that byte bars the storage from new settlers ([New settlers](new-settlers.md#making-one-settler)), as the settlers
  switch's refuse.
- Every turn that has bit 4 set runs the tail (`0x42edb9`). The tail adds the item's word at `+0x22` to the owner's word
  `+0x180`. It also clears the link of the building's node where it names a settler that stands elsewhere. The clearing of
  the link is **inferred**.

## The keeper

**Status:** confirmed (`0x43cbac`), **emulated**.

The start routine of job 0 (entry 0 of `Settler_JobStartTable`, `0x43ca54`) is `0x43cbac`. For a settler that comes home (mode
`0xfe`) it goes on at `Settler_EnterStorage` (`0x43cd06`). For a carrier that the storehouse asked for it:

- clears the link word of the building's node,
- sets bytes `+0x42` (to `0xc0`) and `+0x44` (to `0x80`) of the building's flag item (the node to the south-east of the
  building),
- makes the settler a castle settler: job 4, state `0xc`, timer `0x3f`.

The keeper keeps his count with the carriers: the player's word for job 0 still counts him. The building takes bit 6 of byte 5
and the keeper's slot in its word at 10 when a settler enters (the entering code `0x4398ea`,
[Settlers](settlers.md#the-walk)). `Settler_PassDoor` (`0x43c96b`) sets no bit of the building and runs the job's start
routine.

Bit 6 of `+0x42` marks the flag as a storage's, which the settlers' requests read ([The searches](#the-searches)). Bit 7 of
`+0x44` is the switch "accept goods", and bit 7 of `+0x42` is the switch "accept settlers" ([The switches](#the-switches)). A
keeper that arrives after a switch change writes both switches as accept again, and the item's bits stay.

His entry when he comes back through the door (entry 4 of the table, `0x43ceea`) clears the link word of the building's node,
sets state `0xc`, and sets the timer `0x3f`. It writes nothing in the storage item. So no list and no count of the item ever
holds a keeper. The list word of job 4 would lie at `+0x4a`, which is the item's count of settlers leaving.

**The carry-out** (state `0xc`, `0x438df7`). The castle's keeper is its first settler, who takes this state once the castle
stands. A storehouse's keeper takes it at his start. At his turn he:

1. Takes the time since his stamp off the timer. While it has not run out, he waits. After that the timer is 0.
2. Does nothing while the item's word at `+0x4a` is not 0 (a settler is leaving) or the first outstanding slot is empty.
3. Takes the good of the first slot into his byte 11 and its destination into his word 12. The second slot moves up: the byte
   `+0x3b` goes to `+0x3a` and becomes 0, and the word `+0x3e` goes to `+0x3c` and stays as it is.
4. Sets byte 15 to `0xd` and the state `0xb`, and takes that state's step in the same turn.

The step out of state `0xb` (`0x43e228`) and the put of state `0xd` (`0x43c6aa`) are the ones of the workers
([Sawmilling](sawmilling.md#the-step-out-and-the-plank)). He waits inside while a settler stands on either node or the flag is
full. He lays the good with the destination of his word 12, steps back in, and enters by `0x43ceea`. The step writes his slot into the
flag's node word, so he holds the node, and a settler who is bound for it waits next to it until he has gone back in.

**Emulated:** in `castle` and `storehouse` of the recording, a keeper with a free flag lays the good 33 to 49 passes after he takes it.
From the lay to his next look at the slots 33 to 50 passes go by. A keeper whose flag's node is taken waits with the frame `0x52`. The
other scenarios show his waits and the wait for him:

- `castle`: the road's carrier comes back for the laid good and stands next to the flag with the frame `0x54` while the keeper is on it.
- `castle-full-flag`: eight stones lie on the castle's flag. The keeper waits at the door from the pass 264 to the pass 396. The carrier takes a stone at
  the pass 384, and the keeper lays his good on the place that it left.
- `castle-settler-leaves`: two geologists leave the castle from the pass 262 on. Both slots fill, and the keeper takes no good until the count at `+0x4a` is 0
  (the pass 317).

**The direct path** (`0x42a250` to `0x42a2e1`) is the end of a hand-out in `0x42965c`. It runs while the item's word at `+0x4a`
is 0. It reads the worker's word (`+0xa`) of the building that the good goes to, and goes on only where that settler is in state
`0xc`. It then gives him the good of the first slot, as his own turn does, with two differences: his word 12 takes the constant
`0x3c`, which is the offset of the slot's destination in the item, and the step out begins at his next turn. The good's flag looks for
a way to the flag slot `0x3c`. Where none leads there, the good gives that destination up and goes on as a good with none
([Goods at a flag](goods.md)).

**Inferred:** no game takes this path. A building that asks for goods has a worker in another state or none, and with none its word names
the settler slot 0. A real game's slot 0 holds a dummy in state 0 (`0x421530`). **Emulated:** `direct-path` writes a keeper's slot into the served
building's word by hand. In a harness game without the setting `dummy=settler` the castle's keeper has the slot 0, so the verbs with the phase routine blank the
state byte of slot 0 for the call of `0x42965c` (`tools/GhidraDump/README.md`).

**In the engine:** `StorageDistribution.TakeDirectly` ports the path although no game reaches it, so that the hand-out is the program's
routine whole and `direct-path` holds it. A building with no worker names none, and one that names the settler slot 0 names a settler like any
other.

## The outstanding slots

**Status:** confirmed (`0x429771`, `0x42a16a` to `0x42a24a`), **emulated**.

A storage item holds two goods it has handed out and its keeper has not taken yet. The bytes `+0x3a` and `+0x3b` are the goods, 0
for none. The words `+0x3c` and `+0x3e` are their destinations, a flag's slot or 0. The allocation of the item (`0x45dd1c`)
clears both slots.

A hand-out puts the good into the first slot where that is empty, and else into the second. It lists only storages whose second
slot is empty, so a storage with two goods hands nothing more out. The test comes before the one of the goods switch (`0x429784`), so it holds back
an emptying storage too ([The switches](#the-switches)). It does not look at the room on the storage's flag, and it asks for no
keeper. So a castle under construction and a storehouse whose keeper has not arrived each fill their two slots and stop. The keeper
carries both goods out when he takes his place.

What a take-down, a release, and the goods switch do to the slots stands in [Removal](removal.md#the-goods-a-storage-has-handed-out).

## A settler waiting in the storehouse

**Status:** confirmed (`0x43cd06`, `0x43cc5f`, `0x438eeb`), **emulated**.

A settler that comes home to a storage enters it as `Settler_EnterStorage` says. Its state becomes 1, its mode 0, and the
item's slot goes into its word at `+0xe`. A settler of job 21 enters through `Settler_EnterStorageJob21` (`0x43cc5f`), which
also adds 1 to the item's word at `+0x40`.

Its turn in state 1 (`Settler_WaitInStorage`, `0x438eeb`) puts it into the item's list of waiting settlers of its job (the word
at `+0x42` plus twice the job). The word at `+0x4a` is the item's count of settlers leaving. Where bit 3 of the item's byte 1
is set and that word holds less than 3, the settler leaves instead. Its mode becomes `0xfd`, the word counts it, and the list
head is cleared where it names him.

## The take-down

**Status:** confirmed (`0x4617fd` and the loop `0x461b22` to `0x461c3e`), **emulated**.

`Building_Remove` (`0x4617fd`) has a branch for the type byte values `0x60` and `0x28`. These are the types `0x18`, the
castle, and `0xa`, the storehouse. The branch runs after the territory update where the type is `0x60`. Where bit 4 of the
building's byte 5 is set (the item stands) it:

1. Counts the goods in the item's [outstanding slots](#the-outstanding-slots) lost (`Good_CountLost`, `0x462c8d`,
   [Removal](removal.md#the-goods-a-storage-has-handed-out)). It takes the words at `+0x20` and
   `+0x22` of the item off the total of resource 1 (`+0x4c` of the game state).
2. Frees the item (`Table120_Free`, `0x45e012`). The goods in stock are gone with it.
3. Walks the settler table up to its high-water mark. A settler whose node is the building's and whose state is 1 or 15 is a
   settler of the storage:
   - The first twelve go to state `0x1c` (they leave and walk home).
   - Each further one is freed (`Table16_Free`, `0x45e273`).
   - A freed knight (job 22 to 26) takes its weight, 1 shifted left by its level, off the player's strength (`+0x11a`, the
     subtraction at `0x461bdf`).
   - Every freed settler lowers the player's count of its job (the word at `+0x2` times the job less `0x3a` before the player
     block).

The common part that follows sends the worker home. The keeper (the settler the word at 10 names) loses his job, takes state
`0x1c` or `0x19`, and goes home. The building burns as every building does (byte 5 bit 5, the countdown word `0x7ff`, the
clock in the word at `+0xe`), and its flag's request bytes `+0x42` and `+0x44` are cleared.

**Emulated:** a castle of player 1 with 19 settlers in its item (`capture-castle`) and a storehouse with 16 and with 7
(`down-store-many`, `down-store-few`). The recordings show:

- Of the settlers of the node in state 1 or 15, the twelve first in slot order escape (state `0x1c`) and the rest are freed. A
  storehouse's keeper is no settler of state 1 or 15: he leaves on top of the twelve through the worker branch.
- A freed knight takes off the weight of its level: 1 for a level 0 knight, 8 for level 3. A freed settler of another job
  takes none.
- The player's strength falls by the sum, and the counts of the jobs fall by one for each freed settler.
- The castle bit (byte 2 bit 0) of the player is set before and after the burn: the take-down does not clear it.
- The burning building's slot is free after the countdown has run out. The burned lines show the escaped settlers in several
  states when it frees.
- In `capture-castle` all but one are still in `0x1c`, and one is in `0x35`.
- In `down-store-many` the first eight are in `0x10` and the last five in `0x1c`.
- In `down-store-few` six are in `0x10` and one in `0x35`.
- In `capture-castle-worker` most are in `0x35`.

## The searches

**Status:** confirmed (`0x45d3ea`, `0x42965c`, `0x42b67b`, `0x42c046`, `0x45d10f`), **emulated**
(`src/Adapters.Tests/Storage/storage-searches.txt`, `settler-searches.txt`).

The program finds a storage by the bits of its flag. The castle's placement (`0x442704`) writes `+0x42 = 0xc0` and
`+0x44 = 0x80` into the castle's flag. The keeper's start (above) writes the same two bytes into a storehouse's flag. Each
search reads one bit:

| Search | Bit | Switch that clears it |
|---|---|---|
| A settler's request (`0x42b67b` for a carrier, `0x42c046` for a worker) | bit 6 of `+0x42`, the storage mark | none |
| The pick of a storage to walk to (`Storage_Pick`, `0x45d09b`, the test at `0x45d10f`) | bit 7 of `+0x42` | settlers |
| The search for a good with no request (`Flag_StorageSearch`, `0x45d3ea`) | bit 7 of `+0x44` | goods |

A settler's request and the pick of a storage to walk to follow land roads alone
([Water roads](settlers.md#water-roads)).

A storehouse with no keeper yet has an unmarked flag, and the take-down clears the flag's bytes ([The take-down](#the-take-down)).
So no search reaches either one.

**A settler's request** is `Building_RequestWorker` (`0x42be63`), its second entry for a geologist (`0x42be14`), and
`Road_RequestCarrier` (`0x42b455`), and `Road_RequestBoatman` (`0x42b4bc`). It asks for a carrier, a boatman, a worker,
a storehouse's keeper, a knight, a geologist, or a settler without a job. It takes a settler from a storage that refuses
settlers or empties them out, as from any other storage. **Emulated** (`settler-searches.txt`): each of the scenarios
`*-refusing-storehouse*` and `*-emptying-storehouse*` presses a settlers button on the nearest storage of one request.
The request then takes that storage's settler. A request passes by a storehouse whose flag is unmarked
(`worker-storehouse-without-keeper`) or that is taken down (`geologist-storehouse-taken-down`).

**A good with no request** takes `Flag_StorageSearch` (`0x45d3ea`), which the goods turn calls:

- The search runs level by level over the roads that hold a carrier, from north to east. It answers the first neighboring flag
  whose `+0x44` has bit 7 set (the building's flag word).
- The search tests no owner. A road joins the flags of one player only, so the storage it reaches is that player's own.
- It answers none at once where the flag it starts at is itself marked. So a good on a storage's own flag, the castle's too,
  has no destination. It takes the road that holds a carrier ([Goods](goods.md#the-road-of-a-good-that-reaches-no-storage))
  and looks again at the next flag.
- **Emulated:** `surplus-storehouse`, a log on the flag between the castle's flag and a storehouse's gets the storehouse's
  flag. The road to it leaves the flag to the north, which the search reads before the west road to the castle. A log on the
  storehouse's or on the castle's flag gets none.

**The hand-out to the requests** is `Storage_HandOutGoods` (`0x42965c`, [Materials for a building
site](construction-materials.md#the-castles-hand-out)):

- The routine takes each step of the drawn order and each player, from player 3 down to player 0.
- It lists the player's storage items in slot order that hold the step's good and whose second outstanding slot (`+0x3b`) is
  free. It races them in one search.
- Each listed storage's flag starts a level-by-level search of its own over the roads that hold a carrier. A flag the searches
  reach is labeled with the storage whose search reached it first. Within a level, the earlier listed storage's flags come
  first. So one storage's search never steps onto a flag another has reached.
- A storage keeps the best rank above 15 its own flags found. After each level that reached a new flag, every storage's best
  rank grows by a quarter and one (up to 255). A storage at 255 searches no further.
- Then each storage that found a request hands out, from the last listed down to the first. The request's rank becomes 0, the
  site counts one more good on its way, and the stock falls by one. The good goes into the storage's first free slot with the
  destination ([The outstanding slots](#the-outstanding-slots)).

**Emulated:** these scenarios record the hand-out:

- `site-tie`: the castle and a storehouse both hold planks, and the site's flag is one flag from each. The earlier listed, the
  castle, serves it.
- `site-storehouse`: the castle's planks are taken to 0. The storehouse serves the plank steps, and its stock falls.
- `sites-both`: two sites. The castle serves the one at the flag it labels first, and the storehouse serves the one beyond its
  flag, in each cycle. It shows each storage's best rank, the label of the first search to reach a flag, and the last listed
  storage's hand-out first.

**The empty-out branch** of the routine (bit 1 of the item's byte 1) is in [The switches](#the-switches).

## The switches

**Status:** confirmed (`0x447956` to `0x447ba6`, `0x429784`, `0x438eeb`, `0x42ede2`, `0x45d10f`). **Emulated**
(`src/Adapters.Tests/Storage/storage-switches.txt`) for the six handlers and the two empty-outs. Also emulated
(`settler-searches.txt`, `storage-searches.txt`) are two cases: a request that meets a pressed storage, and a press
while a settler or a good is on its way to the storage.

A storage has two switches, one for goods and one for settlers, each set to accept, refuse, or empty out. The panel of a castle
and of a storehouse (screen `0x26`) has six buttons. They are the panel actions 195 to 200 of the table at `0x44668c`, and
their handlers lie in the cluster `0x447956` to `0x447c37`. Each handler resolves the player's selected node to the building
there, its item, and the item's flag (`0x447c38`). It also sets the panel redraw word to `0x2c`. The handlers act on any
building's item, so the castle has the switches too. A refuse or an empty-out button acts only while the view's second pointer
button is held (bit 3 of the view's byte 1). The two accept buttons do not test it.

| Action | Handler | Item byte 1 | Flag byte | Release |
|---|---|---|---|---|
| 195 accept goods | `0x447956` | bits 0 and 1 clear | `+0x44` bit 7 set | none |
| 196 refuse goods | `0x4479a3` | bit 0 set, bit 1 clear | `+0x44` bit 7 clear | `0x4311e6` |
| 197 empty goods out | `0x447a35` | bits 0 and 1 set | `+0x44` bit 7 clear | `0x4311e6` |
| 198 accept settlers | `0x447ac7` | bits 2 and 3 clear | `+0x42` bit 7 set | none |
| 199 refuse settlers | `0x447b14` | bit 2 set, bit 3 clear | `+0x42` bit 7 clear | `0x4310bd` |
| 200 empty settlers out | `0x447ba6` | bits 2 and 3 set | `+0x42` bit 7 clear | `0x4310bd` |

Bit 2 bars a storage from new settlers ([New settlers](new-settlers.md#making-one-settler)). It is part of the settlers switch,
so a refusing and an emptying settlers switch both bar the storage.

The releases are two parts of `Flag_ReleaseGoods` (`0x4312ed`):

- `0x4310bd` is the settlers part. It takes a settler whose target is the flag and whose mode is below 0. The settler is on its
  way in state 2, 1, or `0xf` (or 5 or 7 with next state 2). It takes mode `0xfe` and target 0 and picks a storage again.
- `0x4311e6` is the carriers' goods part. The load of a carrier in state 3 or `0xd` (or 5 or `0xb` with next state `0xd`)
  whose destination is the flag loses it.
- So does each good on a place of any flag (the shared tail `0x43144f`). A good with a direction keeps none, and its flag gets
  its turn again, as the take-down's release does ([Removal](removal.md#taking-a-building-down)).
- The same tail empties each storage's outstanding slot that names the flag ([Removal](removal.md#the-goods-a-storage-has-handed-out)).

A good with no destination looks for a storage again at its flag's next turn, and a refusing storage is no pick.

**Emulated:** a settler walking home to a storehouse changes its way at a refuse or an empty-out press on the settlers switch.
It keeps its way at a refuse press on the goods switch (`settler-searches.txt`, `home-settlers-switch-refused`,
`home-settlers-switch-emptied`, `home-goods-switch-refused`). A good lying on a flag or carried toward the storehouse ends at
the castle after a refuse press on the goods switch (`storage-searches.txt`, `surplus-nearer-storehouse-refused` and
`-refused-carried`).

What the switches change:

- **The searches.** A flag with bit 7 of `+0x44` clear is no storage to the search for a good with no request. A flag with bit
  7 of `+0x42` clear is no pick for a settler who looks for a storage to walk to. The settlers' requests read neither bit, so no
  switch hides a storage from them ([The searches](#the-searches)). **Emulated:** the bits the buttons write
  (`storage-switches.txt`, `panel-buttons`), and the requests of a refusing and of an emptying storage. Also emulated
  are the good's search and the pick of a settler on his way home past a refusing storehouse.
- **Emptying goods.** The hand-out routine (`0x42965c`) lists a storage for the race only with byte 1 bit 1 clear. For an item
  with the bit set (`0x429784`), the branch to `0x42992b` goes through the good numbers 25 down to 0. It takes a good whose
  stock word is not 0. Of those, it takes the one with the greatest byte in the player's evacuation order. The byte must be
  above 0 and above every earlier one.
  With none it does nothing. Otherwise the stock falls by one (`0x429893`), and the good number plus 1 goes into the item's first free
  outstanding slot (`+0x3a`, else `+0x3b`) with destination 0 (`0x4298a1` to `0x4298fb`). The branch runs at each step of the drawn order
  until both slots are taken. It does not look at the room on the flag. The [keeper](#the-keeper) carries the good to the flag,
  where it lies with no destination.
- **Emulated** (`storage-switches.txt`, `castle-goods-empty-out`): the button is pressed at the pass 200. Two goods leave the stock at the pass 229, and
  each further one at the first routine after the keeper took a good (the passes 262, 328, 394, and so on). The first four reach the flag at the passes
  264, 330, 396, and 478. The gold (code 15), of the highest order, goes first, and the gold ore (code 14) follows.
- **The evacuation order** is the player block's bytes from `+0x60`. `Player_SetGoodsOrder` (`0x445643`) writes them, and the
  panel's reset button `0x447e1c` calls it. The order's bytes by good code are:
  - Codes 1 to 10: 5, 3, 6, 1, 2, 4, 7, 8, 9, 10.
  - Codes 11 to 20: 12, 13, 11, 25, 26, 14, 15, 16, 17, 18.
  - Codes 21 to 26: 19, 20, 21, 22, 24, 23.
- **Emptying settlers.** A settler in state 1 (`Settler_WaitInStorage`, `0x438eeb`, `0x438f2d` to `0x438f78`) leaves the list
  instead of entering it. That needs bit 3 set and the item's count of leaving settlers (`+0x4a`) below 3. The list head goes
  where it names him, the mode becomes `0xfd`, and the count rises. The state becomes 15 (`0x43dd4a`), which steps out through
  the door and lowers the count again. The branch runs on into that step in the same turn, so the settler leaves at once
  where the door is free. The count then does not rise past that turn.
- **After the door.** The next state after state 15 is `0x49` for mode `0xfd` (`0x43de51`). State `0x49` (`0x43584a`) draws
  the generator for two bytes, each masked with 15. A value below 8 becomes the value less 15, so each offset is 8 to 15 nodes
  away to either side. The state redraws until the node has no object and a height other than 0. It takes the offsets as its
  walk (mode and word `+0xc`) and sets the walk's state, `0x10` for most jobs and `0x35` for the knights (jobs 22 to 26).
  There is no test of the owner. After the walk the settler goes home as any settler does, and a refusing storage's flag is no
  pick.
- **Emulated** (`storage-switches.txt`, `castle-settlers-empty-out`): the castle's three first settlers leave at the passes 60
  to 62 (state 15, mode `0xfd`, count `+0x4a` 1 to 3). The next one leaves each time one is gone. Each steps out (state 5,
  next `0x49`, mode `0xfd`), draws in state `0x49`, and walks with the offsets in its mode and word (the first: mode `0xf6`,
  word `0x80f7`). The engine holds the same state, mode, word, and next byte at the same passes.
- **The tail.** The countdown request for a settler of job 21 runs only where the item's byte 1 and `0x0a` is 0 (`0x42ede2`).

### The switches in the engine

`StorageItem` holds `GoodsSwitch` and `SettlersSwitch`, each a `SwitchMode` (accept, refuse, empty out). `BarsNewSettlers`
reads true for a settlers switch that is not accept. `Flag.IsStorage` is the storage mark, which the settlers' requests read in
`StorageSearch`. Setting it sets `Flag.AcceptsGoods` and `Flag.AcceptsSettlers` to accept, as the keeper's start does. These two
are the bit-7 marks: the search for a good with no request reads the first, and `StorageSearch.Pick` reads the second.

`CommandKind.SetSwitch` (`SetSwitchHandler`) names the storage by its building's node and sets the item and the flag mark
together. It applies one rule to every player (INV-0020). It refuses with no change these commands:

- A node with no building.
- A building of another player.
- A building with no storage item (a site, or a building that is no storage).
- A command with no switch or no setting.

The history records `switch-set` on the building. The digest mixes the command's switch and setting, and the two switches of
each storage that is not accepting in both. The digest also holds every storage past a player's first, in slot order. For
each it holds the stock, the waiting list, and the counts of leaving and jobless settlers. A game with one storage a player
digests as it does
without this part. The play-script verb is `set-switch <x> <y> goods|settlers accept|refuse|empty-out` (`README.md`).

The engine departs in these places:

- **Stand-in:** the panel's refuse and empty-out buttons act on a plain click. The engine tests no second pointer button.
- **Stand-in:** the evacuation order is a rule table value of each good (`GoodEntry.EvacuationRank`), the same for every
  player. The History Edition source reads it from `0x445643`. The basic set's rank is the good's transport priority. The
  original keeps the order in the player block, where a panel changes it. The engine has no such panel.
- `StorageDistribution.Evacuate` is the empty-out branch. `StorageSwitchRecordingTests` compares the stock, the slots, the keeper's bytes, and the goods of
  the castle's flag with `castle-goods-empty-out` after each pass.
- A refusing or emptying goods switch runs the goods part of the release (`0x4311e6`). `Removal.ReleaseCarrierGoods` is the
  loops of the take-down's release without its settlers part.
- A settler on its way to a storage whose settlers switch changes is sent to pick again at once (`SetSwitchHandler`). It
  becomes a `ToStorage` with no target, as the settlers part of the release does.
- `CastleRoster.Idle` sends the waiting settler out (`Leaving` with `ToWander`, and `Wanders`, state `0x49`, in
  `WalkHomeBehavior.Wander`). `CastleRoster.EmptyOutOf` takes the step out of the door in the same turn. `Tail` tests both
  emptying switches.

## In the engine

`StorageTable` (ADR 0027) holds the items. Its `Limit` is the slot limit. The engine sets none, because the program's value is
inferred, so only a test makes the table full. The storehouse is a placeable building (`BuildingPlacement.Types`, after the
large castle), and its site is served and built as any large building's is.

- **The handler** is `CastleRoster.HandleStorehouse`. The first turn takes the item from the table. A full table changes
  nothing, and the building asks again at each turn. The turn anchors the building and its flag in the item, sets the status
  bit 4 (`Building.AtWork`), and sets the building's fill bytes to full. Then each good handed in is stocked
  (`CarrierBehavior`, for every storage).
- The turns after ask for the keeper while no worker is inside or on the way. The keeper is a settler of job 0 and no tool
  (`CastleRoster.KeeperRequest`). The message 7 is not posted. The item takes a zero stock (`StorageTable.Allocate`), so
  that each good handed
  in is counted in it. The first turn ends before the tail (`0x42ed8d`), as the program does.
- **The tail** (`0x42edb9`) is `CastleRoster.Tail`, which the castle's handler ends in too.
- The countdowns are two. The first is the castle's own `+0x174`, the repeated request for a knight before the tail, which is
  not ported. The second is the tail's `+0x160` (`PlayerBlocks.JoblessCountdown`), which is 0 at a game's start (the
  emulator's `cd=` field). It falls where a worker is inside and the item holds no settler without a job. Where it was 0, it
  starts again at 5 and asks for a settler of job 21 (`CastleRoster.RequestJobless`, see **The searches**).
- The mask of the two emptying switches is [ported](#the-switches). The item's gold goes into the player's sum of castle gold
  (`PlayerBlocks.CastleGold`), so the gold behind the morale counts every storage of the player. The node's settler link is
  cleared where it names a settler that stands elsewhere.
- **Emulated:** `gold-storehouse` in `src/Adapters.Tests/Military/military-gold.txt` (a castle with 3 gold and a storehouse with 7: the
  gold total and the morale rise with the 10). The emulator stands the storehouse's first turn at the stand, so its tail runs
  one building turn earlier than the engine's. `MilitaryGoldTests` compares the lines from the pass 97 on.
- **The keeper** is the start routine of job 0 (`CarrierRules.Start`). The carrier the building asked for (the building's
  worker slot names him) clears the node's link and marks the flag as a storage's (`Flag.IsStorage`). He becomes a castle
  settler (job 4, state 12, timer `0x3f`). `CastleRoster.KeepStorage` is his turn in state 12 (`BuiltCastle`), of the castle's
  keeper too. `HutWork` holds his step out and the put (`StepsOutWithGood` and `PutsDownGood`, which carry the good and its destination), and
  `WalkHomeBehavior.EnterStorage` his way back in.
- **The outstanding slots** are `StorageItem.FirstOutstanding` and `StorageItem.SecondOutstanding`. The digest mixes them for each storage whose
  slots are not as the allocation leaves them.
- **The engine's settler table has no dummy.** So the first castle's keeper has the settler slot 0, where a real game's has the slot 1.
  Every word that names a settler is therefore empty by its own value. `SettlerMovement.Occupant`, `StorageItem.Waiting`, `Building.Worker`,
  `Building.Asked`, and `KnightInside.Previous` hold no settler as null. So the keeper of the slot 0 holds the flag's node, waits in a list, and
  takes a building as every other settler does. An exporter writes 0 for none, and for the slot 0 too. `Game.Digest` tells the two apart in the
  lists and in a building's worker.
  The castle's scenarios of the recording run with the harness's setting `dummy=settler`, and their replay puts a settler into the slot 0 first. So the
  engine's keeper has the recorded slot there. One departure is left: the settler pass takes the slots by their number modulo 16, so the turns of
  the settler in the slot 0 come one pass before the original's.
- **He is drawn** as a carrier, with the good on his step out of the door ([Settlers](settlers.md)).
- **Stand-in:** a settler that walks into a storage and is not the one its request picked is no worker of it. The request sets
  `Building.Asked` where it picks a settler (`0x42be63`). `WalkBehavior.Enter` sets no bit 6 and leaves bit 7 as it stands for
  another settler. So a storehouse that waits for its keeper keeps asking for him (before the request) or keeps its keeper on
  the way (after it). The start routine does nothing for a settler that the building's worker slot does not name
  (`CarrierRules.Start`). The program's entering code (`0x4398ea`) sets bit 6 for every entrant, the door routine `0x43c96b`
  sets no bit, and no address shows the distinction. So both guards are the engine's own.
- **The flag's mark** reads as the two bytes the keeper's start writes (`FlagEncoder.StorageMark`). `StorehouseStandsTests`
  replays the scenarios `site-keeper` and `site-table-full`. It compares the building's bytes and the item's owner, flag,
  and building words. It also compares the keeper's bytes up to his start and the flag's two bytes with `stand-stock`
  (`site-keeper` keeps no flag
  token, so the flag's bytes stand on that capture).
- **A layout** stands a finished storehouse with its keeper walked in from the castle, as the other layout workers are
  (`WalkBehavior.StandWorkerInHut`). Its first turn runs at the first pass.

### The searches in the engine

The searches of the goods are ported over every storage of the player. `GoodsTransport` reads the storage mark of a flag
(`Flag.IsStorage`) for the search of a good with no request (`GoodsTransport.StorageSearch`). `PlaceCastleHandler` sets the
mark for the castle's flag, and the keeper's start sets it for a storehouse's. `StorageDistribution` races the listed storages
(`FlagRequestSearch.Race`, which the good's own search runs with one start).

A listed storage's good goes into its outstanding slots, and its keeper carries it out ([The keeper](#the-keeper)).
`KeeperCarryOutRecordingTests` compares the slots, the keeper's bytes, and the goods of the storage's flag after each pass. In `castle` it also compares
the waiting carrier's bytes, and in `castle-settler-leaves` the count of settlers leaving.

The settler searches are `StorageSearch`, which `CastleRoster` and `WalkHomeBehavior` use:

- It walks the flags generation by generation from the start flags, directions 5 to 0. A flag is a storage's where
  `Flag.IsStorage` is set. The castle's flag has it from its placement and a storehouse's from its keeper's start. A take-down
  clears it (`0x4617fd`).
- `Find` returns the first storage in search order whose list holds a settler of the job (`CastleRoster.Holds`).
- Where none does, it returns the first storage that can make one (`CastleRoster.Makes`: a settler without a job and the
  tools, or the sword and the shield). It goes on for 7 generations after the generation that storage was found in. The number
  is the word `+0x10a` of the player block, which the program writes once at `0x42055e`. A holder found in those generations
  wins.
- The worker, the knight, the geologist, and the carrier requests take the settler from the item they find. The tools come
  from the same item. The generation cap of `0x3e2` flags and the second level variant of the knight request (bit 5 of the
  second player byte) are not ported.
- A request for job 21 (`RequestJobless`) takes the listed settler of a storage whose count `+0x40` is above 4. It sends the
  settler in state `0xf`, mode `0xfe` to the requesting storage's flag (`Errand.ToStorage.Target`), and counts it in the
  source's `+0x4a`.
- Each item keeps its count of settlers without a job in `StorageItem.JoblessCount`, which the entry, the making, and the move
  maintain.

**The recordings** `settler-searches.txt` (`SettlerSearchRecordingTests`) use the emulator verbs `worker`, `remove`, and
`home` with the scenario settings `stores` and, for `home`, `down` and `switch`. They hold these cases:

- The requests of a hut for a worker (woodcutter, forester), a knight, and a carrier.
- The geologist's click.
- The move of a settler without a job.
- The walk home.

Each case runs with the nearer storehouse holding the settler, holding none, and cut off from the roads. The engine holds what
the recording holds from the pass 16 on (the waiting settlers enter their lists at their first turn). Further scenarios:

- `home-storehouse-taken-down-on-the-way` takes the picked storehouse down (`down=100@14,8`) while the settler walks. The
  settler goes on to the castle.
- `home-no-storage-left` takes the castle down before the walk. The settler keeps searching in state `0x10`, `0x19`, and `0x2`.
  Its replay clears the castle flag's storage mark, which is what the take-down leaves the searches (see the castle's fall
  below).
- `home-tie-goes-to-the-storehouse` and the other `home-` scenarios record the pick at the first flag and its keeping.
- `knight-castle-holds-storehouse-has-weapons` and `carrier-nearer-storehouse-empty` add the stock of swords and shields to the
  compared fields.
- `worker-nearer-storehouse-makes-with-hatchet` and `knight-nearer-storehouse-makes` record the storehouse that makes a settler
  from its own stock.

In the last two, the storehouse holds two settlers without a job and the hatchet (or a sword and a shield). The castle holds
the other farther maker's stock (7 swords and 7 shields, no hatchet). The `worker` verb's SETs `lw@PASS,JOB,0` write 0 into
the castle's list word of each asked job. They do so at the pass 32 and at each pass from 43 to 66. A waiting settler of the
castle enters
its list again at its next turn (the castle's woodcutter at the passes 42 and 58 of its recording). So the castle holds no
waiting woodcutter, or no waiting knight of any level, while the request runs. The replay clears the castle's list word with
`StorageItem.ClearWaiting` at the same passes.

The first request at the pass 32 is the hut's carrier: the storehouse sends the first of its two settlers without a job. He
leaves with job byte `0x00` (job 0). The second request at the pass 65 makes the asked settler of the storehouse's second
settler without a
job. It leaves with job byte `0x14` (job 5, the woodcutter), and the storehouse's hatchet goes from 1 to 0. Or it leaves with
job byte `0x58` (job 22, the first of the knight jobs 22 to 26), and the sword and the shield go from 1 to 0 each. In both, the
storehouse's count of settlers without a job goes from 1 to 0 and its count sent out from 0 to 1.

### The walk home, the take-down, and the fall in the engine

- **The walk home** picks once with `StorageSearch.Pick` at the first flag. The pick is the nearest storage flag by land roads, or -1,
  where the settler walks on in state `0x19`. It keeps the pick in the settler's target word to the end of the walk
  (`ToStorage.Target`), as the
  original does (`0x45d09b`). So a storage that appears nearer on the way, or a tie, changes nothing.
- A take-down, a burn, or a capture can remove the storage's building (`ReleaseGoodsFor`, `0x4312ed`). Then a settler whose
  target is its flag is sent home again (mode below 0), searches for a flag, and picks again. A settler on its way to a
  building that is taken down does the same. The same release covers a settler sent to another storage by the move of settlers
  without a job (`RequestJobless`, mode `0xfe`, job 21).
- The settler enters the item of the storage at the flag it reaches and waits in that item's list. A settler without a job is
  counted in its `+0x40` (`0x43cc5f`).
- **The take-down** (`Removal.FreeStorage`) runs in `TakeBuildingDown` for every building that has a storage item. That covers
  a click, the computer's take-down, the radius-2 sweep of a capture (`Removal.HandOver`), and a lost node
  (`Removal.TakeDownLostNode`).
- The take-down counts the goods of the outstanding slots lost and takes the stock's gold goods off the total of resource 1. It frees the item with its stock. The settlers on the
  building's node in the activities of states 1 and 15 go on in slot order. The first twelve go to state `0x1c`, and each
  further one is freed. A freed knight takes its weight off its owner's strength and its level's count
  (`PlayerBlocks.KnightsAt`). The keeper is sent home by the worker branch (`SendWorkerHome`).
- **Not ported:** the count of the other jobs, since the engine holds only the knights'.
- **Emulated:** `down-store-few` and `down-store-many` of `src/Adapters.Tests/Buildings/storehouse-takedowns.txt`, quoted by
  `StorehouseTakeDownTests`.
- A click on an own storehouse gets click class 3 of the check `0x44b6e6`, so the remove tool offers it. The storehouse has
  object code 3 and object class 5. The castle has object class 6, and its node gets click class 0, so its click is refused
  (`Removal.ClickClass`).
- **The castle's fall** (`Removal.TakeDown`, the capture's call of `0x4617fd`, [The capture](military-fight.md)): the castle's
  item takes the storage branch above. The branch leaves byte 5 bit 4 of the castle's building set, which the engine keeps as
  `Building.AtWork` of a building with a storage item. The owner keeps the player's castle bit (`PlayerBlocks.HasCastle`), its
  storehouses, and the supply.
- The scenario `castle-down-serves` of `storehouse-supply.txt` takes the castle down by `0x4617fd` before pass 100. It runs a
  settler supply with two storehouses and an occupied guard hut that holds the land of one of them. The storehouse on the hut's
  land stands and goes on making settlers, split over the items as before (the freed castle's item is out of the table). The
  castle's loss takes the other one's land, so it goes down with its item at the same pass.
- `castle-falls-owner-places` of `military-removals.txt` runs the fall with the owner's guard hut, and the owner's placements
  of sites after it (`b@14,15` and `b@16,3`) match on every byte.
- The word `+0x108` of the player block names the castle's item slot, and `Table120_Free` clears only the slot's bit. The
  item's bytes stay until the allocator gives the slot to another item (`PlayerBlocks.FreedCastleItem`, read by
  `EmergencyCheck`, [Emergency program](emergency-program.md)).
- The castle's own settler, in state 10 while the castle is built, stands by with nothing to build where its castle burned
  (`CastleRoster.StandByCastle`). The original writes the freed slot's bytes, which no routine reads.
- The `home-no-storage-left` replay (`SettlerSearchRecordingTests`) clears the castle flag's storage mark and takes no castle
  down. The `home` verb's world keeps the flags and roads after the castle's fall (the recording's searches find them). The
  engine's fall takes the owner's land and with it every flag.
