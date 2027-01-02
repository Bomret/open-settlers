# Item tables

The game state block holds four tables of fixed-size records ("items"). Each table has a base pointer, a
slot bitmap with one bit per slot, and a high-water mark. The program does not keep a list of free
slots: an allocator scans the bitmap for the first clear bit.

## The four tables

**Status:** confirmed for the sizes, the bitmaps, and the allocator pairs. The roles are in the next
section.

| Table | Item size | Base, bitmap (state `+`) | High-water mark | Allocate, free |
| --- | --- | --- | --- | --- |
| `Table70` | 70 bytes | `+0x98`, `+0xa4` | `+0x25e` | `0x45d7ad`, `0x45d974` |
| `Table18` | 18 bytes | `+0x9c`, `+0xa8` | `+0x260` | `0x45da8f`, `0x45dc0d` |
| `Table16` | 16 bytes | `+0xa0`, `+0xac` | `+0x262` | `0x45e121`, `0x45e273` |
| `Table120` | 120 bytes | `+0xf0`, `+0xf4` | `+0x266` (in use), `+0x264` (a slot limit) | `0x45dd1c`, `0x45e012` |

The allocator of `Table120` (`0x45dd1c`) refuses a slot at or past the word at `+0x264`, the slot limit, and raises the word at
`+0x266`, the count of slots in use, when the new slot is at it. `Table120_Free` (`0x45e012`) lowers `+0x266` the same way. So `+0x264`
is the table's size and `+0x266` its high-water mark. The engine's storage table has no limit
([The slot limits](#the-slot-limits)).

The allocator of `Table70` stops at the slot limit at `+0x258`. Each allocator takes the first free
slot, sets its bit, clears the item to zero, and raises the high-water mark when the new slot is at it.
Each release routine clears the bit of the slot and lowers the high-water mark past the free slots at
its end. The sizes are the item strides in the allocators.

The program index lists the fields ([Program index](program-index.md#structures-and-data)); the save
code writes `Table70` and `Table18` as their own records and turns their links into offsets and back
(`Table_ToOffsets70`, `Table_ToPointers70`, `Table_ToOffsets18`, `Table_ToPointers18`).

## The slot limits

**Status:** confirmed. **Emulated** for `Table70`.

`0x41dbea` computes the slot limits once, at the start of the program. They depend on the memory class of the game buffer alone.
They are the same for every map size. Each limit is the number of whole slots that fit into the memory of the table. A slot takes the bytes
of its item and one bit of the bitmap. The division works on eight slots at a time. For `Table70` the
steps are these:

- The table has 8980 bytes at the memory class 1, and twice as many for each further class. `Game_Entry` (`0x41da10`) lays the tables out with
  these sizes.
- The limit is eight times these bytes, less 4, divided by 561. That is eight items of 70 bytes and one byte of the bitmap.
- The quotient goes to the word `+0x258`.

The memory class is 8 in the History Edition ([Map form](map-form.md#map-sizes)), so the limit of the flag table is **16391 slots**. The same code
writes the limits of `Table18` (`+0x25a`), `Table16` (`+0x25c`), and `Table120` (`+0x264`) from their own sizes.

`MapGen_InitParams` (`0x421530`) gives the first slot to a dummy at the start of a game. So the players together can place **16390 flags**, the
castles' flags and the buildings' flags included. The allocator (`0x45d7ad`) takes the slot 16390 as the last one. Then it reports a full table and
changes nothing. The effect on each placement is in [Flags](flags.md#the-limit).

**Emulated:** the harness verb `flaglimit:4194304:SLOTS` runs `Game_Entry` on a buffer of 4 MB, the size that `Platform_RunGame` hands over. It
then runs the allocator at the limit, and then the flag pass. `FlagLimitTests` compares its recording
(`src/Application.Tests/Transport/flag-limit.txt`) with the engine.

## Roles

**Status:** inferred, from the sizes and from what the per-phase routines read.

- `Table70` holds the flags: its items hold links to other `Table70` items (the save code turns six of
  them into offsets), so it is the graph that roads join.
- `Table18` holds the buildings: each item keeps a countdown of clock units that its routine reduces by
  the units since the item's last turn.
- `Table16` holds the settlers: the routine dispatches each item on its state byte ([Settlers](settlers.md#the-items)).
- `Table120` holds the storage inventories. No routine of the tick walks it.

The per-field layout of the items is not settled; the milestone scope file keeps those leads.

## How a pass walks a table

**Status:** confirmed.

During phases 0 to 31 of a phase cycle ([Timing](timing.md#rules-that-count-passes)), each pass calls
`0x46414d` for `Table70`, `0x42cb2d` for `Table18`, and `0x42f3d9` for `Table16`. Each routine reads the
current phase and works a slice of its table:

- `Table70` and `Table18`: 32 slots from slot `phase * 32`, then 32 slots from every 1024th slot after that one. So the phase of a
  slot is the slot divided by 32, modulo 32, and every slot up to the limit gets its turn. A flag in slot 1024 is served in phase 0, in the same
  pass as the flag in slot 0 and after it. A routine stops at the high-water mark of
  its table, so slots past it get no turn. A slot with a clear bit is skipped. **Emulated** for `Table70`, by the verb `flaglimit:`.
- `Table16`: the phase modulo 16 picks the first slot of the slice, which then takes every 16th slot up to the
  high-water mark; each set slot is dispatched on its state byte through `0x42fc81`. **Emulated:** a settler's
  turns lie 16 passes apart within a cycle (`worker-walks.txt`). The gap to the next cycle is 17 passes in a
  game with 33 phases and 17 to 33 passes in a game with 49 ([Settlers](settlers.md#the-pass)).

Phases 32 and above call none of these routines. A `Table70` or `Table18` slot therefore gets one turn per phase
cycle, a `Table16` slot two, and a cycle is 33 or 49 passes long.

## In the engine

`OpenSettlers.Application.Game` runs the tick (ADR 0005). It holds the flags, roads, buildings, and settlers
as lists whose index is the slot, and the storage items as the storage table (`StorageTable`, ADR 0027): one table for the
castles and the storehouses of every player, in which a new item takes the first free slot and a freed slot is used again, as the
allocator does. The table holds no slot limit yet. An item holds its player, its goods, its list of waiting settlers, and its counts of
settlers leaving and without a job, and the slots of its building and flag; the flag items' other fields are not held. A settler
that waits in a storage names the item in its activity (byte 14 of the settler's item, the item's slot). The player's castle bit and
the castle's node are state of the player (`PlayerBlocks`), apart from the castle's item. The pass walks the building and settler lists as the phase says
([Settlers](settlers.md#the-pass)), and `CarrierBehavior.FlagPass` walks the flag table.

`FlagTable` (`src/Domain/Transport/FlagTable.cs`) holds 16390 flags (`FlagTable.Capacity`). **Departure:** it has no dummy. So its slot n is the
program's slot n + 1, and its count is one less than the program's `+0x25e`. The flag pass groups the engine's own slots. So the flag in the
program's slot 32, 64, and so on gets its turn one phase earlier than in the program.
