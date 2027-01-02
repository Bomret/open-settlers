# Computer executor

This note records the computer opponent's executor (`Ai_ExecutorEntry`, `0x46986d`): the state machine that gives the survey and the opponent
tasks their turns, the siting of the castle, the rotation of the tasks, the census and the site-list pruning tasks, the threshold decay of the goal timers, and the command
sink the engine gives the tasks. Evidence: the program index rows of `0x46986d`, `0x474bb8`, `0x474bf4`, `0x474265`, `0x46bab8`, `0x46bb9a`,
`0x46bd68`, `0x46c19c`, `0x46997a`, `0x46c262`, `0x47378a`, `0x46cf43`, `0x42a74a`, and `0x42a7ac`, and the emulator verbs `executor`, `cycle`, `seeded`, `census`, `decay`, and `prune`
(`tools/GhidraDump/README.md`). The recordings are `src/Application.Tests/Computer/computer-executor.txt`, `computer-census.txt`, `computer-decay.txt`, and
`computer-prune.txt`, and `src/Adapters.Tests/Computer/seeded-castles.txt`.

## The executor

**Status:** confirmed.

The executor turn is one call of the entry for a computer player. The draw that grants it is in [the phases](computer-player.md#the-phases-of-the-computer-players).
The word `+0x1b4` is the state and the word `+0x1b6` the count.

| State | The turn |
|---|---|
| 0 | Sites the castle (`Ai_SiteCastle`, `0x474bf4`, [The castle's siting](#the-castles-siting)). The routine that places the castle sets state 1 and the count 24 (`0x474d7e` to `0x474d9d`). |
| 1 | Runs the survey (`0x474da3`), then takes 1 off the count. At 0 the state becomes 2 and the count `0xffff`. |
| 2 | Adds 1 to the count. A count whose low three bits are not 0 runs the survey; otherwise the turn calls the task of the slot `(count >> 3) & 15` of the rotation. |
| 3 | Does nothing. |

The count word wraps at 16 bits. The task of a turn runs in place of the survey on one turn of eight.

**Engine rule:** a game without a computer player never runs the executor.

The executor calls the survey by itself, so its surveys run at every count of the flag table. The limit of the flag table's count stops the surveys of the
phases 0 to 31 alone ([Computer survey](computer-survey.md#the-survey)). The count reaches it when 49 slots are in use up to the last flag. **Emulated:** the
recordings
`cycle-48-standing-flags` and `cycle-49-standing-flags`. With 49 the phases 0 to 31 draw nothing, and the turns of the executor survey and draw as they do
with 48.

## The castle's siting

**Status:** confirmed. **Emulated:** `seeded-castles.txt` records seeded free games with computer players, on the sizes 1 to 3 and with each of the
characters 1 to 10. Each castle stands in the same pass and on the same node as in the engine. The generator words, the flag count, and the executor
state also match after every recorded pass.

`Ai_SiteCastle` (`0x474bf4`) is the turn of a computer player in state 0:

1. It runs the survey. A player without a castle surveys the nodes nobody owns, and the survey keeps the castle sites it finds in the goal list 24
   (`+0x8b4`).
2. It reads the whole units of the game clock (`+0x204`) and decides whether it places the castle in this turn:

   | Clock | Places the castle | Evidence |
   |---|---|---|
   | below 2000 | never | `0x474c06` |
   | 2000 to 5999 | in 1 of 64 turns, by one draw | `0x474c1d` to `0x474c29` |
   | 6000 to 8999 | in 1 of 32 turns, by one draw | `0x474c31` to `0x474c3d` |
   | 9000 to 9999 | in 1 of 16 turns, by one draw | `0x474c45` to `0x474c4a` |
   | from 10000 | in every turn, with no draw | `0x474c11` |

   The clock word wraps at 16 bits, after 8192 passes of the original's normal step. A player that has no castle by then waits again in the same way.
3. It takes the entry of the goal list 24 with the greatest score, the first of equal ones (`0x474c5c` to `0x474ca1`), and clears the entry's score.
4. It judges the node again with the build-site evaluator (`0x44b6e6`). Where the site is no castle site any more, it goes back to step 3 and takes the next
   entry in the same turn (`0x474cf9`).
5. It runs the ring searches (`0x478f2b`) and the score of goal 24 (`0x47895d`) for the node again, and places the castle there with `Castle_Place`
   (`0x442704`).

**No site, or a taken site.** Where the list holds no entry, the turn ends and the player has no castle (`0x474caa`). It stays in state 0, surveys on, and
tries again in its later turns without an end. A site whose land another player took in the meantime fails step 4, and the player takes its next best
site or ends the turn. In both cases the game runs on, and a player that never finds a site never builds.

**Oddity:** after step 5 the original compares the new score with the list's word that step 3 cleared. Where the new score is lower, it would take
another site (`0x474d51` to `0x474d7c`). A score is never below 0, so it never does.

**In the engine:** `CastleSiting` runs the turn, and `ComputerExecutor` calls it in the state `ComputerExecutor.Siting`. It places the castle through the
[command sink](#the-command-sink) with `PlaceCastle`, the command of a person's castle, and the cause "castle siting". `SeededCastlesTests` replays the
recordings. On a layout the castle entry names the computer player, so its castle stands at the start and state 0 never runs.

## The rotation

**Status:** confirmed.

The table at `0x46997a` holds 16 slots of 8 bytes. A slot names the entry the turn calls:

| Slots | Entry | Task |
|---|---|---|
| 1, 5, 9, 13 | `0x474265` | the census, below |
| 8 | `0x46bab8` | the site-list pruning, below |
| 0 | `0x47378a` | the settings task, which calls `0x46cf43` and then `0x473795` ([Computer settings](computer-settings.md)) |
| 2, 6, 10, 11, 14 | `0x469a7a` | the build task, [Computer build task](computer-build.md) |
| 3 | `0x46aaca` | the building review, ported ([Computer building review](computer-building-review.md)) |
| 4, 12 | `0x46c262` | the attack task, ported ([Computer attack](computer-attack.md)) |
| 7, 15 | `0x469db4` | the roads-and-flags task ([Computer flag roads](computer-flag-roads.md)) |

The engine builds the rotation in `ComputerExecutor.Of`. Each slot holds an `OpponentTask` (a name and one entry `Run(player)`). The entries not
ported are `OpponentTask.Unported(name)`, named by their address, and do nothing. A slice that ports one adds it to the tasks of `Of` under that name.

### The surge

**Status:** confirmed.

The write of the settler countdowns at `0x46d0b6` lies in `0x46cf43`, not in the attack task `0x46c262` (which ends at its `RET` at `0x46cf30`). `0x46cf43`
is the first call of the settings task `0x47378a` (slot 0). Where the countdowns `+0x1b0` and `+0x170` are both 0 and two sums of the player's words
compare below their limits (`0x46d0a0`, `0x46d0a8`), it sets bit 2 and bit 4 of byte 2, `+0x170` to `0x4b0`, and `+0x1b0` to `0x3a98`. The settings task
writes `ComputerCountdowns.Surge`, `.First`, `.SurgeRuns`, and `.SurgeEarly` there. The countdowns are in the digest of a computer player, so the write
needs no further hook. Before the check, `0x46cf43` sets or clears the strong attackers by a comparison with `+0x196` (a character word). The sums,
the recruiting, and the rest of the routine are in [Computer settings](computer-settings.md#the-military-half).

## The census

**Status:** confirmed. The task `0x474265` writes only the opponent's own statistics.

It counts the player's buildings into two arrays of 25 words in the game's scratch buffer (a count `A` and a weight `B` per category), sets the
ratio words `+0x33c` to `+0x365` (21 words), the waiting-settler words `+0x366` (27 words), and the stock words `+0x39c` (26 words).

- **Buildings.** For each building of the player the building's type picks the categories it adds to (the engine picks them by the number the original gives
  the stable type, `OpponentNumbering`, so a catalog with no original codes, as the basic set's, counts the same; a type the original lacks counts nowhere), and the bytes 8 and 9 of the item supply the
  counts. A count is the low nibble plus twice the high nibble of the byte, a weight is 16 except for the types 11 and 21 and 22, which weigh 4, 8,
  and 16 on the byte 9. A building site adds to the categories 19 and 20 the counts of its two fill bytes against twice the planks and stones the site
  needs. The ratio of a category is `0xffff` where the count equals the weight, else the count shifted left by 16 over the weight.
  **Oddity:** the original divides in 16 bits, which faults where the count exceeds the weight or the weight is 0 with a count above 0. The engine stores
  `0xffff` there (**stand-in**). A table with no building skips the walk and keeps the ratio words.
- **Waiting settlers.** Each settler of the player waiting in a storage (state 1) adds 1 to the word of its job number.
- **Stock.** The words of every storage item of the player, the castle's and the storehouses', add into `+0x39c`, entry `e` being the good with the number `e + 1` (the engine finds the good by its stable name, `OpponentNumbering`), a sum saturating at `0xffff`.
  **Oddity:** the planks and stones set aside by the castle's placement (the bytes `+0x164` and `+0x165`) add each run into the words `+0x3de` and `+0x3e2`,
  past the cleared array, with no saturation. The engine holds them as `PlankSum` and `StoneSum`.

## The pruning task

**Status:** confirmed. The task `0x46bab8` writes only the opponent's own site lists.

The player block holds seven lists of entries of 6 bytes: a mark (0 is empty), an X, and a Y. The task clears the mark of an entry that no longer
suits. A node is the player's where the owner bits of its byte 1 equal the player's code (4 plus the player).

| List | Entries | Rule |
|---|---|---|
| `+0x464`, `+0x644`, `+0x704` | 72, 8, 8 | `0x46bb9a` keeps an entry whose node is the player's and whose object classes are below 2 on the node, below 3 east, south-east, and south, and below 4 west, north-west, and north. |
| `+0x614`, `+0x674`, `+0x734` | 8, 24, 64 | `0x46bd68` keeps an entry whose node is the player's, whose node and six neighbors are below class 2, and whose second ring of 12 nodes is below class 4. |
| `+0x914` | 72 | `0x46c19c` keeps an entry on another player's land (owner code 4 or more) whose node holds an object of class 4 or more. |

The map wraps at its edges. The classes are the object class byte of the rule tables.

## The threshold decay

**Status:** confirmed for the goal timers, the fall of the word `+0x1b8`, and its refill from `+0x112` and `+0x116` (`src/Application.Tests/Computer/computer-decay.txt`, `decay-*` and `decay-refill-*`).

At phase 32 while the clock runs, after the settler caps and before the warnings, `0x42a74a` copies the clock units elapsed since its last call
(`+0x288`, the passes times 8) into `+0x28a`, resets them, and calls `0x42a7ac` for each player block. For a block with bits 7 and 6 of byte 2 set (a
computer player, INV-0019) the routine raises the 25 words `+0x402` to `+0x432` by a share of the elapsed units `c`, each saturating at `0xffff`.
The player setup `0x42055e` starts every one of them at `0xffff`, so no goal waits for its timer at the start of a game. **Emulated:**
`size1-characters-7-2-4-statistics` of `seeded-castles.txt` holds the flags, the executors, and the statistics of a game with three computer players
over 3000 passes. The engine's game is the same (`SeededCastlesTests`).

| Timer | Share |
|---|---|
| 0, 3, 9, 18 | `c >> 3` |
| 1, 8, 11 to 17, 19 to 22, 24 | `c >> 2` |
| 2 | `c >> 4` |
| 4 to 7 | `c >> 1` |
| 10, 23 | `c * 2` |

The routine also takes the elapsed units off `+0x1b8` (floor 0) and refills it from the owned nodes `+0x112` and the weight counter `+0x116`
(`0x42a801` to `0x42a860`). Where `+0x116` is not 0 it divides the owned nodes times 128 (as 32 bits, the high bits lost) by the low word of
`+0x116` with a 16-bit division. A quotient below `0x400` lifts `+0x1b8` to the quotient's complement in ten bits (xor `0x3ff`) times 64, where that
is not lower than the word. A quotient of `0x400` or more changes nothing. So a player that owns few nodes for its weight gets a high threshold.
The recordings `decay-refill-0` to `decay-refill-3` pin the rule (quotients of 0, `0x1b9`, `0x200`, `0x3ff`, `0x400`, and `0x80`, a threshold above
and below the refill, a block that is no computer player, and a counter whose low word is the divisor).

**Departure:** the 16-bit division faults in the original where the quotient does not fit 16 bits or the low word of `+0x116` is 0 (a player with
512 owned nodes for each unit of its weight, or a counter that is a multiple of `0x10000`). The engine skips the refill in those cases
(`GoalTimers.Decay`). The engine holds `+0x1b8` (`OpponentFields.BuildThreshold`), takes the owned nodes from `Territory`, and holds `+0x116` as
`PlayerBlocks.Weight`. A game without a computer player changes nothing.

## The weight counter

**Status:** confirmed by reading (the addresses below) and by the emulator for the use in the decay.

The dword `+0x116` of every player block is a counter of the weight of the player's buildings. The player setup `0x42055e` sets it to 0 (the mission
start `0x41eeeb` sets a second party's to `0x1d`). The table at `0x41e615` holds a weight for each of the 25 building types (the type byte's bits 2 to 6;
for example a woodcutter's hut 2, a guard hut 3, a toolmaker 9, a large castle 15, a castle 20). The counter moves in these places:

- The castle's placement adds 20 (`0x442704`, the castle's own entry in the table).
- The end of a construction adds the type's weight (`0x43ef20`, the add at `0x43f059`).
- A take-down of a finished building takes the type's weight off (`Building_Remove`, `0x4617fd`). A site, which carries the construction mark, takes none off.
- A capture takes the building's weight off the old owner and adds it to the conqueror (`0x430611`, `0x430658`).
- `Player_MakeSettlers` (`0x428a75`) sets the counter back to 0, as it does the owned nodes `+0x112` and the strength `+0x11a`, when it has reached
  `0xffff0000` (a take-down of a building the counter never counted wraps it below 0).

The decay above reads it, and so do the statistics routines `0x425cb9` and `0x42639a`, which sum it over the four players ([Statistics and the winner](statistics.md)).

**In the engine:** `PlayerBlocks.Weight` holds it; `BuildingEntry.Weight` holds the table (`ProgramTablesImporter` reads `0x41e615`; the basic set states
`weight` of each building in `content/basic/rules/buildings.jsonc` as a **stand-in** of its own making, never read from the table: 1 for a small
building, 2 for a large one, 3 for a mine, the knights held for a military building, and 12 for its castle, which `StandInRules` states; the castle's
placement adds the weight of its catalog entry, 20 in the original). The writers are `PlaceCastleHandler`, `BuilderRules.Finish`, `Removal.TakeBuildingDown`, `FightBehavior.Capture`, and
`SettlerSupplies.Turn`. A finished building that a layout places (`PlaceFinishedBuilding`) adds none, as the mission start does not count its buildings.
The wrap of `+0x112` and `+0x11a` is not ported (the engine derives the owned nodes, and the strength never reaches the limit). The digest mixes the
counter for a computer player. `OpponentFields` and the digest follow ADR 0024.

The word `+0x1b8` is the build task's (`0x469a7a`, slots 2, 6, 10, 11, and 14, [Computer build task](computer-build.md)): that task reads it at `0x469d3f` and
raises it at `0x46def0` and `0x46df00`. The decay above lowers it and the end of state 1 (`0x474bb8`) resets it to 0
(`src/Application.Tests/Computer/computer-executor.txt`, `executor-threshold-*`). The counter `+0x116` is moved as [The weight counter](#the-weight-counter) states.

## The command sink

**Engine rule** ([ADR 0024](../adr/0024-the-computer-opponent-runs-in-the-simulation-and-acts-through-commands.md)).

The original's tasks place buildings and send orders by calling the game's routines. The engine gives a task `Game.Sink` (`CommandSink`): `Send(command,
cause)` applies the command of a computer player at once, through the same handlers `Game.Apply` uses, in the tick and the pass of the call, and returns
false where the rules refuse it, changing nothing. It keeps the checks of a person's command (the player is in the game, no second party, the node is on
the map) and refuses player 0 and any player that is no computer player. An applied command enters `AppliedCommands` and `Revision` and is never queued,
so the queue and a person's queued commands are unchanged. The cause names the goal or the task. The history records it (`Cause.Sender`, shown as
`by <name>`) and no rule and no digest reads it.
