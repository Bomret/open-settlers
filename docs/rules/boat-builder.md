# The boat builder

**Status:** confirmed, except where a section says otherwise. The names "boat builder" and "makes boats" are **inferred** from the manual
(PDF page 56).

The boat builder is the building type 3 and its worker is the job 17.

## The building

The type's entries of the program's tables:

| Fact | Value | Table |
| --- | --- | --- |
| Size | small, so no digger levels its site | `0x42d307` |
| Needs | 3 planks, no stone | `0x449f18` |
| Order of materials | planks only | `0x43f0ba` |
| Door speed | 15 standing, 1 while built | `0x43c92b` |
| Blow steps | `0x1000`, then `0x800` once the progress word's top bit is set | `0x43f0fa` |
| Site object | 186 | `0x44fcfe` |
| Finished object | 174 | `0x44fd16` |
| Weight for the computer player | 2 | `0x41e615` |

No rule about water limits its site: a node takes it where it takes any small building.

## The request for the worker

`Building_HandleBoatBuilder` at `0x42e429` (entry 3 of the handler table `0x42cd1d`) asks for a settler of job 17 while bits 2, 6, and 7
of the building's status are clear. The request names the hammer (good 17) and no second tool. It goes through
`0x42be63` ([Construction](construction.md)): a waiting boat builder of a storage, else a settler without a job and a
hammer. A failed request sets status bit 2, which the retry scan clears, and the building then asks again.

The handler then gives the flag's first request word its rank. The rank is the high byte of the player word at `+0x14a`.
It is shifted right by the sum of the two nibbles of the building's fill byte 8. The rank is 0 where that sum is 8 or
more. It is also 0 where bit 1 of the player byte `+0x163` is set (the emergency program, the branch at `0x42e4a4`). It
does so while the worker is inside, and on the turn of a request that failed or that made its worker
([Construction](construction.md#what-a-request-leaves)).

The low nibble of byte 8 counts the planks on their way and the high nibble the planks on site. The word starts at `0x0ccb`
([Distribution settings](distribution.md#the-words)), so the rank of an empty house starts at 12. A storage's hand-out serves only a rank
above 15 ([Materials](construction-materials.md)), so at the original's start values no storage sends a boat builder a plank. The basic set's word starts at 13100, a rank of 51,
so its storages send one at once. A plank with no
destination that travels the roads can still reach him, and the player can raise the setting.

## The work

State `0x29` (`0x432c01`, entry `0x29` of the table `0x42fca1`) runs the work. Byte 11 of the settler counts its stroke, 0 while he waits.

- **Waiting.** With no plank on site (the high nibble of the building's byte 8) he does nothing. With one he takes it
  and sets the building's byte 9, the progress of the boat, to 0 and byte 11 to 1. He writes his slot into the node's
  settler word and starts the frame `0x92` with the timer at `0x9f`.
- **Working.** The time since his stamp comes off the timer. Where it runs out, byte 11 rises by one. While byte 11 is
  below 9 the progress rises by one, and he shows the frame `0x91`. Then `0x580` is added to the timer. This repeats
  until the timer is no longer behind. So one plank makes seven steps of progress.
- **The boat leaves.** At byte 11 of 9 he looks at the node of the house's flag. With a settler on it, byte 11 goes back
  to 8 and the timer to 0. So he tries again on a later turn, and the boat stays at its last step. With the node free
  the progress goes to 0, and the node's settler word is cleared. He then steps out (`0x43e1d0`) with the good 9, the
  boat, and no destination. He lays it on the flag and goes back in, and the roads take it to a storage as they take a
  tool. A full flag makes him wait at the door as any worker does.

No progress is kept from one plank to the next. The work counts no boat for the player. Taking the house down clears byte 9 with the other
fill bytes ([Removal](removal.md#taking-a-building-down)).

## The worker's start

The start routine of job 17 at `0x43d475` (entry `0x11` of the table `0x43ca54`) runs where the worker's step through the door ends:

- With byte 11 of the settler `0xfe` he goes into the storage, as every job's start does (`0x43cd06`).
- Else the node's settler word is cleared, so the door's node is free.
- Where byte 11 is not 0, the flag's request words lose their classes and the first word its rank. The first word then
  asks for planks.
- The settler takes the state `0x29` with byte 11 at 0, and waits in the house.

He arrives home by the generic branch of the free walk (`0x4385ab`, entry 17 of the table `0x437dfb`).

## Drawing

The draw of the finished house (`0x44e64b`) draws the object 174. Where byte 9 is not 0 it then draws the sprite of the
good 174 plus byte 9, so the entries 495 to 501. It draws the sprite 6 pixels right of the house's column and 13 below
its row. That is 10 pixels left of and 5 below where the house itself is drawn. The boat depends on byte 9 alone.

The figure handler of job 17 at `0x440151` (stub 17 of `0x43f744`) adds `0x4e00` to the figure byte below `0x80` and
`0x4e80` from `0x80`. In state 5 with byte 15 `0xd` it adds `0x5000`. The frames `0x84` and `0x85` request the sound
`0x24`. The site and the house are drawn as every building's are ([Construction](construction.md)).

## In the engine

- The type is `BuildingType.BoatBuilder` and the job `BoatBuilder`, entries of the content catalog of both sets.
  `BuildingTables` and `ProgramTablesImporter` (`src/Import.HistoryEdition/`) read the type from the program, and `BoatBuilderTables` the
  figure adds. The basic set gives its own values (`content/basic/rules/buildings.jsonc`).
- `BoatBuilderRules` (`src/Application/Jobs/`) ports the start routine, the handler's rank, and state `0x29`. The worker's activity is
  `MakesBoats`, and the progress is `Building.BoatProgress`, which the exporter writes as byte 9 and the digest holds.
- The map view draws the boat as its own term (`BoatDraw`) from the progress. The History Edition source draws the program's sprite, and a
  set in the content format grows its boat's good image ([Content format](../content-format.md)).
- A layout stands a finished boat builder with its worker, taken from the castle as a request takes him ([Layouts](layouts.md)).
- The tests replay the original's runs: `src/Adapters.Tests/Jobs/boat-builder-walks.txt` (the work, the rank, the flag, and the
  storages), `src/Application.Tests/Jobs/boat-builder-emergency.txt` (the rank under the plank shortage),
  `src/Adapters.Tests/Buildings/boat-builder-removals.txt`, `src/Adapters.Tests/Buildings/construction-boat-builder.txt`, the
  `boat-builder` scenarios of `src/Adapters.Tests/Storage/settler-searches.txt`, and the draws in `src/Import.HistoryEdition.Tests/`
  (`boat-draws.txt` for the boat). `play/boat-builder-boat.play` shows the work on both sets.
- **Not ported:** the sound.
- The computer player builds the type as its goal 3 ([Computer build task](computer-build.md)). Goal 3 and the settings task write the
  planks' word by the boats in stock ([the values and the condition](computer-build.md#the-needs)). The census, the ring searches, and the survey count the type
  by its number 3 (`OpponentNumbering`, [Computer survey](computer-survey.md)). The building review keeps it: the handler of the type 3 returns
  at once ([Computer building review](computer-building-review.md#the-handlers)). `play/computer-boat-builder.play` shows the computer
  player's boat builder on both sets.
