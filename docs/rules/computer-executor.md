# Computer executor

This note records the computer opponent's executor (`Ai_ExecutorEntry`, `0x46986d`): the state machine that gives the survey and the opponent
tasks their turns, the rotation of the tasks, the census and the site-list pruning tasks, the threshold decay of the goal timers, and the command
sink the engine gives the tasks. Evidence: the program index rows of `0x46986d`, `0x474bb8`, `0x474bf4`, `0x474265`, `0x46bab8`, `0x46bb9a`,
`0x46bd68`, `0x46c19c`, `0x46997a`, `0x46c262`, `0x47378a`, `0x46cf43`, `0x42a74a`, and `0x42a7ac`, and the emulator verbs `executor`, `cycle`, `census`, `decay`, and `prune`
(`tools/GhidraDump/README.md`). The recordings are `src/Application.Tests/computer-executor.txt`, `computer-census.txt`, `computer-decay.txt`, and
`computer-prune.txt`.

## The executor

**Status:** confirmed.

The executor turn is one call of the entry for a computer player (`Computer player`, [the phases](computer-player.md#the-phases-of-the-computer-players)
gives the draw that grants it). The word `+0x1b4` is the state and the word `+0x1b6` the count.

| State | The turn |
|---|---|
| 0 | Sites the castle (`0x474bf4`). The routine that places the castle sets state 1 and the count 24 (`0x474d7e` to `0x474d9d`). |
| 1 | Runs the survey (`0x474da3`), then takes 1 off the count. At 0 the state becomes 2 and the count `0xffff`. |
| 2 | Adds 1 to the count. A count whose low three bits are not 0 runs the survey; otherwise the turn calls the task of the slot `(count >> 3) & 15` of the rotation. |
| 3 | Does nothing. |

The count word wraps at 16 bits. The task of a turn runs in place of the survey on one turn of eight.

## The rotation

**Status:** confirmed.

The table at `0x46997a` holds 16 slots of 8 bytes. A slot names the entry the turn calls:

| Slots | Entry | Task |
|---|---|---|
| 1, 5, 9, 13 | `0x474265` | the census, below |
| 8 | `0x46bab8` | the site-list pruning, below |
| 0 | `0x47378a` | not ported: the settings task, which calls `0x46cf43` and then `0x473795` |
| 2, 6, 10, 11, 14 | `0x469a7a` | the build task, [Computer build task](computer-build.md) |
| 3 | `0x46aaca` | not ported: the building review |
| 4, 12 | `0x46c262` | not ported: the attack task |
| 7, 15 | `0x469db4` | not ported: the roads-and-flags task |

The engine builds the rotation in `ComputerExecutor.Of`. Each slot holds an `OpponentTask` (a name and one entry `Run(player)`); the entries not
ported are `OpponentTask.Unported(name)`, named by their address, and do nothing. A slice that ports one adds it to the tasks of `Of` under that name.

### The surge

**Status:** confirmed.

The write of the settler countdowns at `0x46d0b6` lies in `0x46cf43`, not in the attack task `0x46c262` (which ends at its `RET` at `0x46cf30`). `0x46cf43`
is the first call of the settings task `0x47378a` (slot 0). Where the countdowns `+0x1b0` and `+0x170` are both 0 and two sums of the player's words
compare below their limits (`0x46d0a0`, `0x46d0a8`), it sets bit 2 and bit 4 of byte 2, `+0x170` to `0x4b0`, and `+0x1b0` to `0x3a98`. The engine
does not port this: the slice that ports the settings task writes `ComputerCountdowns.Surge`, `.First`, `.SurgeRuns`, and `.SurgeEarly` there. The
countdowns are in the digest of a computer player, so the write needs no further hook. Before the check, `0x46cf43` sets or clears bit 1 of byte 2 by a
comparison with `+0x196` (a character word), and it works through the other player's block in the loop after the write; neither is decoded.
**Engine rule:** a game without a computer player never runs the executor.

## The census

**Status:** confirmed. The task `0x474265` writes only the opponent's own statistics.

It counts the player's buildings into two arrays of 25 words in the game's scratch buffer (a count `A` and a weight `B` per category), sets the
ratio words `+0x33c` to `+0x365` (21 words), the waiting-settler words `+0x366` (27 words), and the stock words `+0x39c` (26 words).

- **Buildings.** For each building of the player the building's type picks the categories it adds to, and the bytes 8 and 9 of the item supply the
  counts. A count is the low nibble plus twice the high nibble of the byte, a weight is 16 except for the types 11 and 21 and 22, which weigh 4, 8,
  and 16 on the byte 9. A building site adds to the categories 19 and 20 the counts of its two fill bytes against twice the planks and stones the site
  needs. The ratio of a category is `0xffff` where the count equals the weight, else the count shifted left by 16 over the weight.
  **Oddity:** the original divides in 16 bits, which faults where the count exceeds the weight or the weight is 0 with a count above 0. The engine stores
  `0xffff` there (**stand-in**). A table with no building skips the walk and keeps the ratio words.
- **Waiting settlers.** Each settler of the player waiting in a storage (state 1) adds 1 to the word of its job number.
- **Stock.** The words of the player's storage item add into `+0x39c`, entry `e` being the good with the code `e + 1`, a sum saturating at `0xffff`.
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

**Status:** confirmed for the goal timers and for the fall of the word `+0x1b8` (`src/Application.Tests/computer-decay.txt`); the refill of `+0x1b8` from `+0x116` is not ported.

At phase 32 while the clock runs, after the settler caps and before the warnings, `0x42a74a` copies the clock units elapsed since its last call
(`+0x288`, the passes times 8) into `+0x28a`, resets them, and calls `0x42a7ac` for each player block. For a block with bits 7 and 6 of byte 2 set (a
computer player, INV-0019) the routine raises the 25 words `+0x402` to `+0x432` by a share of the elapsed units `c`, each saturating at `0xffff`:

| Timer | Share |
|---|---|
| 0, 3, 9, 18 | `c >> 3` |
| 1, 8, 11 to 17, 19 to 22, 24 | `c >> 2` |
| 2 | `c >> 4` |
| 4 to 7 | `c >> 1` |
| 10, 23 | `c * 2` |

The routine also takes the elapsed units off `+0x1b8` (floor 0) and, where the player's second counter `+0x116` is not 0, raises `+0x1b8` to a
value built from `+0x112` and `+0x116`. **Departure:** the engine holds `+0x1b8` (`OpponentFields.BuildThreshold`) and takes the elapsed units off it, and
does not hold `+0x116` (the second counter is not ported), so it leaves out the refill. A game without a computer player changes nothing.

The word `+0x1b8` is the build task's (`0x469a7a`, slots 2, 6, 10, 11, and 14, [Computer build task](computer-build.md)): that task reads it at `0x469d3f` and
raises it at `0x46def0` and `0x46df00`; the decay above lowers it and the end of state 1 (`0x474bb8`) resets it to 0
(`src/Application.Tests/computer-executor.txt`, `executor-threshold-*`). The counter `+0x116` is moved by the placement and fight routines of the player block
(`docs/rules/construction.md`, `military-buildings.md`, `military-fight.md`) and read only by this routine, in the part the engine leaves out; the slice that ports those counters
brings it in.

The table at `0x46997a` holds 16 slots of 8 bytes. A slot names the entry the turn calls:

| Slots | Entry | Task |
|---|---|---|
| 1, 5, 9, 13 | `0x474265` | the census, below |
| 8 | `0x46bab8` | the site-list pruning, below |
| 0 | `0x47378a` | not ported: the settings task, which calls `0x46cf43` and then `0x473795` |
| 2, 6, 10, 11, 14 | `0x469a7a` | the build task, [Computer build task](computer-build.md) |
| 3 | `0x46aaca` | not ported: the building review |
| 4, 12 | `0x46c262` | not ported: the attack task |
| 7, 15 | `0x469db4` | not ported: the roads-and-flags task |

The engine builds the rotation in `ComputerExecutor.Of`. Each slot holds an `OpponentTask` (a name and one entry `Run(player)`); the entries not
ported are `OpponentTask.Unported(name)`, named by their address, and do nothing. A slice that ports one adds it to the tasks of `Of` under that name.

### The surge

**Status:** confirmed.

The write of the settler countdowns at `0x46d0b6` lies in `0x46cf43`, not in the attack task `0x46c262` (which ends at its `RET` at `0x46cf30`). `0x46cf43`
is the first call of the settings task `0x47378a` (slot 0). Where the countdowns `+0x1b0` and `+0x170` are both 0 and two sums of the player's words
compare below their limits (`0x46d0a0`, `0x46d0a8`), it sets bit 2 and bit 4 of byte 2, `+0x170` to `0x4b0`, and `+0x1b0` to `0x3a98`. The engine
does not port this: the slice that ports the settings task writes `ComputerCountdowns.Surge`, `.First`, `.SurgeRuns`, and `.SurgeEarly` there. The
countdowns are in the digest of a computer player, so the write needs no further hook. Before the check, `0x46cf43` sets or clears bit 1 of byte 2 by a
comparison with `+0x196` (a character word), and it works through the other player's block in the loop after the write; neither is decoded.
**Engine rule:** a game without a computer player never runs the executor.

## The census

**Status:** confirmed. The task `0x474265` writes only the opponent's own statistics.

It counts the player's buildings into two arrays of 25 words in the game's scratch buffer (a count `A` and a weight `B` per category), sets the
ratio words `+0x33c` to `+0x365` (21 words), the waiting-settler words `+0x366` (27 words), and the stock words `+0x39c` (26 words).

- **Buildings.** For each building of the player the building's type picks the categories it adds to, and the bytes 8 and 9 of the item supply the
  counts. A count is the low nibble plus twice the high nibble of the byte, a weight is 16 except for the types 11 and 21 and 22, which weigh 4, 8,
  and 16 on the byte 9. A building site adds to the categories 19 and 20 the counts of its two fill bytes against twice the planks and stones the site
  needs. The ratio of a category is `0xffff` where the count equals the weight, else the count shifted left by 16 over the weight.
  **Oddity:** the original divides in 16 bits, which faults where the count exceeds the weight or the weight is 0 with a count above 0. The engine stores
  `0xffff` there (**stand-in**). A table with no building skips the walk and keeps the ratio words.
- **Waiting settlers.** Each settler of the player waiting in a storage (state 1) adds 1 to the word of its job number.
- **Stock.** The words of the player's storage item add into `+0x39c`, entry `e` being the good with the code `e + 1`, a sum saturating at `0xffff`.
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

**Status:** confirmed for the goal timers and for the fall of the word `+0x1b8` (`src/Application.Tests/computer-decay.txt`); the refill of `+0x1b8` from `+0x116` is not ported.

At phase 32 while the clock runs, after the settler caps and before the warnings, `0x42a74a` copies the clock units elapsed since its last call
(`+0x288`, the passes times 8) into `+0x28a`, resets them, and calls `0x42a7ac` for each player block. For a block with bits 7 and 6 of byte 2 set (a
computer player, INV-0019) the routine raises the 25 words `+0x402` to `+0x432` by a share of the elapsed units `c`, each saturating at `0xffff`:

| Timer | Share |
|---|---|
| 0, 3, 9, 18 | `c >> 3` |
| 1, 8, 11 to 17, 19 to 22, 24 | `c >> 2` |
| 2 | `c >> 4` |
| 4 to 7 | `c >> 1` |
| 10, 23 | `c * 2` |

The routine also takes the elapsed units off `+0x1b8` (floor 0) and, where the player's second counter `+0x116` is not 0, raises `+0x1b8` to a
value built from `+0x112` and `+0x116`. **Departure:** the engine does not hold `+0x1b8` or `+0x116` (the second counter is not ported), so it keeps
no word the survey reads from them. A game without a computer player changes nothing, so its digest is unchanged.

The word `+0x1b8` is the build task's (`0x469a7a`, slots 2, 6, 10, 11, and 14): that task reads it at `0x469d3f` and writes it at `0x46def0` and
`0x46df00`. The slice that ports the build task holds `+0x1b8` and brings in the two other places that write it, the decay above and the reset to 0 at the end
of state 1 (`0x474bb8`), which the executor does not do yet. The counter `+0x116` is moved by the placement and fight routines of the player block
(`docs/rules/construction.md`, `military-buildings.md`, `military-fight.md`) and read only by this routine, in the part the engine leaves out; the slice that ports those counters
brings it in.

## The command sink

**Engine rule** ([ADR 0024](../adr/0024-the-computer-opponent-runs-in-the-simulation-and-acts-through-commands.md)).

The original's tasks place buildings and send orders by calling the game's routines. The engine gives a task `Game.Sink` (`CommandSink`): `Send(command,
cause)` applies the command of a computer player at once, through the same handlers `Game.Apply` uses, in the tick and the pass of the call, and returns
false where the rules refuse it, changing nothing. It keeps the checks of a person's command (the player is in the game, no second party, the node is on
the map) and refuses player 0 and any player that is no computer player. An applied command enters `AppliedCommands` and `Revision` and is never queued,
so the queue and a person's queued commands are unchanged. The cause names the goal or the task; the history records it (`Cause.Sender`, shown as
`by <name>`) and no rule and no digest reads it.
