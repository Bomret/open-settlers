# Computer build task

The build task of a computer player is the entry `0x469a7a`, slots 2, 6, 10, 11, and 14 of the executor's rotation
([Computer executor](computer-executor.md)). It weighs 25 needs, picks the largest, and places the goal's best site.

**Status:** the 25 need routines are **confirmed** against emulator recordings
(`src/Application.Tests/Computer/computer-needs.txt`, 352 vectors, `needs` verb of
`tools/GhidraDump/EmulateMapStart.java`). Confirmed too are these: the can-build check against `computer-canbuild.txt`
(100 vectors), the entry against `computer-entry.txt` (160 vectors, `entry` verb), and the placement against
`computer-placement.txt` (112 runs, `place` verb) with the calls into the game recorded and skipped. The follow-up of a
placed flag, `0x4655d4` ([Computer roads](computer-roads.md#the-follow-up-of-a-placed-flag)), runs for the two flags of
the water road mode. They are the flag goal's and the commit's site end (**stand-ins**, below).

## The needs

Goal k (1 to 25) owns the need word at `+0x3d0 + 2 * (k - 1)` of the player block. Goals 1 to 23 are building types. Goal 24 is
the geologist and goal 25 the flag. Each routine reads the player's per-type building and site counts (`+2 + 2t`, `+0x30 + 2t`),
the census arrays (ratios `+0x33c`, waiting `+0x366`, stock `+0x39c`), the goal timer `+0x400 + 2k`, and the goal's site list
(`+0x434 + 48 * goal`), and writes the word. All arithmetic is 16 bit with saturating steps.

| Goal | Routine | Goal | Routine | Goal | Routine |
|---|---|---|---|---|---|
| 25 | `0x470b74` | 7 | `0x471b35` | 15 | `0x47282a` |
| 24 | `0x4736a1` | 9 | `0x471dab` | 16 | `0x4728a5` |
| 1 | `0x470bee` | 10 | `0x471eaf` | 17 | `0x4729d0` |
| 2 | `0x47108c` | 11 | `0x4721b5` | 18 | `0x472b6f` |
| 3 | `0x471401` | 12 | `0x4722ea` | 19 | `0x472d0c` |
| 4 | `0x4714e2` | 13 | `0x472383` | 20 | `0x472f7c` |
| 5 | `0x471799` | 14 | `0x4724e1` | 21 | `0x473181` |
| 8 | `0x471c69` | 6 | `0x471a01` | 22, 23 | `0x4733ef`, `0x473504` |

Oddities the port keeps:

- The need words of goals 8 and 10 are the census's plank sum (`+0x3de`) and stone sum (`+0x3e2`): the build task zeroes them, the
  goals rewrite them, and the census adds to them.
- Goal 3 (`0x471401`) adds the smaller of the settlers without a job (`+0x390`) and the hammers in stock (`+0x3bc`) to
  the boat builders waiting (`+0x388`). It needs a boat builder while the sites of the type 3 (`+0x36`) are fewer than
  that sum. The boats in stock (`+0x3ac`) then pick a word. The word is 35000 with none, 20000 with one, from `0x1fff`
  down to `0x0bff` with two to seven, and 0 with eight or more. The goal writes that word to the boat-builder-planks
  distribution word `+0x14a`, and its need is the word scaled by the goal's timer. Where the condition on the sites
  fails, it writes neither.
- Goals 21 and 22 read `+0x1aa` (at least 8 and 0xa), a word the settings task `0x46d550` writes. Goal 11 is limited by the
  character word `+0x198`.
- `0x4740e4`, the list-top helper of goals 5 to 8, compares the first score of the list eight times and returns it with its low bit
  cleared. `0x47403d` averages the eight scores of a list (sum of the words at offsets 0, 6, ... 42, shifted right by 3).
- Where the list-sum words `+0x3e6` and `+0x3ea` are zero the task zeroes them instead of running goals 10 and 13.
- Need word 25 (`+0x400`) is not cleared per call and persists.

## The entry `0x469a7a`

1. `0x46d652` decides whether a build is possible. With the word `+0x36c` zero it needs `+0x3bc` and `+0x390` non-zero and
   `+0x390 + +0x366` at least 3, otherwise `+0x366 + +0x390` at least 2. The sum of the site words `+0x32` to `+0x5e` must not
   exceed the least of `((+0x16 + 3) << 2)`, `(+0x3aa >> 2) + 6`, and `(+0x3ae >> 1) + 8`.
2. Possible: the needs 1 to 23 are zeroed. Without byte `+0x163` bit 6 (not restricted) all needs run in the order goal 25, 24, 1,
   2, 3, 4, 5, 8, 6, 7, 9, 11, 12, 14, 15, then 10, 13, 16 to 23. Restricted, only goal 2 (bit 3 and `+0x166` clear), goal 17
   (bit 4 and `+0x168` clear), and goal 4 (bit 5 and `+0x16a` clear) run (the emergency state's flags).
3. The largest need among goals 1 to 25 (the first of equals) names the goal. It must be at least the threshold word `+0x1b8`. The goal's
   timer `+0x400 + 2 * goal` is halved and the placement runs.
4. Not possible: goal 25 runs, and where `+0x400` is non-zero the flag is placed; otherwise goal 24 runs and where `+0x3fe` is at
   least 10000 the geologist is sent; otherwise the survey `0x474da3` runs.

The engine rebuilds the words the entry reads from its own state each run (`ComputerBuildTask`): the counts of finished buildings (`+2 + 2t`) and sites
(`+0x30 + 2t`) from the building table by the goal of the building's type, the census words, the needs and timers, the goal lists 0 to 25, the emergency
state's flags and first sites (`+0x162` to `+0x16a`), the owned nodes (`+0x112`), the character word `+0x198`, `+0x1aa`, the threshold `+0x1b8`, and the
distribution words.

**The goals as types (INV-0014).** A goal's number is the type code the original's placement builds (`0x449a63`,
`0x46d832`). The engine names the type by its stable name (`BuildGoals`). Goal 1 is the fisher. Goal 2 is the
woodcutter. Goal 3 is the boat builder. Goal 4 is the stonecutter. Goals 5 to 8 are the granite, coal, iron, and gold
mine. Goal 9 is the forester. Goal 10 is the storehouse. Goal 11 is the guard hut. Goal 12 is the farm. Goal 13 is the
butcher. Goal 14 is the pig farm. Goal 15 is the mill. Goal 16 is the baker. Goal 17 is the sawmill. Goal 18 is the iron
smelter. Goal 19 is the toolmaker. Goal 20 is the weaponsmith. Goal 21 is the watchtower. Goal 22 is the large castle.
Goal 23 is the gold smelter. The rule reads no original code, so the basic set, which gives its entries none, plays the
same goals. A building type beyond these (a content set's own) is no goal and no count. A goal is available where its
type is an entry of the content catalog that a player's placement builds (`BuildingPlacement.PlaceableOf`). That
includes the storehouse (`BuildGoals.IsAvailable`). The computer player chooses goal 10 by its need and condition and
places the storehouse by the placement mode 3 like any other goal.

**The planks word's two writers.** Goal 3 (`0x471401`) and the settings task's distribution half (`0x473ebc`,
[Computer settings](computer-settings.md#the-distribution-half)) both write `+0x14a`. The rotation orders them
([Computer executor](computer-executor.md#the-rotation)): slot 0 runs the settings task and the slots 2, 6, 10, 11, and
14 run the build task. So the word holds what the later of the two turns wrote. The engine's rotation calls them in the
same slots. Each writer sends a command of the player, `SetSetting` with the exact word (`Command.Word`,
`DistributionSettings.TrySetWord`), where the word differs from the player's. So only the player's command path changes
a player's setting (INV-0020). Goal 3's words other than 0 are no multiple of a slider step, so the command carries the
exact word. A word of 35000 gives a boat builder's empty house the rank 136, above the 15 a storage's hand-out asks for
([The boat builder](boat-builder.md#the-request-for-the-worker)).

**Stand-in:** the word `-0x12` (read in goal 24's land gate, `owned / 128 + 3` against it) is not recovered and reads as 0. The gate then never holds, so the
geologist's need is never held back by it where the original's word, if above that count, would hold it back.

## The placement `0x46d832`

Goal numbers here are the entry's: 1 to 23 the building types, 24 the geologist, 25 the flag. The goal picks the list (the flag's list 0, the
geologist's list 25, a building's list by its code), a mode, and a site-class mask: the flag takes mode -1 and mask 2. The geologist, with the castle bit
(byte 2 bit 0) set, takes mode 0 and mask 4. Goals 5 to 8 take mode 2 and mask 4. Goals 10, 12 to 14, and 16 to 23 take mode 3 and mask 0x10. The others take
mode 2 and mask 0x18. Without the castle bit goal 24 takes mode 3 and mask 0x10, a castle; **the engine does not place a castle** and the entry's goal 24 does
nothing then.

The loop picks the list entry with the greatest score (the first of equals), clears its score, evaluates the node, and goes on where the evaluator's
state is at least 5 and the site class is in the mask. A military building (goals 11, 21, 22) is skipped where player byte 3 bit 0 is set. It runs the ring
searches for the node and the rescore `0x4709c6` (jump table `0x4709e4`, one entry per goal; the engine's goal conditions). A rescore of 0 ends the
placement.

The road words start as threshold 0, limit 0, result `0xffff`, refill `0xc`. The flag at (x + 1, y + 1) of a building holding roads in state 5, or a flag in
state 6, sets result 0, threshold `0x1e`, limit `0xc`.

- **Building:** the threshold `+0x1b8` rises by `0x3000 - 2 * min(owned nodes, 0xfff)`, saturating at `0xffff` (`0x46def0`, `0x46df00`). The building is placed
  at (x, y), its flag at (x + 1, y + 1). Where `0x4655d4` hits, the road words become threshold `0x46`, limit `0xc`, result 0. The road search runs from
  the flag in mode 0. Where its result (`+0x19e`) is `0x8000` or more (the search built no road) the building is removed (`0x4617fd`).
- **Geologist:** the flag at (x + 1, y + 1) is placed where the node's state is at least 6. Where `0x4655d4` hits the road words become threshold `0x32`,
  limit 8, result 0. The search runs with refill 8 (or limit 8 where the limit is set), and a result of `0x8000` or more takes the flag down again
  (`0x462153`). The geologist is sent to the flag's node (`0x42bdab`).
- **Flag:** the flag is placed. A rescore under `0x9470` (the 0x88b8 flag score: no road near, water nodes around, and a boat or a waiting
  boatman) calls `0x4655d4` and sets byte 3 bit 4 (the water road mode of the road search), otherwise the search takes mode 6. The result starts
  at `0xffff`. No take-down follows in this branch, so the flag stays where the search builds no road.

The engine sends each placement as the computer player's command through the command sink (cause `build task`, ADR 0024): place building (`0x449a63`),
place flag (`0x4422c5`), take in roads (`0x4655d4`), send geologist, remove flag, and remove building. Its road search is `ComputerRoads.Run` (`0x46e00b`), which sends a flag where the
road ends at a new one. It then sends the take-in of roads where the plan asks for it, and then the road.

**Stand-ins and departures:**

- The follow-up `0x4655d4` of a building's and a geologist's flag is not run. The engine reports no hit: its flag and building
  placement split a road under the node themselves. **Outcome:** a road that passes around such a flag stays where it
  is. Where the original's follow-up hits, the road words become result 0. A road search that then fails leaves the
  building standing. The engine's "no hit" leaves result `0xffff` in node state 7 (and the starting words of the
  building's state), so a failed search takes the building down.
- A goal 24 with no castle placed takes the castle's mode in the original. The engine places no castle and does nothing.
- **Refused commands (INV-0020). Departure.** The sink refuses what the rules refuse, and the engine ends the placement there. The original does not:
  its caller tests no result of the building call or of the flag call. The raise of `+0x1b8` (`0x46def0`, `0x46df00`) runs before the call of
  `Building_Place` (`0x449a63`, at `0x46df0a`). The next instruction after the call (`0x46df0f`) goes on to the node
  masks and the follow-up `0x4655d4` with no test of the call. The flag goal's call of `Flag_Place` (`0x4422c5`, at
  `0x46db15`) is followed by the comparison with `0x9470` (`0x46db2a`) and the road search, again with no test (the
  flags of the call are saved and restored around the score word at `0x46daff` to `0x46db29`). The callees do refuse
  inside: `Building_Place` tests the result of its own helper `0x45da8f` (`Table18_Allocate`, the building table's
  allocator) at `0x449a9d`. So a full building table makes the call fail in a game the original plays. The original
  keeps the `+0x1b8` raise over a failed call and runs the follow-up and the road search over the site. The engine keeps
  the raise too. It departs only by skipping what would run over a node with nothing on it. A refused building site gets
  no follow-up and no road search. A refused flag (a flag goal, or a geologist's flag) gets no road search and sends no
  geologist. The road rules judge a road before the flag at its far end goes out (`GameFactory.BuildRoad`), so a refused
  road places neither.
- The decay lowers `+0x1b8` and the end of executor state 1 resets it (`computer-executor.md`).

## The writer of player byte 3 bit 0

The writer is the evaluator `0x44b6e6`, at `0x44bf01`, where the judgment reaches plain land all round the node: bit 0 is set where a node of the second ring
holds a building of type 11, 21, 22, or 24 and cleared otherwise (`computer-survey.md`, "The evaluator"). No instruction of the build task
(`0x469000` to `0x475000`) writes it. The placement reads it after its own evaluator call, and the recorded placements (`computer-placement.txt`) list
byte 3 at each call of the game: the engine's evaluator reproduces every value. A search of the decompiled routines in `re-local/dump` for a store to byte 3
of the block finds only stores that name the block through the register file, which the dump cannot tell from stores to other structures, so it proves no
absence. The check that backs the claim is the recordings.
