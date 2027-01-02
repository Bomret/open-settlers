# Statistics and the winner

This note records what the program counts about the players, how it keeps the history of it, and how a game gets its winner. Addresses and routine
names are in the [Program index](program-index.md#main-loop).

**Emulated.** `src/Application.Tests/statistics.txt` holds the output of the verb `stats:` of `tools/GhidraDump/emulate.py` (ADR 0008), which runs
`Stats_RecordHistory` (`0x425cb9`) once in each pass on player blocks it writes. One of its games runs 91000 passes, so the clock wraps at 16 bits
and every ring wraps. `src/Adapters.Tests/statistics-games.txt` holds games of the verbs `remove:` and `mine:` with the setting `stats=on`. Each has one
worker who makes a good. `size1-characters-7-2-4-statistics` of `src/Adapters.Tests/Computer/seeded-castles.txt` is a seeded game of the verb `seeded:`
with the same setting. It has three computer players over 3000 passes. The engine's game matches its land, buildings, strength, shares, and winner at
each recorded check (`SeededCastlesTests`).

## When the program records

**Status:** confirmed, **emulated**.

The main loop (`Main_Loop`, `0x425a10`) calls `Stats_RecordHistory` last in each pass, so it reads what the pass left. Two marks hold clock values of the
game clock (`+0x206`, 16 bits). Each comparison is a 16-bit subtraction, so the wrap of the clock changes nothing:

- The **share check** runs where the clock is 1500 units or more past the mark `+0x20e` (`0x425cd3`). The mark then moves by 1500. At 8 units in each pass
  the first check falls in pass 188, and the next in the passes 375, 563, and 750.
- The **goods turn** runs where the clock is 6000 units or more past the mark `+0x210` (`0x4264f7`). The mark then moves by 6000. It falls in pass 750 first.

`Game_ResetCounters` (`0x42593a`) sets the marks, the ring indices, and their counters to 0 at a new game.

## The shares

**Status:** confirmed, **emulated**.

A share check reads three values of each of the four player blocks:

- the **land**: the owned nodes (`+0x112`)
- the **buildings**: the weight counter (`+0x116`, [the weight counter](computer-executor.md#the-weight-counter))
- the **strength**: the knights' strength (`+0x11a`, [Gold and morale](military-gold.md#the-knights-counts-and-their-weight)), scaled by the player's morale
  (`+0x184`). `Stats_Scale` (`0x426664`) multiplies 64 times the strength by half the morale plus `0x800` and keeps the high word of the product. A strength above 0
  gives at least 1.

A fourth value, the **overall** value, is a sixteenth of the land and the scaled strength together, plus the buildings.

`Stats_ComputeShares` (`0x4266d7`) turns the four values of one category into percents. A player's share is its value times 100, less 1 where the value is not 0, divided by
the sum of the four values. The remainder is dropped. So the only owner has 99, and exactly three quarters give 74. A sum of 0 counts as 1, so all shares are 0. While the
sum is `0xffff` or more, the routine first halves the four values and the sum. The halving drops the lowest bits, so a value a little above three quarters of such a sum can give 74
(`land-over-a-word`).

A share of 75 or more sets a **mark** of the player in the byte `+0x380`. Bits 0 to 3 are for the land (`0x426809`). Bits 4 to 7 are for the strength (`0x42687e`). Each check
clears the
byte first. The buildings and the overall value set no mark.

## The history rings

**Status:** confirmed, **emulated**.

Each category keeps four rings of 112 entries for each player, one byte an entry, from `+0xac4` of the player block. A ring's index moves to the next entry
at the checks of the table, and the check then writes its share there. No entry is an average:

| Ring | Index | The index moves | Span |
| --- | --- | --- | --- |
| 1 | `+0x320` | at every check, 15 seconds | 28 minutes |
| 2 | `+0x322` | at every 4th check, 1 minute (`0x425d6e`) | 112 minutes |
| 3 | `+0x324` | at every 20th check, 5 minutes (`0x425dc5`) | 9 hours 20 minutes |
| 4 | `+0x326` | at every 100th check, 25 minutes (`0x425e18`) | 46 hours 40 minutes |

The first check moves all four indices, so the first entry of each ring lies at 1. Every ring starts as zeros.

**An oddity of the strength and the overall value.** The routine holds in one word how many rings a check writes. The land and the buildings go by it, so each of their entries is the share of the check
that moved the index. `Stats_Scale` keeps a part of its own product in the same word (`0x4266ac` to `0x4266c0`). That part is the high word of the strength's low 16 bits, after the multiplication by 64, times the
morale factor. The strength and the overall value are written after it. So the word's value picks their rings:

- 0: the ring 1
- 1: the rings 1 and 2
- 2: the rings 1 to 3
- 3 or more: all four rings, the usual case.

A ring whose index did not move then has its newest entry written again. The entry ends as the share of the last check before the index moves. The last player with a strength above 0
decides. Without one the word stands, and the categories go by the moved indices. Whether the original's authors meant this is unknown. The engine does the same.

## The goods made

**Status:** confirmed, **emulated**.

A player block counts the goods its workers made since the last goods turn. It holds one byte for each good 1 to 26, at `-0x6f` plus the good. A count stays at 255. Two
routines count:

- The start of state `0xb` (`0x43e1d0`, the add at `0x43e20d`), where a worker who made the good in his building steps out with it. These workers are:
  - the sawmiller, the miner, and the smelter worker
  - the toolmaker, the weaponsmith, and the boat builder
  - the butcher, the pig farmer, the miller, and the baker.

  The good counts once, when it is made. A worker who finds no free place at the flag
  waits and tries again at `0x43e228`, behind the count. A storage's keeper enters there too, so a good he carries out counts nothing.
- `Flag_PutGood` (`0x436b46`, the add at `0x436c22`), where the woodcutter, the stonecutter, the fisher, and the farmer lay their good on the flag. A flag with no free place takes nothing, and nothing counts
  (`stonecutter-full-flag`).

The goods turn moves each count into the good's ring of 120 entries (from `+0x11c4` of the player block, index `+0x32e`) and sets it to 0. So a production ring holds the count of each minute
for two hours.

## The winner

**Status:** confirmed, **emulated**.

The word `+0x5e` holds the number of the player who won, or -1. The winner check is part of every share check (`Stats_CheckWinner`, `0x42639a`). It declares a winner where all of these hold:

- The weight counters of the four players sum to 50 or more (`0x4263ec`).
- No winner stands.
- A player has both marks of this check: the land and the strength. The program reads the players in the order of their numbers. Two players cannot both hold
  three quarters, so the order decides nothing.

It writes the player's number and sets the byte `+0x381` to `0xff`, the sign that the result is to be told. In a free game the winner then never changes, and the recording goes on.

**A game with one player.** The player setup (`0x42055e`, `0x420570` to `0x4205c5`) sets the winner to -1. In a free game where the start bytes of the players 1 to 3 are all 0 it writes 0 in place of it. So player 0
is the winner from the start, no check declares one, and nothing is told.

**How the program tells it.** The routine `Sim_ClearRetryBits` (`0x428728`) runs in each pass. Where `+0x381` is not 0 and the first view shows no panel that forbids it, it clears the byte. Then it asks for the
panel `0x36` in that view. The panel's routine (`Panel_ShowResult`, `0x4517dd`) stops the clock (`Game_Pause`, `0x45772e`) and reads the winner to choose its content.

**The missions.** The game mode `+0x352` is 2 in a free game. In mode 1, the training missions, the check tests the mission's own goal (`+0x354`) in place of the marks. It writes the winner 0 through
`Stats_MissionWon` (`0x42637e`). In mode 0, the campaign, player 0 replaces another winner at the first check where it holds both marks. The engine plays neither.

### No draw, no surrender, and no other end

**Status:** confirmed for every routine in the game code that writes `+0x5e` or requests the end of the game.

- These routines write the word `+0x5e`:
  - the player setup (`0x420565`, `0x4205bc`)
  - the winner check (`0x426437`, `0x42646d`, `0x426496`, `0x4264bf`, `0x4264e8`)
  - the mission goal (`0x426384`)
  - the load of a saved game (`0x460a81`).

  No value of it means a draw: it is -1 or the number of one player.
- No routine lets a player surrender. The end of a game on the person's request (`Game_ConfirmEnd`, `0x448418`, and `Game_EndToStartScreen`, `0x448436`) returns to the start screens and writes no winner.
- A castle that falls or is taken down ends nothing and declares nobody the winner. `Click_Remove` (`0x4615cf`) and the take-down it calls (`0x4617fd`) write neither `+0x5e` nor a request of `+0x1c9`. The player
  plays on without a castle.
- The two notice countdowns (`+0x17e`, `+0x182`) of `Main_ComputeElapsed` (`0x426dfc`) only post a message.

A saved game holds the winner, the marks, and the sign `+0x381` (`Save_WriteGame`, `0x45ff8c` to `0x45ffaf`).

## In the engine

`Statistics` (`src/Application/Statistics.cs`) holds the counts, the rings, and the winner. `Game.Tick` calls `Statistics.Record` after the pass. `Game.Statistics` and `Game.Winner` offer them to read, and no rule reads them.
They are outside `Game.Digest()`. `Statistics.Digest()` compares them. `Statistics.State()` gives the whole state as a `StatisticsState`, and `Statistics.Restore` takes one back.
`HutWork.StepOutWithNewGood` counts at the start of state `0xb`, and `HutWork.PutGood` at a put on a flag.

Departures:

- The engine tells the result as a text in a line of its own (`ResultMessage`, `src/MapView/Panels/`) and does not stop the game. The text shows once, for 10 seconds of real time. These are the view's own choices.
- A weight counter that wrapped below 0 can make the sum smaller than one of its values. A share whose quotient does not fit in 16 bits would then fault the program's division. The engine's division holds it and keeps its low byte (**inferred**: no game is known to reach it).
- A layout's finished building adds nothing to the weight counter ([Layouts](layouts.md#finished-buildings)). The weights of the layout's castles and of the buildings that are built in the game must reach 50 before a winner is declared. A good that a layout lays on a flag counts nowhere.
- The marks are values of a single check, so the engine keeps no byte for them.
