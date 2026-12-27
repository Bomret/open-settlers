# Computer roads

This note records how the computer player finds and builds a road. It covers these subjects: the road search, its
judgment of a node, its commit, the follow-up of a placed flag, and the flag search that starts a road. Addresses and
routine names are in the [Program index](program-index.md#simulation). The executor that calls the searches is in
[Computer player](computer-player.md). The person's road rule is in [Roads](roads.md). Evidence: the program index rows
of `0x46e00b`, `0x470032`, `0x46f7cb`, `0x4655d4`, `0x465d55`, `0x46a599`, `0x46fe00`, and `0x46fe6d`. Evidence too is
the emulator verb `airoad` (`tools/GhidraDump/README.md`), whose recording
`src/Adapters.Tests/Computer/computer-roads.txt` the tests of `ComputerRoads` replay.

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
- **With bit 4 of player byte 3 set** (the water road mode), a node with a road or an object is left out. A node whose own
  terrain and the terrain around it are water costs 2. For another node 3 or more rings from the start, the evaluator
  `BuildSite_Evaluate` judges it. With node state 7 or 4, site 1, and bit 1 of player byte 3 clear (below), it is a
  second-kind target. The original's last water test reads the wrong byte and always passes. The engine does as the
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
`+0x3c + direction`, the length class, and the far flag pointer). That holds for every built road in the recording. So
the engine sends the path as the `BuildRoad` command and adds nothing to it (ADR 0024), site ends included (the
recordings `-sites`, `-huts`).

**The water road mode (bit 4 set).** The search of this mode runs over water nodes and ends on a shore node, so its
road is a water road. The commit differs in two writes:

- It leaves the `+4` bytes of both flag items alone (the writes of the commit's tail test the bit), which is what makes the road a
  water road ([Water roads](settlers.md#water-roads)). The `BuildRoad` command gives a path whose triangles are water the same
  bytes (the recordings `computer-roads-water-shore` and `-water-take-in`).
- For a second-kind target whose last node the evaluator gives state 7 (site other than 0, bit 1 clear), it puts the
  flag. It then runs [the follow-up of a placed flag](#the-follow-up-of-a-placed-flag).

## The follow-up of a placed flag

**Status:** confirmed: the recordings `src/Adapters.Tests/Transport/takein-roads.txt` (the emulator verb `remove`, click `a`) and
`computer-roads-water-take-in` show it.

The routine `0x4655d4` leads each road that passes around a new flag through the flag, so that the flag splits it. It reads the
flag's node in the words `+0xfc` and `+0xfe` and does nothing where the node holds no flag. For each direction `d`, 0 to 5 in order,
with `e` the next one:

- The flag must have no road in `d` and none in `e`.
- A road must run between the neighbor in `d` and the neighbor in `e`. The neighbor in `d` must have the owner of the
  flag's node.

Each such pair goes to `0x465d55`: the road leaves the edge between the two neighbors. It goes through the flag's node,
over the edges in `d` and `e`. A carrier waiting on either neighbor takes the next turn. A settler walking along the
replaced edge takes the direction of the new one. The road is split at the flag as `Road_SplitAtFlag` (`0x4662e2`)
splits a road under a new flag ([Roads](roads.md#a-flag-on-a-road)). The road keeps its kind.

Where at least one pair was found, the routine then takes down (`Road_TakeDown`) each road of the flag that leads back
to the flag itself. It then repaints (`0x45086a`). The routine's sign tells its caller whether a pair was found.

The callers are the commit, for a site end of the water road mode, and the placement of the build task. The placement
calls it after the flag of a flag goal of the water road mode (`0x46db32`), a geologist (`0x46dd78`), and a building
(`0x46df62`). The engine runs it for the first two as the player's command `TakeInRoads` (`Removal.TakeInPassingRoads`,
ADR 0024). The geologist's and the building's calls stay a **stand-in** ([Computer build task](computer-build.md)).

## The flag search

**Status:** confirmed for the branches. The meaning of flag byte 2 beyond "depth marker" is **inferred**.

The flag search `0x46a599` takes a flag. A flag with all six road bits (byte `+3`, water roads included) does nothing.
Otherwise it takes a new stamp (`0x42ca7a`). It walks the flags that land roads join (byte `+4`, [Water
roads](settlers.md#water-roads)), breadth first, from the flag. Each reached flag gets the stamp in its word 0 and a
depth marker in its byte 2 (0 for the first three layers, 0xff after). A flag whose request byte `+0x42` has bit 6 (a
storage's flag) that the walk meets sets a mark. At the end of the third layer and of each later one, where the mark is
set, the walk stops. The player's words become `+0x1a4` = -2, threshold 100, limit 20, `+0x19e` = 0. The walk goes on
layer by layer until it meets a storage. So a storage any number of roads away, not only within three layers, gives -2.
Where the walk runs out of flags with no storage met, `+0x1a4` = -1, threshold 0, limit 0, `+0x1a8` = 12, `+0x19e` =
0xffff. The recordings `-deep` (the castle's flag four roads from the start: -2) and `-nostorage` (no land road reaches
a storage: -1) pin both ends. A layer also stops once 994 flags are stamped. The engine stops stamping once the layer
being built holds 994 flags (`ALayerOfTheFlagSearchStampsNoMoreThan994Flags`). **Inferred:** no emulator run reaches a
layer that large. So it is not recorded whether the 994 counts the layer or all stamped flags. It is also not recorded
whether the original stamps the flag that passes the limit. The search clears bit 4 of player byte 3 and runs the road
search from the flag's node. The port reads a flag as a storage's flag through a caller-given test. The emulator's
castle flag is the only flag with that bit in the recordings.

## In the engine

The search is `ComputerRoads` in `src/Application/Computer/ComputerRoads.cs`, over the typed map. Its interface keeps
the shape of the original's code. `Candidates(player, x, y, settings)` lists the targets of one search. `Run(...)` takes
the cheapest under the threshold and the limit. It hands each accepted road to a callback that sends it as `PlaceFlag`,
`TakeInRoads` where the plan asks for it, and `BuildRoad`. `ConnectFlag(...)` is the flag search. The plan for this
slice named one call, `ComputerRoads.Find(player, from, to)`, that returns the directions of a road from one node to
another. The port has no such method: the original's search (`0x46e00b`) has no named target. It scores every flag and
every site in reach from the start node and takes the cheapest. So a caller that wants a road to a named node would have
to filter the list. No routine of the program does. Porting the original's shape outranks the planned name, so the
callers of this slice use `Run` and `ConnectFlag`.

Where the engine departs from the program: the game's road rules judge the path before the flag at its far end goes out.
A refused road places neither (**stand-in**). The mode's water test can admit a node the road rules refuse, so the
original builds some roads the engine does not. The basic set's avoidance shapes are its own.
