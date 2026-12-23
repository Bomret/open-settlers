# Territory

This note records how the program gives the nodes around a changed node their owners. It covers which buildings claim, how much each claim
weighs, which player wins a node, and the count of nodes each player owns. Addresses and routine names are in the
[Program index](program-index.md#castle-and-build-sites). The owner bits are in [Build sites](build-sites.md#the-node-state), the castle's
start territory in [Castle](castle.md), and the military buildings in [Military buildings](military-buildings.md).

**Emulated.** `territory:` of the emulator harness (`tools/GhidraDump/emulate.py`, `EmulateMapStart.java`) runs `Territory_Update`
(`0x45e375`) on an empty map with the buildings the command writes into the building table. `src/Adapters.Tests/Military/territory-updates.txt` holds
its output for these runs:

- the castle alone, and each military type alone
- the three military types with the castle, twice, the second time at nodes a layout can reach
- a site, an unoccupied building, and a burning building
- four players, and a tie in both orders
- a claim across the edge of the 32 by 32 map, and one on the 64 by 32 map

`TerritoryUpdateTests` replays them.

## The update

**Status:** confirmed, **emulated**.

`Territory_Update` (`0x45e375`) takes the changed node in the register block's column and row and runs five passes: `0x45e44b` clears the
scratch grid, `0x45e4ca` adds the influence of every claiming building, `0x45eb4c` assigns the owners, `0x45ed5f` takes a removed building's
claim down, and `0x45f154` rescans the enemy distance. The scratch grid holds one plane of 17 by 17 bytes for each of the four players.

## The influence scan

**Status:** confirmed, **emulated**.

`0x45e4ca` walks a window of 33 by 33 nodes around the changed node, wrapping at the map's edge. A node holds a building when its object code is 2
to 4 and its flag byte has the building mark (bit 1); the building's item comes from the slot in the node's link byte. The item's type byte
(byte 4, with the player in its low two bits) picks the claim:

- The castle (type `0x18`, `0x60` standing and `0xe0` while it is built) claims from its placement, with no check of its state.
- The guard hut (`0x2c`), the watchtower (`0x54`), and the large castle (`0x58`) claim only where bit 4 of byte 5 is set, which is **Occupied**.
  Their type byte has bit 7 set while a site: a site claims nothing.
- Any building with bit 5 of byte 5 set, a building that burns, claims nothing.

A claim lays the weights of its type over a radius mask of 17 by 17 nodes (`0x45e89f`) centered on the building, into the plane of its player.
The mask holds, for each node, 9 less its distance from the building out to 8 steps, and 0 beyond. The distance is the larger of the two offsets
where they have one sign, and their sum where they have not. The grid's neighbors are east, west, and the two diagonals south-east and north-west.

The weight of a mask value comes from a row of ten bytes. The castle and the large castle use the row at `0x45e881`. The watchtower uses the row at
`0x45e88b`, and the guard hut uses the row at `0x45e895` (loaded at `0x45e625`, `0x45e648`, and `0x45e66b`). A weight of `0xff` holds the node
outright: the cell becomes `0x80`, which no sum of other weights reaches. Any other weight is added to the cell and capped at `0x7f`. A cell
held outright takes no weight. The mask values 8 and 9, the building's node and its six neighbors, hold outright for all three rows.
All three types reach 8 steps. They differ in the weights past the neighbors. The sum does not depend on the order of the buildings.

The scratch grid covers the 17 by 17 nodes around the changed node, so a building up to 16 nodes away reaches its edge. On a map 32 nodes wide
the window holds its first and its last column in one node. The building is seen at both places, and each places its claim in the grid
by its own offset. No node of the grid is reached twice, since the grid is narrower than the map.

## The owner assignment

**Status:** confirmed, **emulated**.

`0x45eb4c` walks the 17 by 17 nodes of the scratch grid's extent, from the north-west corner. For each node it takes the highest cell over the
four planes. It takes the lowest player on a tie, and nobody where every cell is 0. It compares that with the owner bits of the node's height byte.

Where the node had no owner, it takes the new one, and the player's count (`+0x112`) rises by 1. Where the owner differs, the node loses the old
owner, whose count falls by 1. Then `0x45ed5f` takes down what the old owner had on the node: the buildings on it and round it, the roads, and the
flag ([Removal](removal.md#the-take-down-of-a-lost-node)). The node then takes the new owner, if any, and its count rises by 1. The take-down runs
with the node's owner cleared and the old owner's count already fallen. A node whose owner does not change is not touched.
Nodes of the square that no claim reaches lose their owner, which is how a removed building gives its territory back.

The first castle's territory, 217 nodes, is this update over the castle alone (emulated: 217 nodes on the maps of `castle-placements.txt`).

## The enemy-distance rescan

**Status:** confirmed for what it runs, **emulated**.

`0x45f154` walks the 51 rows of a hexagon within 25 steps of the changed node (widths 26 to 51 to 26). For each castle and military building it finds, it runs the scan of
`Building_SetEnemyDistance` (`0x45f402`, [Military buildings](military-buildings.md#the-enemy-distance)). The scan writes the two
low bits of the building's status byte. The engine keeps them as `Building.EnemyDistance`; `Territory.Update` ends with the rescan over the hex distance 25 around the changed node.

## Occupied buildings in a layout

**Status:** confirmed for the entry state, **inferred** for the use as an occupied building's state.

The start of a mission finishes a building by `0x41f2d2`. Byte 5 of its item gets bit 4 (occupied), and byte 4 loses bit 7.

For each knight of the building's room (3, 6, or 12 by type), the start creates a settler inside. Its state byte (10) is `0x46`, `0x47`, or `0x48` for the guard hut, the
watchtower, and the large castle. Its timer word is 6000, its node is the building's, and its byte 0 is the job 22.
The building's byte 8 gains `0x10` for each knight. The building's word at 10 takes the settler's slot, and the settler's word at 14 takes the building's former word at 10.
So the knights form a list. The start then calls `Territory_Update` for the building's node.

## Two parties

**Status:** confirmed, **emulated** (`src/Adapters.Tests/Military/mission-placements.txt`, `territory-updates.txt`).

A second party's occupied military building claims into the plane of its own player. Where the claims of both parties reach a node, the node goes
to the party of the higher weight and to the lower-numbered player on a tie. The mission's placement runs the update for each building of the
second party, and the emulated run holds the nodes that changed hands ([Military buildings](military-buildings.md#a-second-partys-buildings)).
The nodes round the first building of the mission are given to the party before its first update, and count in its owned nodes (`+0x112`).

## In the engine

- `Territory` (`src/Application/Military/Territory.cs`) is the update, with `Update(x, y)` and `OwnedNodes(player)`. The weights are the type's
  `BuildingEntry.Claim` (`TerritoryClaim`). `ProgramTablesImporter` reads the three rows and checks the mask. The basic set states them in
  `content/basic/rules/buildings.jsonc` as a stand-in, with smaller radii for the guard hut and the watchtower. Its reader refuses a `claim`
  on a type other than the castle without a `knightRoom`, and a `knightRoom` without a `claim`.
- `Building.Knights` and `Building.Occupied` hold the knights inside. `BuildingEncoder` writes bit 4 of byte 5, the high nibble of byte 8, and the
  word at 10. `KnightInside` is the knight's activity (states `0x46` to `0x48` and `0x4b`, named by its `KnightPost`). Its turn is the promotion draw ([Military buildings](military-buildings.md#the-knights-inside)).
- A layout's building entry takes `knights`. `Garrison` moves that many of the castle's waiting knights inside, from the castle's own settlers,
  which keep their slots. Each knight takes the post the entry at the door gives (`KnightRules.StateOf`), for a type a content set adds too
  ([Military buildings](military-buildings.md#the-knights-arrival)). It refuses more than the building's room or than the castle holds, and it runs the update. The castle's placement runs it too.
- `Territory.TakeDownLost` is called for each node that loses its owner, after the node holds none and the old owner's count has fallen
  (`0x45ed5f`). `Removal.TakeDownLostNode` is the take-down ([Removal](removal.md#the-take-down-of-a-lost-node)). A game of one player loses a node
  only through the removal of an occupied military building ([Removal](removal.md#taking-a-military-building-down)).
- `Territory.Give` gives a node nobody owns to a player and counts it, for the nodes a second party's first building takes. A layout's
  second party creates its knights in `Garrison` and raises `PlayerBlocks`.
- **Not ported:** the player's other counts of settlers that `0x41f2d2` raises, and the settlers' own cap by owned nodes.
- **Engine departure:** the digest holds the owned-node counts only where a count differs from the nodes the map holds for the player, because the
  owners are in the digest already.
