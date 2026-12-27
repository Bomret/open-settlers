# Computer flag roads

This note records the computer player's roads-and-flags task (`Ai_RoadsAndFlagsTask`, `0x469db4`, slots 7 and 15 of the
[rotation](computer-executor.md#the-rotation)) and the list of captured flags it works through. The road search and the flag
search it calls are in [Computer roads](computer-roads.md). Evidence: the program index rows of `0x469db4`, `0x430b9b`,
`0x46e00b`, `0x46a599`, `0x44b6e6`, and `0x4422c5`, and the emulator verb `roadtask` (`tools/GhidraDump/README.md`), whose
recording `src/Adapters.Tests/Computer/computer-flag-roads.txt` the tests of `FlagRoads` replay. The survey report of the plan named no
routine for this task. The role is read from the code.

## The captured list

**Status:** confirmed, except the start state of the list, which is a **stand-in**.

The player block holds a list of 8 entries from `+0x1bc`, each the column and the row of a node as two words. An entry whose
dword is negative is empty. A capture of a building by a knight (`Knight_CaptureBuilding`, `0x430469`) ends, after
`Territory_Update`, in the fragment `0x430b9b`. The code at `0x430b9b` tests bit 7 of byte 2 of the conqueror's block and no other bit: it
reads the byte, tests that one bit, and branches on the result. The emulator's capture of the guard hut at
14,6 by player 0 shows the effect, with bits 7 and 6 set or clear together: with both set, the first entry holds the position of the
hut's flag (15,7). With both clear, the list stays as it was (`capture-hut-computer` and `capture-hut-person` in
`src/Adapters.Tests/Military/computer-capture-list.txt`). The recordings do not separate bit 7 from bit 6. The player setup (`0x42055e`) sets bit 7 together with bit 6 for a player whose start
parameter byte is 1 to 11, so the bit is the mark of a computer player ([INV-0019](../invariants.md#inv-0019)). Where it is set the
fragment takes the position of the building's flag into the first empty entry. A full list drops the position. A person's capture
reaches the test and records nothing.

**Start state (stand-in):** no routine that sets the list when a game starts is located: the player setup `0x42055e` clears `+0x1b4`,
`+0x19a`, and `+0x1a0`, and the program index names no write of `+0x1bc` besides the capture fragment and the task. The engine starts
all 8 entries empty. The emulator verbs `capture` and `roadtask` write -1 into each entry before the run, which is the verbs' choice and
no recovered fact. Where the original's block starts zeroed, an entry reads as the node 0,0 and the first run of the task would work
through 8 of them. That is not confirmed either way.

## The task

**Status:** confirmed.

The task works on the entries in order, up to 8, and stops at the first empty one. A sweep budget of 1000 starts the run.

For an entry:

1. It looks for a flag of the player (the flag bit set and the owner the player's) in the rings around the entry's node, 16 rings
   at most. The walk of a ring starts at the node `ring` steps south-east of the entry and goes round in the directions north,
   north-west, west, south, south-east, and east, `ring` steps each, testing each node it reaches. It stops at the first flag.
   The entry's own node is not tested.
2. With no flag in reach the entry fails and takes 50 off the budget.
3. With a flag found in the first 8 rings (a distance of 8 or less) the task runs the road search (`0x46e00b`) from the
   entry's node. It uses these fresh words: mode 0, no limit, no threshold, refill 12, water road mode off.
4. With a flag found farther off, the task takes the node halfway to it (the difference on each axis taken the short way round
   the wrapped map and halved toward minus infinity) and walks the 37 nodes of the spiral around it, nearest first. For each it
   judges the node (`BuildSite_Evaluate`, `0x44b6e6`). The first node with node state 4 or more, site 1 or more, and bit 1 of the
   player's byte 3 clear gets a flag (`Flag_Place`, `0x4422c5`). The task then runs the road search from the entry, as in step 3,
   and the flag search (`0x46a599`) for the new flag. With no such node the entry fails as in step 2.
5. The entry is emptied whether it succeeded or failed.

An entry that got as far as a road search counts as done. When any entry is done the run ends. Otherwise:

- Where the census words of the waiting settlers of job 0 and job 21 add (16 bits) to less than 2, the task runs the survey
  (`0x474da3`) in place of the sweep and ends.
- Otherwise it sweeps the map. The cursor in `+0x1a0` names a node, counted row by row, and the sweep takes the budget plus 1
  nodes from it, wrapping at the end of the map. Each node that holds a flag of the player goes to the flag search. A search that
  built a road or found a storage (the word `+0x19e` is not `0xffff` afterward) ends the sweep by emptying the budget. A search that
  found neither takes 600 off the budget. A flag with six roads costs nothing. The cursor then names the node after the last one
  taken.

**Oddity:** the task ends after the first flag whose search reaches a storage, as a storage in reach gives `+0x19e` the value 0.
The engine does as the original does.

## In the engine

The task is `FlagRoads` in `src/Application/Transport/FlagRoads.cs`, built in `GameFactory` and handed to `ComputerExecutor.Of`. It sends
`PlaceFlag` and `BuildRoad` through the game's command sink (ADR 0024) and runs `ComputerRoads` for the searches. The captured list is
`CapturedFlags`, a field of `OpponentFields` with the sweep's cursor (held as the index of the node, as the engine holds no byte offset),
and `FightBehavior.Capture` fills it for a computer player. `GameDigest` mixes both.

Where the engine departs from the program:

- An entry whose node holds no flag of the player. The original does not test the entry's node. Its road search runs from the entry, and
  its commit (`0x46f7cb`) tests only the nodes of the path after the first, so it writes the road from a node with no flag and puts no flag
  there. The recording `computer-flag-roads-near-flagless` (entry 20,6 with no flag, own flags within 8 rings) shows it: no `place` line,
  and the commit writes the road at 20,6 (`20,6:0=00>10`, the flag bit `0x80` stays clear). A captured node can come to this state: the
  entry is the position of a flag at the capture and the task reads it in a later slot, after the flag was taken down or went to another
  player with the building. The engine sends the road as `BuildRoad` from the entry, and the command needs a flag of the player at the
  start (ADR 0024, INV-0020: the computer has no road rule a person lacks), so the road is refused. No flag is put on the entry. The
  entry still counts as done, the road search ends there, and the run ends. In the original the road then stands with no flag at its
  start node (what happens to it later is not recorded). In the engine no road is built, so the nodes along the path stay free. An
  entry whose flag belongs to another player ends the same way.
  `TheOriginalBuildsARoadFromACapturedNodeWithNoFlagAndTheEngineRefusesIt` and
  `ARoadFromAnEntryWhoseFlagBelongsToAnotherPlayerIsRefused` pin the engine's side.
- A `PlaceFlag` the rules refuse leaves the candidate node and the walk goes on with the next
(the original's placement cannot fail after its test), and the departures of [Computer roads](computer-roads.md#in-the-engine) hold.
