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
of the building's status are clear. The request names the hammer (good 17) and no second tool, and goes through `0x42be63`
([Construction](construction.md)): a waiting boat builder of a storage, else a settler without a job and a hammer. A failed request sets
status bit 2, which the retry scan clears, and the building then asks again.

The handler then gives the flag's first request word its rank: the high byte of the player word at `+0x14a`, shifted right by the sum of
the two nibbles of the building's fill byte 8, and 0 where that sum is 8 or more or bit 1 of the player byte `+0x163` is set (the
emergency program, the branch at `0x42e4a4`). It does so while the worker is inside, and on the turn of a request that failed or that made
its worker ([Construction](construction.md#what-a-request-leaves)).

## The worker's start

The start routine of job 17 at `0x43d475` (entry `0x11` of the table `0x43ca54`) runs where the worker's step through the door ends:

- With byte 11 of the settler `0xfe` he goes into the storage, as every job's start does (`0x43cd06`).
- Else the node's settler word is cleared, so the door's node is free.
- Where byte 11 is not 0, the flag's request words lose their classes and the first word its rank, and the first word asks for planks.
- The settler takes the state `0x29` with byte 11 at 0, and waits in the house.

He arrives home by the generic branch of the free walk (`0x4385ab`, entry 17 of the table `0x437dfb`).

## Drawing

The figure handler of job 17 at `0x440151` (stub 17 of `0x43f744`) adds `0x4e00` to the figure byte below `0x80`, `0x5000` in state 5 with
byte 15 `0xd`, and `0x4e80` from `0x80`. The frames `0x84` and `0x85` request the sound `0x24`. The site and the house are drawn as every
building's are ([Construction](construction.md)).

## In the engine

- The type is `BuildingType.BoatBuilder` and the job `BoatBuilder`, entries of the content catalog of both sets.
  `BuildingTables` and `ProgramTablesImporter` (`src/Import.HistoryEdition/`) read the type from the program, and `BoatBuilderTables` the
  figure adds. The basic set gives its own values (`content/basic/rules/buildings.jsonc`).
- `BoatBuilderRules.Start` (`src/Application/Jobs/`) ports the start routine. The worker waits in the activity `MakesBoats`.
- A layout stands a finished boat builder with its worker, taken from the castle as a request takes him ([Layouts](layouts.md)).
- The tests replay the original's runs: `src/Adapters.Tests/Buildings/construction-boat-builder.txt`, the `boat-builder` scenarios of
  `src/Adapters.Tests/Storage/settler-searches.txt`, and the draws in `src/Import.HistoryEdition.Tests/`.
- **Not ported:** the rank of the flag's request for planks, which stays 0, so the player's `boat-builder-planks` setting has no reader;
  the worker's work on a boat; and the sound.
- The computer player's goal 3 names no building type ([Computer build task](computer-build.md)). `OpponentNumbering` gives the type the
  number 3, so the census, the ring searches, and the survey count it ([Computer survey](computer-survey.md)). The build task's counts of
  finished buildings and sites leave it out.
