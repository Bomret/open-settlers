# Computer roads

This note records how the computer player finds and builds a road: the road search, its judgment of a node, its commit,
and the flag search that starts it. Addresses and routine names are in the
[Program index](program-index.md#simulation). The executor that calls the searches is in
[Computer player](computer-player.md). The person's road rule is in [Roads](roads.md). Evidence: the program index rows
of `0x46e00b`, `0x470032`, `0x46f7cb`, `0x46a599`, `0x46fe00`, and `0x46fe6d`, and the emulator verb `airoad`
(`tools/GhidraDump/README.md`), whose recording `src/Adapters.Tests/Computer/computer-roads.txt` the tests of `ComputerRoads` replay.

## The road search

**Status:** confirmed.

The search `0x46e00b` starts at the node in the player's words `+0xfc` and `+0xfe`. It builds a grid of 19 by 19 cells
around the start and fills it ring by ring: a ring is the nodes at a given distance, up to 8 rings, and the scan stops at the
first ring in which no node got a cost. A node gets a cost, or becomes a **target**, through the node judgment
`0x470032`, and only where at least one of the six cells next to it already has a cost.

The directions of a path are the engine's: 0 east, 1 south-east, 2 south, 3 west, 4 north-west, 5 north. A path has up to 21
steps.

### The judgment of a node

A node that another player owns is left out. Then, in this order:

- **A flag** is a target of the first kind (up to 16 of them) when the player's word `+0x1a4` is 0 or more. Where the word is
  below 0, a flag the flag search stamped in the word `+0x1a6` is left out. With `+0x1a4` other than -1 a stamped flag whose
  byte 2 is not 0 (a flag more than three roads from the start) stays a target.
- **With bit 4 of player byte 3 set** (the free-site mode), a node with a road or an object is left out. A node whose own
  terrain and the terrain around it are water costs 2. For another node 3 or more rings from the start, the evaluator
  `BuildSite_Evaluate` judges it: with node state 7 or 4, site 1, and bit 1 of player byte 3 clear (below), the node is a
  target of the second kind. The original's last water test reads the wrong byte and always passes. The engine does as the
  original does.
- **With bit 4 clear**, a node with the lake bit, or with an object of class 2 or more, is left out. A node with a road is left
  out while `+0x1a4` is below 0; otherwise it is a target of the second kind where the evaluator gives state 4, site 1, and
  bit 1 clear. A node without a road costs 20 where the evaluator gives state 5 or more and site 4 or more or 2, 3 for site 3,
  4 where the node or its north-west neighbor lies in water, 0 where all six nodes around are the player's, and 3 otherwise.

**Bit 1 of player byte 3.** The evaluator sets it on entry and clears it only where the node is the player's, holds no
object, is no edge-only node, is not all water, and none of its six neighbors holds a flag. A target of the second kind is a
node where a flag could stand with no flag next to it.

### Costs and layers

The cost of a step is 3 plus the cost of the cell it enters, plus a height penalty: a difference of 2 adds 1, of 3 adds 3,
of 4 or more adds 8. A layer extends every cell reached in the layer before by one step, up to 21 layers. A cell keeps its
cheapest cost. Before the layers run, the center cell is blocked, the six cells next to it get 30 more (up to 63), and the
player's farms and foresters add the **avoidance** costs of two fixed shapes to the cells around them: a hexagonal 13 by 13
shape of 4 to 9 around a forester (building type byte `& 0x3f` = `0x24`, object code 2), and a 7 by 7 shape of 7 to 9 around a
farm (`0x30`, object code 3). The sum is capped at 63. The shapes are program data at `0x46f722` (169 bytes) and `0x46f6f1`
(49 bytes), **confirmed**: the engine reads them from the program through the History Edition source
(`ProgramTablesImporter`) and hands them to the search as `RuleTables.RoadAvoidance`, so no copy of them lives in the engine
(INV-0011). The basic set states its own made-up shapes in `content/basic/rules/world.jsonc` (**stand-in**), and a set that
states none is refused at load.

### The list and the choice

Each target gets the score of its cheapest path minus its target number. A target of the second kind adds half of the score to
itself. The search takes the target of the smallest nonzero score. It stops where there is none, or where the word `+0x1ba`
(the threshold) is not 0 and the score reaches it. Where the word `+0x19c` (the limit) is not 0 and the limit times the
path's length (16 bits) does not exceed the score, the target is dropped and the search takes the next. Otherwise it calls the
commit. Where the commit builds the road, the word `+0x19e` becomes 0 and the search goes on with the remaining targets, so one
call builds several roads.

## The commit

**Status:** confirmed for the checks and the writes. The bookkeeping is below.

The commit `0x46f7cb` fails, and writes nothing, where any node of the path but the last has road bits. For a target of the
second kind it then judges the last node with the evaluator: with state 4 it needs site other than 0 and bit 1 clear; otherwise
it needs bit 4 of player byte 3, state 7, site other than 0, and bit 1 clear. The commit puts a flag on that node.

The word `+0x1a4`, at 0 or below: the threshold becomes the smaller of twice the score and 70 where it was 0, and the limit becomes
the word `+0x1a8` where it was 0. Above 0: the word counts down, and at 0 the threshold becomes 70 and the limit 10.

**The writes against the person's road.** The commit writes each road node through `0x46fe00` and the helper `0x45086a`, as
`Road_Commit` (`0x444e68`) does for the person's road ([Roads](roads.md)). The emulator recordings show the same map bytes and
flag item bytes as the engine's `BuildRoad` command gives for the same path (`+3`, `+4`, the far-end direction byte at
`+0x3c + direction`, the length class, and the far flag pointer), for every built road in the recording, so the engine sends the
path as the `BuildRoad` command and adds nothing to it (ADR 0024) for every road built with bit 4 of player byte 3 clear,
site ends included (the recordings `-sites`, `-huts`).

**The free-site mode (bit 4 set).** Confirmed for the missing `+4` writes, inferred for `0x4655d4`. The commit differs in two
writes that the road command does not make:

- It leaves the `+4` bytes of both flag items alone (the writes of the commit's tail test the bit). The recording `-bit4`
  shows a built road whose changed flag item bytes hold `+3` and none at `+4`. The person's rule sets `+4` for a land road, so
  a land road the engine built for this mode would differ.
- For a second-kind target whose last node the evaluator gives state 7 (site other than 0, bit 1 clear), it puts the flag and
  then calls `0x4655d4`. That routine reads the player's node, looks at the six nodes around it for the road bit and owner of
  a neighbor, runs `0x465d55` for each hit, takes down roads through `Road_TakeDown`, and calls `0x45086a`. It is not
  recovered further (**inferred**), and nothing in the person's rules matches it.

So the engine refuses every road of the mode: `ComputerRoads` lists the mode's targets (the recording `-bit4` pins the list,
sites 3 or more rings away included) and `Run` hands none of them to the caller. A slice that needs the mode ports the two
writes first, with an emulator recording of the state-7 commit.

## The flag search

**Status:** confirmed for the branches. The meaning of flag byte 2 beyond "depth marker" is **inferred**.

The flag search `0x46a599` takes a flag. A flag with all six road bits (byte `+3`, water roads included) does nothing. Otherwise it takes a new stamp
(`0x42ca7a`) and walks the flags that land roads join (byte `+4`, [Water roads](settlers.md#water-roads)), breadth first, from the flag: each reached flag gets the stamp in its word 0
and a depth marker in its byte 2 (0 for the first three layers, 0xff after). A flag whose request byte `+0x42` has bit 6 (a storage's flag) that the walk meets
sets a mark. At the end of the third layer and of each later one, where the mark is set, the walk stops and the player's words
become `+0x1a4` = -2, threshold 100, limit 20, `+0x19e` = 0, so a storage any number of roads away, not only within three
layers, gives -2, and the walk goes on layer by layer until it meets one. Where the walk runs out of flags with no storage met,
`+0x1a4` = -1, threshold 0, limit 0, `+0x1a8` = 12, `+0x19e` = 0xffff. The recordings `-deep` (the castle's flag four roads
from the start: -2) and `-nostorage` (no land road reaches a storage: -1) pin both ends. A layer also stops once 994 flags are
stamped. The engine stops stamping once the layer being built holds 994 flags (`ALayerOfTheFlagSearchStampsNoMoreThan994Flags`).
**Inferred:** whether the 994 counts the layer or all stamped flags, and whether the original stamps the flag that passes the limit,
are not recorded, as no emulator run reaches a layer that large. The search clears bit 4 of player byte 3 and runs the road search from the flag's node.
The port reads a flag as a storage's flag through a caller-given test. The emulator's castle flag is the only flag with that
bit in the recordings.

## In the engine

The search is `ComputerRoads` in `src/Application/Computer/ComputerRoads.cs`, over the typed map. Its interface keeps the shape of the
original's code: `Candidates(player, x, y, settings)` lists the targets of one search, `Run(...)` takes the cheapest under the
threshold and the limit and hands each accepted road to a callback that sends it as `PlaceFlag` and `BuildRoad`, and
`ConnectFlag(...)` is the flag search. The plan for this slice named one call, `ComputerRoads.Find(player, from, to)`, that
returns the directions of a road from one node to another. The port has no such method: the original's search (`0x46e00b`)
has no named target. It scores every flag and every site in reach from the start node and takes the cheapest, so a caller
that wants a road to a named node would have to filter the list, and no routine of the program does. Porting the original's
shape outranks the planned name, so the callers of this slice use `Run` and `ConnectFlag`.

Where the engine departs from the program: the free-site mode builds no road (above), and the basic set's avoidance shapes are its own.
