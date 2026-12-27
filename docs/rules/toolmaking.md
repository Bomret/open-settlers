# Toolmaking

This note records the work of the toolmaker: the building of type `0x13` and its worker, job 18. The toolmaker takes one plank and one iron and
makes one tool, picked by the player's nine tool weights. It covers the building handler's two requests and their ranks, the start routine of
the worker, his work state `0x28`, the pick of the tool, and the step out with it. The building type, its size, materials, and the worker's
request (a hammer and a saw) are in [Mining buildings](mining-buildings.md). The words the ranks and the pick read are in
[Distribution settings](distribution.md). The goods and their classes are in [Food buildings](food-buildings.md#the-goods). Addresses and
routine names are in the [Program index](program-index.md#simulation). The two-input request is the smelters' too ([Smelting](smelting.md)).

**Emulated.** The toolmaker was run in the emulator (`tools/GhidraDump/emulate.py`, the verbs `goods` and `remove`) and compared with the engine:
`src/Adapters.Tests/Jobs/toolmaker-walks.txt` (`ToolmakerWalkTests`) and `src/Adapters.Tests/Buildings/toolmaker-removals.txt` (`ToolmakerRemovalTests`). The
walk scenarios run four planks and four irons through the toolmaker with the default weights, with the saw's weight alone above 0, and with
every weight 0. The removal scenarios take the building down with the worker waiting, with a plank or an iron on its way or on site, in the
first and the last stroke of the work, stepping out with the tool, and laying it down. The tests that need no install are in `ToolmakerTests`.

## The two requests

**Status:** confirmed.

A toolmaker's flag asks for two goods at once, one in each of its two request words ([Construction materials](construction-materials.md)).

| First word: planks | Second word: iron | Output |
| --- | --- | --- |
| class 1, rank from player word `+0x14c` | class 2, rank from player word `+0x14e` | one of the tools, goods 16 to 24 |

- The classes are the table `Good_DestinationClasses` (`0x464117`): the plank is class 1 of the first word and the iron class 2 of the second
  word. The start routine writes them as the class bytes `2` and `4`, both with rank 0.
- The building counts the planks it holds in its fill byte 8 and the iron in its fill byte 9. In each byte the high nibble counts the goods on
  site and the low nibble those on their way, and the two counts are kept apart.
- The handler (`Building_HandleToolmaker`, `0x42e522`) asks for the worker with the hammer and the saw while bits 2, 6, and 7 of the status are
  clear ([Mining buildings](mining-buildings.md#the-workers-and-their-tools)). With the worker inside it keeps
  the two ranks through the flag pointer at `+0xe` of the building (`0x42e588`). A turn whose request found no worker keeps both ranks as well: the
  request's search for a flag counts the generation word at `[edi]` down (`0x42c01d`, `sub word [edi],1` at `0x42c720`), the exhausted search
  wraps it from 0 to `0xffff` and fails through `0x42c75d`, and nothing after writes it, so the bit-6 test at `0x42e588` reads a set bit
  (emulated: `toolmaker-asks-fails*` in `src/Application.Tests/Computer/emergency-program.txt`). A turn whose request made the worker of a settler
  without a job keeps them too, and one whose request a waiting toolmaker answered does not ([The builder](construction.md#what-a-request-leaves);
  emulated: `toolmakers` of `src/Adapters.Tests/Buildings/worker-request-ranks.txt`). **Not ported:** the exit of the per-generation limit
  (`0x42c71e`), which leaves the remaining count in `[edi]`. The engine keeps the ranks on
  the turns the mill's rule does (`FoodHutRequest.KeepsRank`). For each good the rank is the high byte of the player word shifted right by
  the goods held in that good's fill byte (both nibbles), and 0 at 8 or more. The planks read the word at `+0x14c` (`0x42e5ec`) and the iron the
  word at `+0x14e` (`0x42e65d`).
- The handler has a branch for a player whose block byte `+0x163` has bit 1 set: the plank rank is 0 there. The bit belongs to every player's
  emergency program, which `Player_CheckWarnings` (`0x42abed`) runs ([The emergency program](emergency-program.md)). The engine takes the branch (the bit test at `0x42e59d`).
  The boat builder's handler (`0x42e4a4`) has the same branch for its word at `+0x14a`. The engine takes it (`BoatBuilderRules.Turn`, [The boat builder](boat-builder.md#in-the-engine)).

## The worker's start

**Status:** confirmed. The name is **inferred**.

The start routine of job 18 (`Toolmaker_Start`, `0x43d511`) runs when the settler has stepped through the door. With byte 11 `0xfe` he goes into
the storage. Otherwise he lets his node go, and where his byte 11 is not 0 (the first entry, not the return after a tool) the flag asks for planks
and iron with rank 0 (`0x43d5d1` to `0x43d5e9`). His byte 11 becomes 0 and his state `0x28` (`0x43d5ec`).

## The work, state 0x28

**Status:** confirmed.

State `0x28` (`0x432e04`) works in strokes. The settler's byte 11 is 0 while he waits and counts the strokes from 1 while he works.

- **Waiting.** With no plank on site (the high nibble of the building's byte 8 is 0), or no iron on site (the high nibble of byte 9), he changes
  nothing. With both he takes one of each (each high nibble falls by one), sets byte 11 to 1, the frame to `0x90`, the timer to `0x5ff`, and the
  stamp to the clock, and claims his node. Unlike a smelter, the toolmaker does not mark the building as working. With one input he never works.
- **Working.** The time since the stamp comes off the timer. Where the timer has run out, byte 11 rises by one. Below 4 `0x600` is added to the
  timer, and the next stroke follows at once where that leaves it behind (the sum carries). So the work takes `0x5ff` and two strokes of `0x600`
  clock units, about 576 passes.
- **The end.** At byte 11 equal to 4 the node is let go and the tool is picked (below). Byte 11 becomes the tool's good, the word at 12 becomes 0, byte
  15 becomes `0xd`, and the player's count of that good made rises (saturating at 255). The settler then steps out as the smelter worker does
  ([Sawmilling](sawmilling.md#the-step-out-and-the-plank), state `0xb`): onto the flag with the tool, which he lays on it (state `0xd`), and back in. At his next
  start his byte 11 is 0, so the flag's requests stay as they are.

## The pick of the tool

**Status:** confirmed. The tools' names are **inferred** ([Goods](goods.md)).

One draw of the game's settler generator (`Rng_StepSettler`, `0x44257a`) picks the tool at the end of the work (`0x432f15` onward).

- The nine tool weights are the words at `-0x80` to `-0x70` of the player block, in the order of the offsets. The routine sums them and shifts the
  sum right by 4.
- **A sum of 0** picks by the draw alone: the tool is the good `16 + (draw * 9 >> 16)`, so each tool is as likely as another.
- **Otherwise** the point is `sum * draw >> 16`. The routine walks the weights from the first, starting at the good 16 and adding one good for each
  weight, adds each weight to a running sum, and stops at the first tool whose running sum, shifted right by 4, is above the point. So the weight at
  `-0x80 + 2k` is the weight of the good `16 + k`: the shovel, the hammer, the fishing rod, the butcher's knife, the scythe, the hatchet, the saw,
  the pickaxe, and the pliers. This **confirms** the order that [Distribution settings](distribution.md#the-words) inferred. A tool of weight 0 adds
  nothing to the running sum, so it is never picked while the sum is above 0.

## In the engine

- `ToolmakerRules` is the rules module of the toolmaker: `Turn` keeps the two ranks, `Start` is the start routine, and the activity `MakesTools` is
  state `0x28` (`Stroke` is byte 11). `Pick` is the pick of the tool and `Tools` the nine weights with their tools, which `PickTool` reads from
  `DistributionSettings` and the game's generator (`IRandomDraws`).
- The ranks go through `TwoInputRequest` ([Smelting](smelting.md#in-the-engine)): the planks count in the fill byte their catalog entry names, the
  iron in the one its entry names, each from its own base rank (`DistributionSetting.ToolmakerPlanks` and `ToolmakerIron`).
- A tool made goes to the castle as any good that asks for no building does (class "storage"), and a building that waits for a worker whose tool
  the stock lacks asks again and gets him ([Construction](construction.md)).
- **Not ported:** the player's count of goods made.
- The basic set asks planks in class 2 of the first word and iron in class 2 of the second word (**stand-ins**, `content/basic/rules/goods.jsonc`),
  with a step for each in the three distribution orders, and draws the working toolmaker as it draws the other workers at work.
