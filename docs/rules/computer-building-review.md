# Computer building review

This note records the computer opponent's building review (`0x46aaca`, slot 3 of the executor's rotation, [Computer executor](computer-executor.md#the-rotation)):
the task that walks the player's buildings and takes down the ones that have nothing left to work on. Evidence: the program index rows of `0x46aaca`, `0x46ac33`, and
`0x46ba4b`, and the emulator verb `review` (`tools/GhidraDump/README.md`), whose recording is `src/Application.Tests/Computer/computer-review.txt`.

## The walk

**Status:** confirmed, emulated.

The word `+0x19a` of the player block is the cursor: the slot of the building table the review reaches next. One run has a budget of 500 and starts at the
cursor. For each slot it passes it takes 1 off the budget. A slot is reviewed when its bit in the table's in-use bitmap is set, the building is not marked
as taken down (bit 5 of byte 5) and is no building site (bit 7 of byte 4, which the type word's site bit gives), and the owner bits of byte 4 name the player.
The handler of the building's type (the jump table at `0x46ac33`, below) then runs. After each slot the budget is tested: below 0 ends the run with the cursor
on the next slot. Otherwise the run goes on while the slot is not past the table's count, so the slot at the count (never a building) is passed too, and a
slot past the count sets the cursor to 0 and ends the run. A run therefore reviews from the cursor to the end of the table at most, and the next run starts
again at the top.

A handler that finds work for its building takes its price off the budget. A handler that finds none takes the building down through `0x46ba4b` (the
column and the row of the building's node into `Building_Remove`, `0x4617fd`) and sets the budget to -1 before it takes its price off, so the run ends at once
(the farm's handler sets no budget and the run goes on). The take-down is the one of a person's click, `Building_Remove`, with no check of the click.

## The handlers

**Status:** confirmed, emulated for the fisher, the woodcutter, the stonecutter, the four mines, the forester, the farm, the storehouse, and the boat builder.

Each search reads the spiral table's entries from 1 on round the building's node (the node itself is not read), so the entry count is the radius.
The Type column is the original's type number, the index of the jump table. The engine picks the handler by the building's stable type (woodcutter, stonecutter, fisher,
granite, coal, iron, and gold mine, forester, farm, storehouse) and reads no original code (INV-0014), so a content set that carries no original codes, the basic set, has
its buildings of those types reviewed as the History Edition's are. A type of the set with no handler here is not reviewed, as the original's types with a handler that returns at once.

| Type | Building | Entries | Price | Work found where |
|---|---|---|---|---|
| 1 | fisher | 64 | 10 | a node with a non-zero object byte (the water mark counts), the lake mark (bit 6 of the flag byte), and a non-zero byte 0 of record B (the lake detail) |
| 2 | woodcutter | 128 | 20 | the object code is a tree, 8 to 0x17 |
| 4 | stonecutter | 128 | 20 | the object code is a stone heap, 0x48 to 0x4f |
| 5, 6, 7, 8 | granite, coal, iron, gold mine | 32 | 5 | the top three bits of byte 0 of record B are the mine's deposit type: 0x80, 0x60, 0x40, 0x20 |
| 9 | forester | 128 | 20 | the node has no road, no lake mark, no object (the low 7 bits of the flag and object bytes are 0) and the terrain byte `0x55` |
| 12 | farm | none | none | see below |
| 10 | storehouse | see below | 10 | |

The types 0, 3, 11, and 13 to 24 (the castle, the boat builder, the guard hut, the watchtower, the large castle, the mills and smelters and
the rest) have a handler that returns at once: the review keeps their buildings and takes no price off the budget. The boat builder's
handler is the `RET` at `0x46aeb8` (recording `boatbuilder-kept`).
A deposit's byte is the node's link slot where the node holds a link, so the mine's and the fisher's tests read the link's low byte there. This is an oddity the
engine keeps.

**The farm** (`0x46b910`). The handler sums the player's six first stock words (`+0x39c` to `+0x3a6`, the census's stock of the goods 1 to 6) with a carry to
`0xffff`. Below 500 it judges nothing. Else the sum gives a number of farms the stock feeds: 8 below 600, 7 below 700, 6 below 800, 5 below 900, 4 below 1000,
3 below 1500, 2 below 2000, else 1. The farm is taken down where the player's count of finished farms (the word `+0x1a`, the type's count that `Building_Remove`
lowers at `0x461da0`) is above that number. The run goes on after the take-down and the count has fallen, so the handler takes farms down until the count no longer exceeds the
fed number: only the surplus goes. The recordings (`farm-surplus`, `farm-rich`, `farm-removal-continues`) show the farm the emulator's hook lowers the word for, as `Building_Remove` does, for a finished farm of the reviewed player only. The hook skips the routine itself. The recordings `fisher-water-triangle` (an object byte of the water mark alone, which counts as an object), `forester-lower-not-lowland`, and `forester-upper-not-lowland` (terrain bytes `0x50` and `0x05`, one nibble not lowland) pin the clauses of those two tests.

**The storehouse** (`Review_Storehouse`, `0x46b231`). **Status:** confirmed, emulated (`src/Application.Tests/Computer/computer-review-storehouse.txt`, the verb
`storereview`, with the flag search and the pick recorded and skipped). A storehouse whose worker is inside (bit 6 of byte 5) is handled. Any other returns
at once with no price. The handler sets the two switches of the storehouse's storage item and its flag ([The switches](storehouse.md#the-switches)) from what
the storehouse holds, in four steps:

1. **The post.** It searches the spiral entries 7 to 264 (258 entries, the 7th on) round the storehouse's node for the first node whose object is a building
   (the codes 2 to 4) whose link names a finished building of the player, of one of the military types (the guard hut, the watchtower, the large castle, the
   castle), with its occupied bit (bit 4 of byte 5, tested by `bt` at `0x46b349` whatever the type, the bit `ComputerOpponent.AttackableBuilding` tests at `0x47509c`) set. The engine keeps the bit as `Building.Occupied` for a guard hut, a watchtower, and a large castle and as `Building.AtWork` for a castle, and reads either. Nothing found ends the handler with no change: only the exit's price. The enemy distance of that
   building (bits 0 and 1 of its byte 5) picks a row of the table `0x46b681` (four words each):

   | Enemy distance | Goods emptied out from | Goods refused from | Settlers searched from | Settlers accepted below |
   |---|---|---|---|---|
   | 0 | 15000 | 10000 | 200 | 100 |
   | 1 | 4000 | 3000 | 200 | 100 |
   | 2 | 1000 | 600 | 200 | 100 |
   | 3 | 500 | 0 | 0 | 0 |

2. **The sum of the goods.** The words of the item's stock for the goods numbered 9 to 26 (the boat, the stone, the ores and metals, coal, gold, the nine tools,
   the sword, and the shield; the logs, the planks, and the food count for nothing) are added, each times a weight: 4 for the numbers 9 and 10, 8 for 11 to
   13, 16 for 16 to 24, 32 for 14, 25, and 26, and 64 for 15 (the routine doubles the first word it takes before it adds the others). A sum that leaves 16 bits is `0xffff`.
3. **The goods switch.** A sum below the refuse threshold accepts (the item's byte 1 bits 0 and 1 clear, bit 7 of the flag's `+0x44` set). From the refuse
   threshold to below the empty threshold it refuses (bit 0 set, bit 1 clear, the flag bit clear). From the empty threshold on the handler takes 100 off the
   budget and runs `Flag_StorageSearch` (`0x45d3ea`) from the storehouse's own flag: no other storage found accepts. Another storage found empties out (bits 0
   and 1 set, the flag bit clear), and where the switch is not already emptying it adds `0x2328` to the player's word `+0x1b2` first, but where that word is
   `0x2710` or more the switch refuses instead. A storehouse already emptying keeps emptying with no add (and goes on emptying at any value of the word).
4. **The settlers switch.** The same with the item's word `+0x40` (the settlers without a job) against the last two columns, the byte 1 bits 2 and 3 and bit 7
   of the flag's `+0x42`: below the accept threshold accepts, from there to below the search threshold refuses (bit 2), and from the search threshold on the
   handler takes 100 off the budget and runs `Storage_Pick` (`0x45d09b`) from its flag: no storage accepts, another storage empties out (bits 2 and 3) and adds
   `0xbb8` to `+0x1b2` where the switch was not emptying and the word is below `0x2710` (refuse at or above it). The row of enemy distance 3 searches from 0, so a
   storehouse there searches for any number of jobless settlers.

Each exit takes 10 off the budget. The searches find the storehouse's own flag first where it is marked: `Flag_StorageSearch` answers none at once for a marked
start flag, and `Storage_Pick` answers the flag itself. A storehouse that accepts therefore keeps accepting where it holds more than the empty threshold, and the
review can empty it out only after a lower sum has made it refuse. The review sets the bits only: it runs neither `0x4311e6` nor `0x4310bd`, the releases that the
panel's refusing and emptying buttons run.

## In the engine

`BuildingReview` (`src/Application/Computer/BuildingReview.cs`) is slot 3's task in `ComputerExecutor.Of`; `GameFactory` and the test bench build it with the game's sink.
It sends `CommandKind.RemoveBuilding` through `Game.Sink` with the cause `building-review`, so a take-down passes the person's raze rule and the history names the
task. A person's buildings are never reviewed (the owner check), and the sink refuses a player that is no computer player. The cursor is
`OpponentFields.ReviewCursor` and is in the digest of a computer player.
**Departures:** the farm count is derived from the table (finished, standing farms of the player) in place of the original's word, which the engine does not
hold. This is **inferred** from `Building_Remove` (`0x4617fd`), which keeps two counts by type: the sites at `+0x30 + 2 * type` (the branch of a building site, `0x4617fd` near its
`+0x30` decrement) and the finished buildings at `+0x2 + 2 * type` (its other branch, which for the farm, type 12, is `+0x1a`). The engine's sink marks a farm demolishing at once, so the count of
standing, finished farms falls with each take-down. No increment of `+0x1a` at the end of a construction is recovered. The storehouse's handler is `StorehouseReview` (`src/Application/Computer/StorehouseReview.cs`), which `BuildingReview` calls for a storage that is no castle (`BuildingEntry.IsStorage`, INV-0014); it sets the item's `GoodsSwitch` and `SettlersSwitch` and the flag's `AcceptsGoods` and `AcceptsSettlers`, and adds to `ComputerCountdowns.Second` (the word `+0x1b2`). The post is a military type by `OpponentNumbering.IsMilitary`, and the spiral table to entry 264 is `Spiral.ReviewOffsets`.
The handler of each type is picked by the stable type, so the review reads no original code (INV-0014 and its allow-list need no entry for it).
