# Mining

This note covers the work of the four mines and their miner: how a mine asks for food, how the miner eats, how he digs the deposit of his
mine, what a try takes off the map, what he carries out, and when the original reports a mine empty. The buildings, the workers, and their
start are in [Mining buildings](mining-buildings.md); the settings that rank the food request are in
[Distribution settings](distribution.md). Addresses and routine names are in the [Program index](program-index.md#simulation).

**Emulated.** The harness verb `mine:` (`tools/GhidraDump/emulate.py`, the verb `construct:` with the player's messages and flag bytes
listed, and a `d@PASS,X,Y,BYTE` entry in its SETS field that lays a deposit by hand) ran each scenario of `src/Adapters.Tests/Jobs/mine-work.txt`
and the engine matches it: the miner's 16 bytes, the mine's first 14 bytes, the request bytes of its flag, every deposit byte that changed, and
the generator, at each pass the fixture lists (`MineWorkTests`, category `Install`). The scenarios are a fed granite mine, one with no food that
waits at the food check until food arrives, one that is left with no deposit and reports itself empty, and the coal, iron, and gold mines.

## The deposit each mine digs

**Status:** confirmed. The names of the four mines are confirmed by it.

The start routine of the miner (`Miner_Start`, `0x43dae0`) writes a digging byte into byte 14 of his item: the byte of the table at `0x43dc83`
for the mine's type, 4, 3, 2, and 1 for the types 5 to 8. The digging byte is the type of a map node's deposit
([Map form](map-form.md)). The table at `0x434941` gives the good a dig of each deposit type brings out: for the types 1, 2, 3, and 4 the goods
14, 11, 13, and 10 (gold ore, iron ore, coal, stone). So the type 5 digs stone, the granite mine; the type 6 coal; the type 7 iron ore; the type
8 gold ore. The engine reads both tables into the catalog entry of each mine (`BuildingEntry.Digs`, `MineDigging`); no rule reads a deposit type
or a good from a mine's code (INV-0014).

At the first entry (byte 11 not 0 at the door) the start routine also sets bit 4 and clears bit 3 of the mine's status, and its flag asks for
class 0 in the first request word at rank 0 (bytes `+0x42` to `+0x44` of the flag item). Class 0 is the class of the fish, the meat, and the
bread in the table at `0x464117`. For the granite mine it also sets bit 5 of the player's byte `+0x163` (`0x43db97`), whether the program is over or not. That byte holds the flags of the
player's emergency program, which every player runs ([The emergency program](emergency-program.md)): the player check `Player_CheckWarnings` (`0x42abed`) reads bit 5 with bits 3 and 4 (`0x42b08a`) before it ends the program. The engine sets the bit as the original does. **Not ported:** the engine has no hints or messages.

## The request for food

**Status:** confirmed.

The handler of each mine type (`0x42dab6`, `0x42db94`, `0x42dc72`, `0x42dd50`) asks for its miner as the other buildings do. With the miner
inside, and after a request that found none or made one of a settler without a job ([The builder](construction.md#what-a-request-leaves)), it keeps the rank of its flag's first request word: the high byte of the player's food setting of the type (`+0x140`, `+0x142`,
`+0x144`, `+0x146`) shifted right by the food the mine holds, on site and on the way (the two nibbles of byte 8), and 0 where it holds eight or
more. It is the same rank rule as the mill's request for grain ([Milling](milling.md#the-rank-of-the-request-for-grain)). The castle hands a
food good to the mine's flag, and the hand-out takes the rank back to 0 until the next turn of the handler.

## The cycle

**Status:** confirmed; **emulated**.

The miner's work is state `0x1d` (`Miner_Work`, `0x43430d`). Byte 11 holds the stretch of a cycle. Each turn takes the time since the last
turn off the timer in the word at 2; where the timer has run out the stretch's handler runs, and a handler that adds to the timer goes on with
the next stretch in the same turn where the add did not carry.

| Byte 11 | What the handler does |
| --- | --- |
| 0 | Draws once. Where the draw's low three bits are 0 the stretch becomes 1, else 2 (one cycle in eight looks at the food). Adds 100 and the draw's low nine bits to the timer. |
| 1 | The food check. With food on site (the high nibble of the mine's byte 8) it takes one and goes on as the stretch 2 does. Without, he takes the node, shows the frame `0x62`, and adds `0x100` to the timer: where that does not carry the timer becomes `0xff`. The stretch stays 1, so he asks again, and waits there until food arrives. |
| 2 | Takes the node, the frame `0x7d`, the timer `0x17f`; the stretch becomes 3. |
| 3 | Clears bit 4 of the mine's status, the frame `0x7e`, adds `0x130` to the timer; the stretch becomes 4. |
| 4 | Lets the node go, sets bit 3 of the mine's status, and makes the first try (below). The stretch becomes 6. |
| 6, 7 | The second and the third try; the stretch becomes 7 and then 8. |
| 8 | Clears bit 3 of the status, takes the node, the frame `0x7f`, the timer `0x12f`; the stretch becomes 9. |
| 9 | Sets bit 4 of the status, shifts the mine's word at 12 left by one and adds 1 where a try brought a good (below), the frame `-0x80`, adds `0x180` to the timer; the stretch becomes 10. |
| 10 | Lets the node go. With no good in byte 13 the stretch is 0 and the timer 0. With one he goes out with it: the good goes into byte 11, bytes 12 and 13 clear, byte 15 is 13, and the state is `0xb` (`Settler_StepOutWithGood`, `0x43e1d0`), which puts the good on the flag ([Sawmilling](sawmilling.md)). |

The stretch 5 is never taken: the handler of the stretch 4 moves it on by one and the common part of the tries by one more. A try draws once,
keeps bits 2 to 6 of the draw, and takes the entry of that number in the spiral table (`Spiral`) around the mine, the entries 0 to 31. No entry is added to
the draw. The entry 0 is the mine's own node, which holds an object of the codes 1
to 4, so no try hits it. A try hits where all of these hold:

1. The node's deposit byte is not 0 and its type (the top three bits) is the digging byte of the miner.
2. The object code of the node (the low seven bits of its object byte) is 0 or at least 5: a node with a flag, a building, or the castle
   (codes 1 to 4) is no ground to dig.

On a hit the amount (the low five bits) goes down by 1, and a deposit left with no amount takes the whole byte to 0, so the node holds no type.
The good of the deposit type goes into byte 13, and the stretch becomes 8 whatever its number was, so the tries after a hit are not made. The
same stretch 8 follows the third try where none hit, with byte 13 still 0.

## The word of the cycles and the empty report

**Status:** confirmed; **emulated**.

The mine's word at 12 is a history of its cycles, held as the building's `MineHistory` (`src/Domain/Jobs/MineHistory.cs`). A finished mine starts its history at its first recorded cycle. It starts from the word at 12 that its build left, which is 1 for a second party's finished building. A digging rule in its content entry makes no difference. The stretch 9 reads it before it shifts it: where it is exactly `0x8000`, the mine has made
15 cycles with no good since the cycle that last brought one, and the original calls `Msg_Post` (`0x431c31`) with the message `4` for the
granite mine (the type less 5, times 32, plus 4), the node of the mine, and the player. `Msg_Post` writes it into the first free of the
player's 64 message slots and sets bit 3 of the player's byte 2. In the same case, for a player with bit 7 of byte 2 set (the test is of that bit alone, `0x4346ef`, so a computer player), the original also
takes the mine down (`0x4617fd`) before it posts the message, and the engine does so. The stretch's other writes follow the call: the mode byte
has gone up first (`0x43463d`), then the word shifts, the frame becomes `0x80`, and `0x180` is added to the timer. Where the sum does not carry the
original's loop goes on with the stretch the mode byte names (`0x434345`), and the turn ends where it carries. A mine of any other player stays.
The emulator shows the word, the take-down and message calls, the frame, the timer, and the mode byte of the stretch for a computer player's mine of
each of the four types, and for a person's mine and a carry of the timer for type 5 (`mine-*` in `src/Application.Tests/Computer/emergency-program.txt`; the verb `mineempty`
skips the take-down call, so it does not show what the take-down does to the worker). **Stand-in:** after a take-down the engine ends the turn at
once, where the original's loop would take the next stretch if the take-down left the mode byte as the stretch wrote it; what the take-down leaves
there is not recorded. The shift that follows makes the word 0, so the report is
made once for each time the word reaches `0x8000`: a mine that digs again and then runs dry again reports again. A mine that has never brought a
good keeps the word it was placed with. The engine records the report as the event `mine-empty` on the mine (the slot list of the messages is
not ported: nothing reads or clears it).

The emulator shows the report once: the scenario `mine-granite-empties` (`src/Adapters.Tests/Jobs/mine-work.txt`) has it in the pass 12163 as `empty=1`,
and the scenarios `mine-empty-type-5-computer` to `-type-8-computer` (`src/Application.Tests/Computer/emergency-program.txt`) show the message call `msg=`
for each type. The recordings hold no player bytes: bit 3 of byte 2 and bit 5 of `+0x163` come from the routines `0x431c31` and `0x43dae0`.

## The count of gold

**Status:** confirmed; **emulated**.

`Map_Resource1Total` (`+0x4c` of the game state, type 1 deposits: gold) does not change with a dig: no routine of the miner writes it, and the
scenario `mine-gold` shows six digs of gold with the count unchanged. The count falls only where a flag or a building takes a deposit's node
(the link takes the byte) and where a lost gold good counts against it ([Goods](goods.md)). So "the map's gold count follows mining as the
original's does" is that mining leaves it as it is; the engine's count stays through a dig (`MinerTests`) and through the `mine-gold` replay (`MineWorkTests`).

## Removal

The removal of a mine is `0x4617fd` as for every building ([Removal](removal.md)): the mine's fill bytes go to 0 (the food on site is not
given back), the goods on their way to the mine's flag are taken back (`ReleaseGoodsFor`), and the miner goes home.

## In the engine

- `MinerRules` (`src/Application/Jobs/MinerRules.cs`) holds the start, the handler (`Turn`), the cycle (the activity `Mines`), the search
  (`JobSearch`: entries 0 to 31, a node with a unit of a deposit and an object of 0 or at least 5, INV-0017; a try adds the mine's deposit type
  to that test) and the empty report. The deposit type and the
  good are the catalog's (`MineDigging`).
- A node with a flag's or a building's link holds no deposit in the engine's map (the link takes the byte), and the original reads the link's
  byte as a deposit; the object test refuses such a node in both, so no try differs.
- The basic set's `digs` keys, goods with class 0 for the food (`fish`, `meat`, `bread`), and its hand-out steps for that class are
  stand-ins (`content/basic/`).
- **Not ported:** the player statistic of the goods made and the message slots.
