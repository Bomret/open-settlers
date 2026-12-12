# Computer attack

This note records the attack task of the computer opponent (`Ai_AttackTask`, `0x46c262`, slots 4 and 12 of the executor's rotation,
[Computer executor](computer-executor.md#the-rotation)). Evidence: the program index rows of `0x46c262`, `0x46c240`, `0x4709c6`, `0x444780`, `0x44ad82`, and
`0x478f2b`, read from the instructions of the program, and the emulator verb `aiattack` (`tools/GhidraDump/README.md`). The recordings are
`src/Application.Tests/computer-attack.txt` (69 runs of the task) and `src/Import.HistoryEdition.Tests/attack-chances.txt` (the table). The task is a rule of
computer players alone (INV-0019): only the executor of a player whose block marks it a computer player calls it. It acts through the player's `Attack`
command only ([Computer executor](computer-executor.md#the-command-sink)), which the launch of [The attack](military-attack.md#the-launch) applies as it applies a person's.

Word arithmetic is 16-bit and a product is 32-bit unless a step says otherwise. "Saturates" means the word becomes `0xffff`.

## The chance to attack

**Status:** confirmed. **Emulated:** the chance word and the draw it is held against, for 21 runs that vary the ratio, the level, the high-level knights, the
threshold, and the character word.

1. The strength ratio (`+0x186`, [Gold and morale](military-gold.md#the-morale-step)) of `0x8000` or more attacks at once, with no draw.
2. Otherwise the ratio is scaled: below `0x2000` it is halved; from `0x2000` the part above it counts double on top of `0x1000`.
3. The scaled ratio times the table word of the military level (`+0x1aa`, [Computer settings](computer-settings.md#the-military-half)), shifted right by 12,
   saturates at 32 bits. The table `0x46c240` has 17 words, one for each level 0 to 16, from 500 to 45000.
4. The high-level knights weigh 8 for each of the levels 4 and 3, 4 for level 2, and 1 for level 1, saturating. The sum of the levels 4 and 3 wraps before it is
   doubled. A weight below `0x100` scales the chance by it, shifted right by 8; from `0x100` the chance stays.
5. The intelligence: the complement of the threshold (`+0x1ae`, [Computer player](computer-player.md)) halved, plus `0x8000`. The chance times it is
   doubled (saturating) and its high word kept.
6. The character word `+0x192` scales the chance: the product's high word, doubled, saturating.

One draw is made. The task goes on where the draw is below the chance; otherwise it hands the turn to the survey (`0x474da3`).

## The goal

**Status:** confirmed. **Emulated:** the pick for four generator states, the masks 0, `0x24`, and `0x1ff`, and the stock words low, high, and mixed.

The player's goal lists hold eight entries for each of the nine attack goals (26 to 34, [Computer survey](computer-survey.md#the-goal-lists)). The weight of a
goal is the greatest mark of its list. The weights of the goals 5 to 8 are scaled by the stock words (`+0x3ae`, `+0x3b0`, `+0x3b4`, `+0x3b6`): each takes a
difference or a held sum of them, held to `0x190` (goal 8: `0x12c`), shifted, multiplied with the weight, and shifted right by 12, saturating. A goal that
the character's word `+0x194` allows (bit g for the goal 26 + g) counts its weight four times, saturating. A character whose word allows no goal still
attacks: the word only makes the goals it names heavier. **Oddity against the plan of the slice:** the plan said a character whose word allows no goal never attacks; the
emulator shows that characters 1, 3, and 9 (word 0) attack as the others do.

A second draw picks the goal. With its lowest bit set the goal of the greatest weight is taken, the first of equals; where every weight is 0 the survey takes
the turn. Otherwise the weights are halved while their sum carries past a word, a number below the sum is formed from the draw (the sum times the draw, high
word), and the goal is the first whose running sum passes it; a sum of 0 hands the turn to the survey.

## The target

**Status:** confirmed. **Emulated:** two entries with the better one invalid, a list with only an invalid entry, ties, the player's own building, a building of
the types guard hut, watchtower, large castle, and castle, a site, a building of another type, a target with no land of the player's own near it, and a node that
holds no building.

The task takes the entry of the goal's list with the greatest mark (the first of equals) and clears its mark, valid or not. A list with no mark left ends the
task at its `RET`, with no survey. The entry is a target where its node is another player's land, holds a building object (the codes 2 to 4), and the
building is a finished, occupied military building at the enemy distance 3 with a node of the player's own among the 258 spiral entries from the seventh
round it. These are the survey's checks of an enemy building ([Computer survey](computer-survey.md#the-survey)), which the engine shares
(`ComputerOpponent.IsAttackTarget`). An entry that is no target goes on to the next best entry of the list.

**Oddity, stand-in:** where the node holds a building of another type, the original's loop does not go on with the next entry. It jumps into the middle of
its scan (`0x46c899`) with a counter that holds the object code, so it reads the entries of the next goal's list (or the words after the last list) and, where
none is better, takes a pointer into the map as the entry and clears its first word. The recording `target-not-military` and `target-site` end with no
attack, as the engine does. The engine does not read the next list and writes no map word: it goes on with the next entry of the list (ADR 0024).

The task then runs the ring searches of class 0 round the target (`0x478f2b` with the class byte `+0x101` cleared), which refill the player's counters, and the
scorer dispatch `0x4709c6`. The score the dispatch leaves is compared with the mark of the entry the task cleared, so the branch that would rescore the list
is never taken, and the engine does not run the dispatch.

## The knight count

**Status:** confirmed. **Emulated:** castles, many knights, morale, the character word `+0x190`, the player's strength, and a total too low.

`0x444780` counts the knights the player can send against the target ([The attack](military-attack.md#the-count-of-knights)): `AttackLaunch.OfferAt`. The
defenders are the knights inside the target: 2 to the power of each one's level, summed, doubled for a castle. Their weight shifted left by 14 and divided by the
player's morale (`+0x184`), times the character word `+0x190`, high word, at least 1, is the defenders' strength. The player's average knight is its strength
(`+0x11a`) times 16 over its knights of all levels; a player with no knight sends nothing. The count is the defenders' strength times 16 over the average
knight, plus 1. A count above the knights the player can send sends nothing; otherwise the task stores it and launches (`0x44ad82`). The original divides in 16
bits, which faults where a quotient passes a word; no game reaches it, so the engine sends nothing there (**stand-in**).

## In the engine

- `AttackTask` (`src/Application/`) runs the task as `OpponentTask` "attack" in the slots 4 and 12 (`ComputerExecutor.Of`, the parameter `attack`); `AttackPlan` holds the
  arithmetic. The count of knights comes from `AttackLaunch.OfferAt`. The command is `Attack` with the count as its value and the cause "attack".
- `RuleTables.AttackChances` (`AttackChanceTable`): the History Edition source reads the table at `0x46c240` after checking the load at `0x46c2b6`; the basic set
  states its own 17 words (`attackChances` in `world.jsonc`, stand-ins). A game with a computer player on tables with none is refused.
- The task writes no state of its own: it clears marks of the goal lists and refills the counters, which the digest mixes already.
- Replays of the original's runs that start without the settler supply leave player 0 out of the game in the original; the recordings of `aiattack` do not use the
  game's players, so they need no such setup.
