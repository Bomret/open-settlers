# Computer attack

This note records the attack task of the computer opponent (`Ai_AttackTask`, `0x46c262`, slots 4 and 12 of the executor's rotation,
[Computer executor](computer-executor.md#the-rotation)). Evidence: the program index rows of `0x46c262`, `0x46c240`, `0x4709c6`, `0x444780`, `0x44ad82`, and
`0x478f2b`, read from the instructions of the program, and the emulator verb `aiattack` (`tools/GhidraDump/README.md`). The recordings are
`src/Application.Tests/Computer/computer-attack.txt` (106 runs of the task) and `src/Import.HistoryEdition.Tests/Tables/attack-chances.txt` (the table). The task is a rule of
computer players alone (INV-0019): only the executor of a player whose block marks it a computer player calls it. It acts through the player's `Attack`
command only ([Computer executor](computer-executor.md#the-command-sink)), which the launch of [The attack](military-attack.md#the-launch) applies as it applies a person's.

Word arithmetic is 16-bit and a product is 32-bit unless a step says otherwise. "Saturates" means the word becomes `0xffff`.

## The chance to attack

**Status:** confirmed. **Emulated:** the chance word and the draw it is held against, for 21 runs that vary the ratio, the level, the high-level knights, the
threshold, and the character word.

1. The strength ratio (`+0x186`, [Gold and morale](military-gold.md#the-morale-step)) of `0x8000` or more attacks at once, with no draw.
2. Otherwise the ratio is scaled: below `0x2000` it is halved. From `0x2000` the part above it counts double on top of `0x1000`.
3. The scaled ratio times the table word of the military level (`+0x1aa`, [Computer settings](computer-settings.md#the-military-half)), shifted right by 12,
   saturates at 32 bits. The table `0x46c240` has 17 words, one for each level 0 to 16, from 500 to 45000.
4. The high-level knights weigh 8 for each of the levels 4 and 3, 4 for level 2, and 1 for level 1, saturating. The sum of the levels 4 and 3 wraps before it is
   multiplied by 8. A weight below `0x100` scales the chance by it, shifted right by 8. From `0x100` the chance stays (the weight `0x100` itself scales by 1, so
   both readings of the boundary give the same chance; the runs `chance-weight-100` and `chance-weight-ff` record the weights `0x100` and `0xff`).
5. The intelligence: the complement of the threshold (`+0x1ae`, [Computer player](computer-player.md)) halved, plus `0x8000`. The chance times it is
   doubled (saturating) and its high word kept.
6. The character word `+0x192` scales the chance: the product's high word, doubled, saturating.

One draw is made. The task goes on where the draw is below the chance; otherwise it hands the turn to the survey (`0x474da3`).

## The goal

**Status:** confirmed. **Emulated:** the pick for four generator states, the masks 0, `0x24`, and `0x1ff`, and the stock words low, high, and mixed; and the full
words of the characters 1, 2, and 10 (`computer-characters.txt`: `+0x190`, `+0x192`, and `+0x194` of each) under one odd and one even draw on three goals of
different marks at three nodes, where the three characters attack three different nodes (`pick-character-*`).

The player's goal lists hold eight entries for each of the nine attack goals (26 to 34, [Computer survey](computer-survey.md#the-goal-lists)). The weight of a
goal is the greatest mark of its list. The weights of the goals 5 to 8 are scaled by the stock words (`+0x3ae`, `+0x3b0`, `+0x3b4`, `+0x3b6`): each takes a
difference or a held sum of them, held to `0x190` (goal 8: `0x12c`), shifted, multiplied with the weight, and shifted right by 12, saturating. A goal that
the character's word `+0x194` allows (bit g for the goal 26 + g) counts its weight four times, saturating. A character whose word allows no goal still
attacks: the word only makes the goals it names heavier. The characters 1, 3, and 9 (word 0) attack as the others do. Evidence: the runs of `pick-0` to `pick-11` that carry
the mask 0 and the runs `pick-character-1-*`, which carry the character 1's words and attack.

A second draw picks the goal. With its lowest bit set the goal of the greatest weight is taken, the first of equals. Where every weight is 0 the survey takes
the turn. Otherwise the weights are halved while their sum carries past a word, a number below the sum is formed from the draw (the sum times the draw, high
word), and the goal is the first whose running sum passes it. A sum of 0 hands the turn to the survey.

## The target

**Status:** confirmed, except step 2, where the engine's behavior is a **stand-in** for a defect of the original (ADR 0026). **Emulated:** two entries with
the better one invalid, a list with only an invalid entry, ties, the player's own building, a building of the types guard hut, watchtower, large castle, and
castle, a site, a building of another type, a target with no land of the player's own near it, a node that holds no building, and the player's own occupied
military building (`target-own-military-building*`). The defect of step 2 is recorded too: the scan into the next goal's list (`jump-*`: a better, an equal,
and a lower entry in the next list, the object codes 2, 3, and 4, a better entry that is a non-military building too, one that is no target, a site, and the
goals 3, 0, and 8), two entries above the mark in one window in both orders (`window-two-greater-*`), and the first words of the map as the entry, with the
map's first bytes set (`stray-*`). These recordings show the original; the engine is not held to them.

The task takes the entry of the goal's list with the greatest mark (the first of equals) and clears its mark, valid or not. A list with no mark left ends the
task at its `RET`, with no survey. The checks of the entry's node run in this order:

1. The node is no target, and the scan starts again from the goal's list (the next best entry), where it is not another player's land, is the player's own land,
   or holds no building object (the codes 2 to 4).
2. The building on it is no finished building of the types guard hut, watchtower, large castle, or castle (`ComputerOpponent.HoldsMilitaryBuilding`).
   **Stand-in** (ADR 0026): the scan starts again from the goal's list, as for the other checks. The original has a defect here, described below.
3. The building is no occupied one at the enemy distance 3, or no node of the player's own lies among the 258 spiral entries from the seventh round it: the
   scan starts again from the goal's list. These two are the survey's checks of an enemy building ([Computer survey](computer-survey.md#the-survey)), which the
   engine shares (`ComputerOpponent.IsAttackTarget`).

**A castle with no defender.** A castle is a target like the other types: its occupied bit is the status bit 4 that `CastleRoster` sets as `Building.AtWork`, so a castle with no knight inside
passes step 3. The knights the task sends are `AttackPlan.Count` of the defenders' weight, 0 for an empty castle, so the count is the least the strength asks for. The task attacks only where the strength ratio is
above 0, and `Morale.StrengthOf` gives 0 where the other players hold no knight at all, so the person must keep a knight somewhere, in a guard hut for example. On the History Edition's catalog
`ComputerOpponentLayoutTests.TheComputerPlayerAttacksAPersonsCastleWithNoDefenderAndCapturesIt` runs it headless: the layout's castle holds no sword or shield, so it recruits no defender, and player 1 launches
the attack at the castle and captures it (the castle falls as `docs/rules/military-fight.md`, "The capture", states). **Stand-in:** the basic set's castle states an attack of its own, invented (`content/basic/rules/buildings.jsonc`), so
`AttackLaunch.RuleOf` offers knights against it. A set whose castle states none offers no knight against it, and a computer player of that set never attacks a castle.

**The defect of step 2.** Every other failed check of the task (`0x46c95f`, `0x46c976`, `0x46c98e`, `0x46c997`, `0x46ca36`) returns to the scan's setup at
`0x46c852`, which points the scan at the goal's list again. The check of step 2 (`0x46ca00` to `0x46ca1f`) jumps into the scan loop at `0x46c899`, past that
setup. The scan then runs on stale state:

- Its cursor stands after the list it scanned, so it reads the entries of the next goal's list.
- Its count is the node's object code, so it reads as many entries as that code and one.
- Its entry pointer holds the map's start, which the node-address step wrote over it (`0x46c94c`, `0x46c94f`).

Its effect in the original's game: the scan takes an entry of the next goal's list whose mark is greater than the mark of the entry it cleared (of several,
the greatest, the first of equals: `window-two-greater-second`, `window-two-greater-first`), clears it, and looks at it as at the first entry. A second such
node reads on from there. Past the goal 34 it reads the words that follow the lists in the player block (`jump-last-goal`). Where no entry it reads is greater,
it takes the map's first words as its entry: it clears byte 0 (the flag byte: the road directions and the flag mark) and byte 1 (the height byte with the
owner bits) of node (0,0) (`m=` of `stray-reads-first-words`), forms the target words from the bytes of nodes (0,0) and (1,0), reads a node at the flat
position they form, and may attack there (`stray-*`). Where that node again holds a building of another type, it reads on through memory (an emulator run of
that case did not end).

A game reaches the defect where a goal entry's node holds an enemy site or an enemy building of another type than the four, for example one placed after the
survey scored the node (**inferred**: no address shows a game that reaches it).

The task then runs the ring searches of class 0 round the target (`0x478f2b` with the class byte `+0x101` cleared), which refill the player's counters, and the
scorer dispatch `0x4709c6`. The score the dispatch leaves is compared with the mark of the entry the task cleared, so the branch that would rescore the list
is never taken, and the engine does not run the dispatch.

## The knight count

**Status:** confirmed. **Emulated:** castles, many knights, morale, the character word `+0x190`, the player's strength, and a total too low; and counts of 9 to 65 knights where the
castle, the morale (`0x200`, `0x400`, and `0x800`), the defenders' levels, and the player's strength each move the count (`count-big-*`).

`0x444780` counts the knights the player can send against the target ([The attack](military-attack.md#the-count-of-knights)): `AttackLaunch.OfferAt`. The
defenders are the knights inside the target: 2 to the power of each one's level, summed, doubled for a castle. Their weight shifted left by 14 and divided by the
player's morale (`+0x184`), times the character word `+0x190`, high word, at least 1, is the defenders' strength. The player's average knight is its strength
(`+0x11a`) times 16 over its knights of all levels. A player with no knight sends nothing. The count is the defenders' strength times 16 over the average
knight, plus 1. A count above the knights the player can send sends nothing; otherwise the task stores it and launches (`0x44ad82`). The original divides in 16
bits, which faults where a quotient passes a word. No game reaches it, so the engine sends nothing there (**stand-in**).

## In the engine

- `AttackTask` (`src/Application/Computer/`) runs the task as `OpponentTask` "attack" in the slots 4 and 12 (`ComputerExecutor.Of`, the parameter `attack`); `AttackPlan` holds the
  arithmetic. The count of knights comes from `AttackLaunch.OfferAt`. The command is `Attack` with the count as its value and the cause "attack".
- `RuleTables.AttackChances` (`AttackChanceTable`): the History Edition source reads the table at `0x46c240` after checking the load at `0x46c2b6`. The basic set
  states its own 17 words (`attackChances` in `world.jsonc`: 450 plus 800 for each level, **stand-in**; none is a word of the original's table). A game with a computer player on tables with none is refused.
- `ComputerAttackInGameTests` (`src/Adapters.Tests/Computer/`) runs a game `GameFactory` makes, with a computer player and a person's guard hut, and checks that the
  rotation runs the task and its `Attack` launches knights with the cause "attack".
- The task writes no state of its own and no map byte: it clears marks of the goal lists and refills the counters, which the digest mixes already.
- `ComputerAttackTests` (`src/Application.Tests/Computer/`) replays every `aiattack` recording but the defect's (`jump-*`, `window-two-greater-*`, `stray-*`), and pins
  the stand-in of step 2 on the engine.
- Replays of the original's runs that start without the settler supply leave player 0 out of the game in the original. The recordings of `aiattack` do not use the
  game's players, so they need no such setup.
