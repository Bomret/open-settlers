# Smelting

This note records the work of the two smelters: the iron smelter (building type `0x12`) and the gold smelter (type `0x17`). Each takes one
coal and one ore and makes one iron or one gold. It covers the building handler's two requests and their ranks, the start routine of the
smelter worker (job 10), his work state `0x1e`, and the step out with the metal. The building types, their sizes, materials, and the worker's
request are in [Mining buildings](mining-buildings.md). The ranks' words are in [Distribution settings](distribution.md). The goods and their
classes are in [Food buildings](food-buildings.md#the-goods). Addresses and routine names are in the [Program index](program-index.md#simulation).

**Emulated.** The smelters were run in the emulator (`tools/GhidraDump/emulate.py`, the verbs `goods` and `remove`) and compared with the engine:
`src/Adapters.Tests/Jobs/smelter-walks.txt` (`SmelterWalkTests`) and `src/Adapters.Tests/Buildings/smelter-removals.txt` (`SmelterRemovalTests`). The
scenarios are an iron smelter with a coal and an iron ore, with the coal alone, and with the ore alone, a gold smelter with a coal and a gold
ore, and an iron smelter with two coals and three ores. The tests that need no install are in `SmelterTests`.

## The two requests

**Status:** confirmed.

A smelter's flag asks for two goods at once, one in each of its two request words ([Construction materials](construction-materials.md)).

| Smelter | First word: coal | Second word: ore | Output |
| --- | --- | --- | --- |
| iron smelter | class 2, rank from player word `+0x152` | class 1 (iron ore), rank from `0xff` | iron, good 12 |
| gold smelter | class 2, rank from player word `+0x154` | class 0 (gold ore), rank from `0xff` | gold, good 15 |

- The classes are the table `Good_DestinationClasses` (`0x464117`): coal is class 2 of the first word, iron ore class 1 of the second, and
  gold ore class 0 of the second. The goods' own numbers are 13 (coal), 11 (iron ore), 14 (gold ore), 12 (iron), and 15 (gold).
- The building counts the coal it holds in its fill byte 8 and the ore in its fill byte 9 (the byte the good's kind in `Good_Kinds`,
  `0x462d6d`, names). In each byte the high nibble counts the goods on site and the low nibble those on their way. The two counts are kept
  apart: a coal never counts in the ore's byte.
- The start routine (below) writes both class bytes with rank 0 at the first entry of the worker. The handler then keeps both ranks.

## The handler

**Status:** confirmed.

`Building_HandleIronSmelter` (`0x42de2e`) and `Building_HandleGoldSmelter` (`0x42df73`) are the same code, but for the player word. Both
look the player block up through the owner and then run in two steps.

- **The request for the worker.** With bits 2, 6, and 7 of the status clear, the handler asks for a settler of job 10 with no tool
  (`0x42be63`, [Mining buildings](mining-buildings.md#the-workers-and-their-tools)); a request that finds none sets bit 2.
- **The ranks.** With the worker inside (bit 6), or on the turn of its request for a worker, the handler keeps the ranks through the flag pointer at
  `+0xe` of the building. Where the coal held (both nibbles of byte 8) is below 8, the rank of the first request word (flag `+0x43`) is the high
  byte of the player word shifted right by that count: the word at `+0x152` read at `0x42dee1` for the iron smelter and the word at `+0x154`
  read at `0x42e026` for the gold smelter. At 8 or more the rank is 0. The ore is counted the same way in byte 9: the rank of the second
  request word (flag `+0x45`) is `0xff` shifted right by the ore held, or 0 at 8 or more (`0x42df4f` to `0x42df6f`, and the same code in the
  gold smelter's handler).
- **The turn of the request.** The handler tests bit 6 of its scratch word after the request (`0x42de94`, `0x42dfd9`). The bit is set after a
  request that failed and after one that made the worker of a settler without a job
  ([The builder](construction.md#what-a-request-leaves)). No smelter worker waits in a storage's list
  ([Mining buildings](mining-buildings.md#the-castles-settlers)), so each request of a smelter ends in one of these two ways, and its turn writes both
  ranks. The class bytes are 0 until the worker's start, so no good is sent for these ranks. **Emulated:** `builder-iron-smelter` and
  `builder-gold-smelter` of `src/Adapters.Tests/Buildings/construction-mining.txt`: from the pass 5543 on the coal's rank is `0x7f` (iron
  smelter) or `0xff` (gold smelter), the ore's is `0xff`, and both classes are 0.

So the smelters read the words at `+0x152` and `+0x154`. The weaponsmith's handler (`0x42e68c`) reads the word at `+0x156` at `0x42e73f` for its
coal, in the first request word, and `+0x150` at `0x42e7b0` for its iron, in the second.

## The worker's start

**Status:** confirmed. The names are **inferred**.

The start routine of job 10 (`0x43d035`) runs when the settler has stepped through the door. With byte 11 `0xfe` he goes into the storage.
Otherwise:

- He lets his node go (the node's settler word is cleared).
- His byte 13 becomes 0 where the building's type is `0x12` and `0xff` for any other, which is the gold smelter (`0x43d0a6` to `0x43d0b5`).
- Where his byte 11 is not 0 (the first entry, not the return after a step out) the flag asks for both goods: the class bytes of the two request
  words become `4` (class 2, coal) and `2` (class 1, iron ore) or `1` (class 0, gold ore), with the ranks 0 (`0x43d10f` to `0x43d139`).
- His byte 11 becomes 0 and his state `0x1e` (`0x43d13c`).

## The work, state 0x1e

**Status:** confirmed.

State `0x1e` (`0x434133`) works in stretches. The settler's byte 11 is 0 while he waits and `0xff` while he works; the low byte of the word at 12
counts the stretches left.

- **Waiting.** With no coal on site (the high nibble of the building's byte 8 is 0), or no ore on site (the high nibble of byte 9), he changes
  nothing. With both he takes one of each (each high nibble falls by one), sets bit 4 of the building's status, sets byte 11 to `0xff`, the
  frame to `0x82` (iron smelter) or `0x81` (gold smelter, byte 13 not 0), the count to `0x14`, the timer to `0x17f`, and the stamp to the clock,
  and claims his node. With one input he never works: the coal or the ore stays on site.
- **Working.** The time since the stamp comes off the timer. Where the timer has run out, the stretches follow one after the other
  (`0x43425a`): where the count is 0 the work is over; else the count falls by one, the node is let go where it reaches 0, and `0x180` is
  added to the timer. The next stretch follows at once where that leaves the timer behind (the sum carries). So he works 0x14 stretches with the
  node held and one more with the node free.
- **The end.** Bit 4 of the building's status is cleared, byte 11 becomes 12 (iron) or 15 (gold), the word at 12 becomes 0, byte 15 becomes `0xd`,
  and he goes on at `0x43e1d0` ([Sawmilling](sawmilling.md#the-step-out-and-the-plank)): the player's count of goods made rises, and in state `0xb` he steps
  onto the flag, lays the metal on it (state `0xd`), and goes back in. At his next start his byte 11 is 0, so the flag's requests stay as they are.

## In the engine

- `SmelterWorkerRules` is the rules module of the smelter worker: `Turn` keeps the two ranks, `Start` is the start routine, and the activity
  `Smelts` is state `0x1e` (its phase 0 waits, 1 works with the node held, 2 is the last stretch with the node free; `Remaining` is the count).
  The frame and the metal follow the building's type, the gold smelter's or the iron smelter's; the byte 13 that `Start` writes stays in the
  settler's residue, for the exporter alone.
- `Turn` keeps the ranks on the turn of a request that made the worker, as the program does (`Building.WorkerMade`). After a failed request it keeps
  them on every turn while the request-failed bit holds, where the program writes them on the turn of the request alone. **Inferred** as
  unobservable: the written values equal the stored ones while the fill is unchanged, and no class is asked before the worker's first start.
- `TwoInputRequest` is the request of a building that takes in two goods, which the toolmaker and the weaponsmith use too: `KeepRanks` writes
  the two ranks (each good counted in the fill byte its catalog entry names, the coal in the low and the ore in the high byte in both content sets, each from its own base rank), `Ask` writes both
  class bytes with rank 0, and `RankOf` shifts a base rank by the goods one fill byte holds.
- The coal's rank base is `DistributionSetting.IronSmelterCoal` or `GoldSmelterCoal`; a command that changes the setting changes the next
  requests ([Distribution settings](distribution.md)).
- **Not ported:** the player's count of goods made, which the step out raises.
- The basic set asks coal in class 7 of the first word, iron ore in class 0, gold ore in class 1, and iron in class 2 of the second word
  (**stand-ins**, `content/basic/rules/goods.jsonc`), with a step for each in the three distribution orders.
