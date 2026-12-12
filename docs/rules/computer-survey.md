# Computer survey

This note records the first part of the computer opponent's survey (`Ai_UpdatePlayer`, `0x474da3`): the counters that the survey fills for a node and
the ring searches that fill them. The node sampling, the goal conditions, the goal lists, and the attack scorers have their sections when their
slices land. Evidence: the program index rows of `0x478f2b` to `0x479ade`, and the emulator verb `search` (`tools/GhidraDump/README.md`).

## The counters

**Status:** confirmed.

A computer player's block holds four arrays of 44 words (88 bytes each) one after the other from `+0x1dc` to `+0x33b`. A search adds to a counter of
the first array by the counter's byte offset, so an offset past the first array's end reaches the next array. The first array holds the sum over every
ring of a search; the other three hold a copy of the sum after the first rings, which the survey reads as how much lies near the node. The counters
the searches name (byte offsets in the array):

| Offset | Counts |
| --- | --- |
| `0`, `2`, `4` | nodes the player owns, nobody owns, another player owns |
| `6`, `8` | nodes of plain-land terrain (codes 4 to 7), of mountain terrain (codes 11 to 14) |
| `0xa` | nodes with the water mark (bit 7 of the object byte), and, from `0xa` up by 2 for each building type 0 to 31, nodes with that building |
| `0x3e` | nodes of terrain `0x55` with an object the table counts nowhere |
| `0x4a` | nodes with a road; from `0x4a` up by 2 for each deposit type 1 to 7, nodes with that deposit |
| any other | the offset the object counter table names for the object on the node |

## The object counter table

**Status:** confirmed. `Ai_ObjectCounters` (`0x479213`) holds one byte for each object code 0 to 127. A byte 1 to 127 is the offset of the counter that
the object adds to; 0 counts nothing for the object; a byte with bit 7 set sends the search to the type of the building the node links to. The
History Edition source reads the table from the program, the basic set states its own invented values (**stand-in**), and a set that states none is
refused at load (`RuleTables.ObjectCounters`). A game on tables with none is refused when a computer player is set up.

## The ring searches

**Status:** confirmed by the emulator (the verb `search`: 18 runs on a map of 32 by 32 nodes with every node random, for each site class from three nodes,
one at each side of the seam).

`Ai_RunSearches` (`0x478f2b`) clears the first array and runs the searches of the site class of the player's node (player block `+0x101`; a value other
than 1 to 5 runs class 0's). A search walks rings round the node: ring k holds 6 k nodes. It starts one step south-east of where the ring before started
and goes north, north-west, west, south, south-east, and east, k steps each. Every node adds the weight of its ring, 18 for ring 1 and one less for each
ring further out. The walk wraps at the map's edges. The classes run these stages (rings in the stage, search, array the sum is then copied to):

| Class | Stages |
| --- | --- |
| 0, no site | 2, `Ai_RingScanFinished`, 3; 2, same, 2; 2, same, 1; 3, same, none. The player's own owner bits are the node's own owner. |
| 1, flag | `Ai_RingScanFlag` only |
| 2, mine | 1, `Ai_RingScanBuiltPlain`, 3; 3, same, 2; 8, same, 1 |
| 3, small | 3, `Ai_RingScanBuilt`, 3; 4, same, 2; 5, `Ai_RingScanBuiltPlain`, 1 |
| 4, large | as 3, then 6 rings of `Ai_RingScanOwners` |
| 5, castle | `Ai_RingScanFull`: 3, 4, 5, and 6 rings, with copies to 3, 2, and 1 after the first three |

The copies are the steps `0x479a9a`, `0x479abc`, and `0x479ade`; the program index had them as searches. A class that makes fewer copies leaves the
other arrays as they were. Every search first adds the node's owner: the player's own, nobody's, or another player's. They differ in what else a node adds:

- `Ai_RingScanFull` (`0x479293`): the object (the table's counter, the water mark, or the terrain `0x55` count), the deposit of the node (the three
  high bits of the byte of the node's second record), and the terrain.
- `Ai_RingScanBuilt` (`0x479403`) and `Ai_RingScanBuiltPlain` (`0x47958c`): the object, the building's type for an object the table sends to its building,
  and a road. The first also counts terrain `0x55` for an object the table counts nowhere.
- `Ai_RingScanOwners` (`0x4796f1`): the owner only.
- `Ai_RingScanFinished` (`0x47978c`): the object and the building's type, no road, and no building that is a site.
- The flag class (`0x4798e0`) tests the terrain byte of the node and of its north-west and north neighbors, unless the node's low nibble is 8 to 10 (the
  test is skipped). The terrain suits a flag when the node's byte has none of the bits `0xc0` and the north-west byte has none of the bits `0xcc` and the
  north byte none of `0xc0`; or when the node's byte has one of `0xc0`, the north-west byte has one of `0xc0` and one of `0x0c`, and the north byte has one
  of `0xc0`. Where it suits, the obstacle counter takes 100 and no ring is walked. Where it does not, the counter takes `0xffff` and three rings add owners,
  water marks, and roads; where the test is skipped the three rings run and the counter keeps its word.

**Oddities:** the flag class's counter wraps past `0xffff` as the rings add to it; a building whose type the original numbers 26 and up adds to a
counter that another count also uses (the building at offset `0xa + 2 × 26` is the offset `0x3e`).

## In the engine

- `ObjectCounterTable` (`src/Domain/`) and `RuleTables.ObjectCounters`: the History Edition source reads the table (`ProgramTablesImporter.ObjectCounters`,
  which refuses a program whose search routine loads another address); the basic set states it in `content/basic/rules/world.jsonc`.
- `OpponentCounters` and `RingSearches` (`src/Application/`) hold the arrays and run the searches over the map and the building table. A building's type
  is the low five bits of its catalog entry's original code; a building of a type with no original code counts nothing, since the original has no such
  type (**departure**). The original's table holds even offsets only, and the engine's counters are words, so an odd offset is not ported.
- `src/Application.Tests/ring-searches.txt` holds the emulator's runs and `RingSearchesTests` replays them.
