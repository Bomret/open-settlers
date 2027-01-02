# Computer survey

This note records the computer opponent's survey (`Ai_UpdatePlayer`, `0x474da3`) as far as the engine ports it: the counters that the survey fills for a
node, the ring searches that fill them, the goal lists, the attack scorers, and the goal conditions (`Ai_ChooseGoal`, `0x47619e`). The node sampling
is the last section, "The survey". The site-list pruning task (`0x46bab8`) is in [Computer executor](computer-executor.md#the-pruning-task). Evidence: the program index rows of `0x474da3`, `0x475244`
to `0x47895d`, and `0x478f2b` to `0x479ade`, and the emulator verbs `search`, `actions`, `choose`, and `update` (`tools/GhidraDump/emulate.py`).

## The counters

**Status:** confirmed.

A computer player's block holds four arrays of 44 words (88 bytes each) one after the other from `+0x1dc` to `+0x33b`. A search adds to a counter of
the first array by the counter's byte offset, so an offset past the first array's end reaches the next array. The first array holds the sum over every
ring of a search. The other three hold a copy of the sum after the first rings, which the survey reads as how much lies near the node. The counters
the searches name (byte offsets in the array):

| Offset | Counts |
| --- | --- |
| `0`, `2`, `4` | nodes the player owns, nobody owns, another player owns |
| `6`, `8` | nodes of plain-land terrain (codes 4 to 7), of mountain terrain (codes 11 to 14) |
| `0xa` | nodes with the water mark (bit 7 of the object byte), and, from `0xa` up by 2 for each building type 0 to 31, nodes with that building |
| `0x3e` | nodes of terrain `0x55` with an object the table counts nowhere |
| `0x4a` | nodes with a road; from `0x4a` up by 2 for each deposit type 1 to 7, nodes with that deposit |
| any other | the offset the object counter table names for the object on the node |

## The object counter table

**Status:** confirmed. `Ai_ObjectCounters` (`0x479213`) holds one byte for each object code 0 to 127. A byte 1 to 127 is the offset of the counter that
the object adds to; 0 counts nothing for the object. A byte with bit 7 set sends the search to the type of the building the node links to. The
History Edition source reads the table from the program, the basic set states its own invented values (**stand-in**), and a set that states none is
refused at load (`RuleTables.ObjectCounters`). A game on tables with none is refused when a computer player is set up. The basic set's values are **stand-in**, but
the goals read fixed offsets, so it counts the flag at `0x54` (the original's table holds 84 for the flag code, read at `0x479213`), the trees at `0x3c`, and the stone heaps at `0x40`,
where the goals 2 and 4 and the goals that keep clear of trees read them. The offset `0xa + 2 × n` is the counter of the building type n (1 to 24), so the basic set counts no object there
(`0x30` and `0x34` are the toolmaker's and the watchtower's, and `0x38` is the gold smelter's); `TheBasicSetCountsEveryTreeAtTheOffsetTheTreeGoalReadsAndEveryStoneHeapAtTheStoneGoalsOffset` and
`TheBasicSetCountsNoObjectOnTheCounterOfABuildingType` pin them.
The goal 11's need counts the knights waiting in the castle and the pairs of sword and shield left in its stock, so the basic set's start stock holds swords and
shields beyond the first settlers' and the castle's defenders (`content/basic/rules/goods.jsonc`, **stand-in**).

## The ring searches

**Status:** confirmed by the emulator (the verb `search`: 18 runs on a map of 32 by 32 nodes with every node random, for each site class from three nodes,
one at each side of the seam).

`Ai_RunSearches` (`0x478f2b`) clears the first array and runs the searches of the site class of the player's node (player block `+0x101`; a value other
than 1 to 5 runs class 0's). A search walks rings round the node: ring k holds 6 k nodes. It starts one step south-east of where the ring before started
and goes north, north-west, west, south, south-east, and east, k steps each. Every node adds the weight of its ring, 18 for ring 1 and one less for each
ring further out. The walk wraps at the map's edges. The classes run these stages (rings in the stage, search, array the sum is then copied to):

| Class | Stages |
| --- | --- |
| 0, no site | 2, `Ai_RingScanFinished`, 3; 2, same, 2; 2, same, 1; 3, same, none. The player's own owner bits are the node's own owner. |
| 1, flag | `Ai_RingScanFlag` only |
| 2, mine | 1, `Ai_RingScanBuiltPlain`, 3; 3, same, 2; 8, same, 1 |
| 3, small | 3, `Ai_RingScanBuilt`, 3; 4, same, 2; 5, `Ai_RingScanBuiltPlain`, 1 |
| 4, large | as 3, then 6 rings of `Ai_RingScanOwners` |
| 5, castle | `Ai_RingScanFull`: 3, 4, 5, and 6 rings, with copies to 3, 2, and 1 after the first three |

The copies are the steps `0x479a9a`, `0x479abc`, and `0x479ade`. The program index had them as searches. A class that makes fewer copies leaves the
other arrays as they were. Every search first adds the node's owner: the player's own, nobody's, or another player's. They differ in what else a node adds:

- `Ai_RingScanFull` (`0x479293`): the object (the table's counter, the water mark, or the terrain `0x55` count), the deposit of the node (the three
  high bits of the byte of the node's second record), and the terrain.
- `Ai_RingScanBuilt` (`0x479403`) and `Ai_RingScanBuiltPlain` (`0x47958c`): the object, the building's type for an object the table sends to its building,
  and a road. The first also counts terrain `0x55` for an object the table counts nowhere.
- `Ai_RingScanOwners` (`0x4796f1`): the owner only.
- `Ai_RingScanFinished` (`0x47978c`): the object and the building's type, no road, and no building that is a site.
- The flag class (`0x4798e0`) tests the terrain byte of the node and of its north-west and north neighbors, unless the node's low nibble is 8 to 10 (the
  test is skipped). The terrain suits a flag when the node's byte has none of the bits `0xc0` and the north-west byte has none of the bits `0xcc` and the
  north byte none of `0xc0`; or when the node's byte has one of `0xc0`, the north-west byte has one of `0xc0` and one of `0x0c`, and the north byte has one
  of `0xc0`. Where it suits, the obstacle counter takes 100 and no ring is walked. Where it does not, the counter takes `0xffff` and three rings add owners,
  water marks, and roads. Where the test is skipped the three rings run and the counter keeps its word.

**Oddities:** the flag class's counter wraps past `0xffff` as the rings add to it. A building whose type the original numbers 26 and up adds to a
counter that another count also uses (the building at offset `0xa + 2 × 26` is the offset `0x3e`).

## The goal lists

**Status:** confirmed by the emulator (the verb `actions`).

A computer player's block holds from `+0x434` the goal lists: 35 goals, each a list of 8 entries of 6 bytes, a word score and the dword
`(y << 16) | x` of a node (`Ai_RecordGoal`, `0x476529`). Goal 0 is the flag, goals 1 to 24 are the building types that carry the original's codes 1 to
24, goal 25 is the geologist, and goals 26 to 34 are the attack goals. The lists start zeroed, so an entry that holds no site has the score 0 and the
node `(0, 0)`.

Recording a score for the goal and the node at `+0xfc`, `+0xfe` of the block walks the 8 entries once. The walk keeps the entry with the least score,
the later one where scores tie, and stops at the first entry whose node equals the node. Such an entry takes the score at once, even one lower than its
own. Where no entry holds the node, the score replaces the least entry unless it is lower than that entry's score.

**Oddities:** a record for the node `(0, 0)` matches the first empty entry, since empty entries hold that node. A score of 0 is a valid record where
the caller records it.

## The attack scorers

**Status:** confirmed by the emulator (the verb `actions`: 4 runs, 12 to 14 nodes each, among them the map's corners and edges, and a map with every node
empty).

`Ai_RunActions` (`0x4754b0`) runs nine scorers in a row for the node of an enemy military building, after the ring searches of class 0, and records the
score of each for the goal 26 to 34 that it names, when the score is above 0 (the scorer's last instruction tests the score word). The scorers share a
running 32-bit product. A multiplication takes the low word of the product and a 16-bit factor, and the result's two halves swap, so the next step
multiplies by the high word of the last product: the score is the high word, which is the previous product's fraction scaled by the factor over 65536.
The counters are read over the four arrays as `((a3 * 2 + a2) * 2 + a1) * 2 + a0` for a byte offset, called a weighted counter here. All sums wrap at 16
bits.

`Ai_EvaluateAction` (`0x475244`) starts the product at `0xffffffff` and multiplies it by these factors, the second to fourth being complements
(`~` of a clamped count, shifted):

| Counters | Clamp | Shift | Then |
| --- | --- | --- | --- |
| array 2: `((c36 + c3a) * 2 + c34) * 2 + c20` | `0xc7` | 8 | complement |
| array 1: the same sum | `0x15d` | 7 | complement |
| array 0: the same sum | `0x257` | 6 | complement |
| weighted `0x1e` | `0x8b` | 7 | plus `0xb9ff` |
| array 0 word 0 (the player's own nodes in all rings) | `0x383` | 6 | plus `0x1eff` |

The offsets `0x20`, `0x34`, `0x36`, and `0x3a` count the buildings of the types 11, 21, 22, and 24 (`0xa` plus 2 for each type), the military types.

Each scorer adds weighted counters, clamps the sum, shifts it, adds a constant, and multiplies the product by the result. The goals, the offsets
added, the clamp, the shift, and the constant:

| Goal | Offsets | Clamp | Shift | Plus | Evaluator first |
| --- | --- | --- | --- | --- | --- |
| `0x1a` (`0x47556e`) | `0x16 0x18 0x2e 0x32` | `0xc7` | 8 | `0x37ff` | yes |
| `0x1b` (`0x4756ed`) | `0x16 0x18 0x2e 0x30 0xe 0x1c 0x2c` | `0x18f` | 7 | `0x37ff` | yes |
| `0x1c` (`0x475950`) | `0x16 0x1a 0x38` | `0xc7` | 8 | `0x37ff` | no |
| `0x1d` (`0x475a7e`) | `0xc 0x22 0x24 0x26 0x28 0x2a` | `0x18f` | 7 | `0x37ff` | yes |
| `0x1e` (`0x475c95`) | `0xe 0x12 0x1c 0x14` | `0xc7` | 8 | `0x37ff` | yes |
| `0x1f` (`0x475e14`) | `0x42 0x1a` | `0x7c` | 9 | `0x5ff` | yes |
| `0x20` (`0x475ef6`) | `0x44 0x18` | `0xf9` | 8 | `0x5ff` | yes |
| `0x21` (`0x475fd5`) | `0x46 0x16` | `0x1f3` | 7 | `0x5ff` | yes |
| `0x22` (`0x4760b4`) | `0x48 0x14`, and the plain word `0x40` of array 2 | `0xf9` | 8 | `0x5ff` | yes |

**Oddities:** the gold scorer (`0x475950`) skips the evaluator and starts from the score the industry scorer left, so it scores 0, and records nothing, where
the industry score is 0. Where the sampling finds no enemy building the scorers do not run; run on a node with nothing around it they still record scores
(the emulator's empty map), so the empty list is the sampling's doing.

## The goal conditions

**Status:** confirmed by the emulator (the verb `choose`: 43 runs, with the ring searches of every site class on random, empty, and own-land maps, and with
the counters filled directly).

`Ai_ChooseGoal` (`0x47619e`) takes the goal mask in a register (bit k asks for the goal k, 0 to 25) and walks the goals in order. For each goal whose bit is
set it calls the goal's condition (`Ai_GoalCondition00` to `Ai_GoalCondition25`, `0x476af1` to `0x47895d`, in the program index) and records the score
the condition leaves in the node's list through `Ai_RecordGoal` where the condition's flags say so. The goal mask is the caller's (the survey computes it
from the site class and the player's settings). The engine takes it as a parameter.

A condition is a product of factors over the counters of the four arrays. A factor is a counter (or a sum of counters, each array weighted by shifts) clamped
to a limit, shifted left, and either added to a constant or complemented. The product starts at `0xffffffff` and multiplies as the attack scorers do (the
low word times the 16-bit factor, the halves swapped), so the score is the high word. Three sets of factors are shared (`Ai_GoalFactorsOne`, `0x47661b`;
`Ai_GoalFactorsTwo`, `0x476862`; `Ai_GoalFactorsThree`, `0x4769ed`), each called by the conditions the program index lists.

Where a condition records:

- Goals 0 to 4 and 9 to 25 test the score word after the last factor: a score of 0 records nothing.
- Goals 5 to 8 (`0x477073`, `0x477114`, `0x4771b5`, `0x477256`) return straight after the last multiplication, so they test the whole 32-bit product: a
  product that is not 0 with a high word of 0 records the score 0, which marks the node as scored. (The earlier notes' "the early exit of goal 1 records
  score 0" is wrong: its exit at `0x476b8c` leaves the score word 0, which records nothing.)
- Goal 0, the flag (`0x476af1`), is no product: it scores `0x9c40` where no other node is near and the road counter is 0, `0x88b8` where the road counter
  is `0xffff`, the counter at `0xa` is at least 12, and the word at player `+0x368` or at `+0x3ac` is not 0, and nothing otherwise.
- Goal 1 (`0x476b6b`) gives up where the third array's counter at `0xa` is below `0x50`. It subtracts `0x50` from it before the clamp.
- Goals 4, 10, and 11 set the whole product to 0 where a counter says so (`0x477010`, `0x47758a`, `0x477795`), and the later factors multiply that 0.
- Goal 24, the castle (`0x47895d`), picks its last factors by the player's start stock level at `+0x162`: below 8 three (`0x478ddd` to `0x478e76`), from 8
  to 14 two (`0x478ebf`, `0x478f04`), from 15 none (`0x478d97`, `0x478da7`).

**Oddities:** the geologist's condition (`0x478823`) clamps a sum to `0x18` where it reaches `0xff`, not to `0xfe` (`0x478916`). `Ai_GoalFactorsOne` shifts the
register `+0x14` left by 2 (`0x476626`). `Ai_RunSearches` tells the classes 3 and 2 by the byte of that register and the classes 4, 1, and 5 by its word
(`0x479011` to `0x479040`), and stores only its low byte (`0x47900e`), so a high byte that an earlier routine left there makes the class 4, 1, or 5 run
the searches of class 0. The emulator shows it: a second run of class 1 in one launch ran class 0's searches, because the first left the register's
high byte non-zero. The survey leaves it zero: before it calls `Ai_RunSearches` it stores the shift of the row (the word at `+0x30` of the game state, 6 on
the maps of 32 columns, plus 2) in the register's low word (`0x474f17`, `0x4751a3`), which overwrites the high byte, and the stored class replaces
only the low byte. The engine therefore runs the class the survey names. The emulator confirms it: the scenario `survey-size1-own-char9-r14` starts every
call with the register at `0xffffffff` and leaves the lists and the draws of the scenario that starts it at 0.

The goal conditions read three fields of the player block: the words at `+0x368` and `+0x3ac` (the flag condition; the census task `0x474265` writes them) and the start stock level at `+0x162`. They are the opponent's own state
(`OpponentFields`). The words start at 0. **Confirmed:** the player setup `0x42055e` stores the second byte of the player's start parameters (`+0x1d6 + 4 × player + 1`)
at `+0x162`, for every player in the game, and nothing else writes it before the castle's placement reads it (`Castle_Place`, `0x442704`; [Castle](castle.md#the-start-stock)).
The engine takes it from the setup (`PlayerSetup.StockLevel`, 0 to 49) into `OpponentFields.StartStock` of each computer player. **Stand-in:** where the setup names no
level, the computer player takes the game's level (`GameFactory`'s `stockLevel`, from `--stock` or the layout's seed). The same level sets the goods of the player's castle. The reason is that the original has one byte for both the castle's goods and goal condition 24 (`0x478d97`: below 8 the factors of the first group, 8 to 14 the second, 15 and more none). So the opponent scores the castle that holds those goods. A layout's castle can name its own goods (a **stand-in** of [Layouts](layouts.md#the-castles-goods)). The opponent then still takes the level the castle's `stockLevel` names, or else the game's. So goal 24 weighs it as a castle of that level. The characters of a computer player do not reach the goal conditions: they read counters and these three fields only.

## In the engine

- `ObjectCounterTable` (`src/Domain/World/`) and `RuleTables.ObjectCounters`: the History Edition source reads the table (`ProgramTablesImporter.ObjectCounters`,
  which refuses a program whose search routine loads another address). The basic set states it in `content/basic/rules/world.jsonc`.
- `OpponentCounters` and `RingSearches` (`src/Application/Computer/`) hold the arrays and run the searches over the map and the building table. A building's type
  is the low five bits of the number the original gives its stable type (`OpponentNumbering`, so the counters read no original code of the catalog and the basic
  set plays the same). A building of a type the original lacks counts nothing, since the original has no such type (**departure**). The original's table holds even offsets only, and the engine's counters are words, so an odd offset is not ported.
- `src/Application.Tests/Computer/ring-searches.txt` holds the emulator's runs and `RingSearchesTests` replays them.
- `GoalLists` (`src/Application/Computer/`) holds the 35 lists of a computer player (`PlayerBlocks.GoalsOf`) and records as `Ai_RecordGoal` does. The goals the survey scores are
  the flag, the geologist, and the building goals 1 to 24 for which the content set has the stable type that the goal's number names (`ComputerOpponent`'s goal set, `OpponentNumbering`). A goal
  no type names is no goal, so no list ever holds an entry for a type the original lacks (**departure**: the original has all 24 types). The opponent selects by stable types on both
  content sets: a catalog entry's original code plays no part. The goal lists enter the game digest of a game with a computer player only.
- `AttackScorers.Run` (`src/Application/Computer/`) runs the nine scorers for a node; `src/Application.Tests/Computer/attack-scorers.txt` holds the emulator's runs and
  `AttackScorersTests` replays them.
- `GoalChoice.Run` (`src/Application/Computer/`) runs the goal conditions for the goals of a mask and records through `GoalLists.Record`. Each condition is
  a method of `GoalConditions` that carries the address of each factor. A goal number is the original's. `OpponentFields` (`PlayerBlocks.FieldsOf`) holds the three
  block fields the conditions read. `src/Application.Tests/Computer/goal-choice.txt` holds the emulator's runs (the counters and the lists) and `GoalChoiceTests`
  replays them.

## The survey

**Status:** confirmed by the emulator (the verb `update`: nine scenarios of 12 to 60 calls of the whole `Ai_UpdatePlayer`, on maps of the sizes 1 to 3 and for the characters 1, 2, 3, 4, 5, 6, 7, 9, and 11, with
the nodes, the evaluator's verdict, byte 3 of the block, the generator words after each call, the counter arrays, and the goal lists 0 to 34).

`Ai_UpdatePlayer` (`0x474da3`) is called for the player `phase & 3` by `Ai_PhaseUpdate` (`0x429580`) where the player's byte 2 holds bits 7 and 6 (the
test of a computer player, INV-0019). `Sim_StepPhase` (`0x4291c2`) skips the whole per-player update while the flag table's count (`Table70_Count`,
`+0x25e`, the table's high-water mark) is 50 or more (`0x42920e` to `0x429221`). The count holds the dummy that the game's start puts in the table's first slot (`0x421530`). So it is 50 once 49 slots are
in use up to the last flag. The free slots between them count too. The executor's own calls of the survey lie outside that check, so they go on at any count
([Computer executor](computer-executor.md#the-executor)). The engine's table holds no dummy. `MainPass` adds it to `FlagTable.Count` and skips the survey of
the phases 0 to 31 at the same count.

The survey tries `8 * (width / 32) * (height / 32)` nodes (the word at `+0x21c`, shifted left by 3, `0x474da6` to `0x474db6`). For each it draws twice
(`Rng_Step`, `0x466ade`): the first draw is the high word and the second the low word of a 32-bit number, which is masked to the offsets of record A of the
nodes (`0x474e0d` to `0x474e17`). The node's column is the offset's bits 2 and up, its row the bits from `log2(width) + 3` up. The survey ends at the
first node that passes one of the two branches below, and does nothing for a node that passes neither. The owner a free node must have is the player's
(its number plus 4) where byte 2 bit 0 of the block (the castle bit) is set, and nobody's before (`0x474dc5` to `0x474de8`).

**A free node of the player's own land** (`0x474e37`): the node's object has class 0 (the size table's byte, `+0xc8`) and its flag byte holds no road bit.
The build-site evaluator is then entered at `0x44b63a`, which judges the node from `0x44ba52` ([Build sites](build-sites.md)). The survey goes on where the node
state is 5 or more and the site is not 0. The goal mask is the table at `0x475230` by site class (1 to 5: `0x1`, `0x20001e0`, `0x8a1e`, `0xfffe1e`, `0x1000000`),
with the goals 11, 21, and 22 taken out where bit 0 of byte 3 of the block is set (`0x474fa9`) and the goal 0 where bit 1 is (`0x474fc4`). The node goes to `+0xfc`,
`+0xfe`, `Ai_RunSearches` runs for the site class, and `Ai_ChooseGoal` for the mask.

Byte 3 holds two bits that the evaluator writes: bit 1 is set when the evaluator starts and cleared at `0x44bb91` where no node of the first ring holds a
flag, so it stays set where the judgment ended earlier. Bit 0 is written only where the judgment reaches `0x44bf01` (plain land all round the node): set where a
node of the second ring holds a building of type 11, 21, 22, or 24, cleared otherwise. A judgment that ends earlier leaves the bit as the last judgment left it.
The type test there ignores the construction bit of the type byte (`& 0x7c`). The engine keeps the byte as `OpponentFields.SiteBits`, which the evaluator takes
as an optional argument. A person's placement hands none and sees no change.

**An enemy node** (`0x475015`): the node's owner is another player's (the owner bits' high bit is set), the object is a building (codes 2 to 4), the building the node
links to is of type 11, 21, 22, or 24 with the construction bit clear (`& 0xfc`), and its status byte holds the occupied bit and the enemy distance 3
(`& 0x13 == 0x13`, `0x4750e0` to `0x4750f1`), and a node of the player's own land lies within 258 entries of the spiral table, counted from the 7th, round the
building (`0x47510a` to `0x47516d`; the original adds the building's own offset). The program's table holds after its entry 258 the six rotations of
the seed (9, 0), where the engine's spiral formula gives (9, 8): the entries 259 to 264 are read from the program (the emulator's verb `offsets`). The survey
then clears the site class, runs `Ai_RunSearches` for class 0 and `Ai_RunActions`.

**Oddities:** a node that fails the evaluator's conditions after the evaluator ran still ends only that try. The evaluator's byte 3 writes stay. A free node of
class 0 in the evaluator (no site) never passes, so the survey never runs the class 0 searches for a free node. The attack lists stay empty until a try reaches an
enemy node, which needs no own free node to pass first, so a player with free land seldom reaches one (the scenario `survey-size3-enemy` gives every node of the
player's land a road).

## The survey in the engine

`ComputerOpponent.Survey(player)` (`src/Application/Computer/`) is the survey; `GameFactory` sets it as `MainPass.Survey` for a game with a computer player. It returns the
node it scored round, or null. `OpponentFields` holds the counters (`Counters`) and byte 3 (`SiteBits`). Both enter the game digest of a computer player.
`src/Application.Tests/Computer/computer-survey.txt` holds the emulator's runs and `ComputerSurveyTests` replays them: the nodes, the generator words after every call,
byte 3, the counters, and the goal lists 0 to 34 match. `GameFactory` refuses a game with a computer player whose rule tables hold no object counter table
(`RuleTables.ObjectCounters`), as it refuses one with no character tables. No recording holds a whole game, so `ComputerSurveyInGameTests` compares the survey of a seeded
game made by the factory (its draws after each pass, its counters and its goal lists after the first cycle of 32 passes) with `ComputerOpponent.Survey` run on the same world from the
same generator state, with and without player 1's castle (a game whose castle stands runs the first two surveys, since the castle's settlers draw from the sixth pass on, and its goal lists
fill), and checks that the setup's start stock level, or the game's where the setup names none, reaches `OpponentFields.StartStock`. A content-set building type the original lacks has no goal (`ComputerOpponent`'s goal set), and the evaluator's
and the survey's building tests count it as no military building, so no goal list ever holds an entry for it
(`ABuildingTypeTheOriginalLacksNeverEntersAGoalListThroughTheSurvey`). A stable type whose entry has no original code does
(`ABuildingTypeOfTheOriginalWithNoOriginalCodeEntersAGoalListThroughTheSurvey`, `ComputerOpponentLayoutTests`). The site-list pruning task (`0x46bab8`) is ported ([Computer executor](computer-executor.md)).
