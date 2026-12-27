# The attack

This note records how the original sends knights against an enemy military building. It covers the click that opens the attack window and the
count of knights the window offers. It covers the window's buttons and the launch that picks the knights and sends them out. It ends with
the knights' walk to the target's flag. The fight ([The fight](military-fight.md)) and the capture after it
([The capture](military-fight.md#the-capture)) are ported. The knights' return is ported too: an attacker with no fight or building left to
take goes home on state `0x19` (`GoHome` in `FightBehavior`), which takes the walk home of [Settlers](settlers.md#walking-home). Addresses and routine names are in the
[Program index](program-index.md#simulation). The settings that shape the pick (the attackers and the kept minimum of each line) are in
[Military settings](military-settings.md). The buildings and their knights are in [Military buildings](military-buildings.md).

**Emulated.** Part of the rules below were run in the emulator (ADR 0008) with the verb `attack:` of
`tools/GhidraDump/EmulateMapStart.java`. It builds a castle, a second party's building as the target, and the player's own military buildings
with chosen knight levels, clicks the target's node, presses a button of the window, and runs the passes after the launch. The recordings are
`src/Adapters.Tests/Military/attack-launches.txt`, and `AttackEmulatorTests` replays the engine against them (INV-0018). Each section's status names what
the recordings hold. A rule the recordings do not reach is marked **not emulated**: it was read from the program's instructions, and the
expected values of the engine's tests for it come from that reading, not from a run.

## The click on an enemy building

**Status:** confirmed. **Emulated:** a guard hut, a watchtower, and a large castle as the target open the window. A building at a distance
beyond the enemy distance 3 and a node with no building leave it shut. **Not emulated:** a castle as the target (the engine takes it as a target where its status bit 4 is set, which `AttackLaunch.RuleOf` reads as its occupied bit), an unoccupied target, and
the click on the player's own building (the verb opens the window there, because the ownership test lies before `0x443cf0`).

A click on a node that holds a building (inside the click handler `0x440c24`, the branch at `0x443cf0`) opens the attack window where the
building is a guard hut, a watchtower, a large castle, or a castle, it is occupied, and its enemy distance is 3 (the two low bits of its status
byte). Any other building, an empty one, and a node that holds none leave the window shut. The click also asks that a node of the player's own
lies near the building. At the enemy distance 3 another player's land lies in the building's first group, so the check holds for every target
the emulator reached, and the engine does not repeat it (**not ported**). The engine refuses the player's own building in
`AttackLaunch.RuleOf` (`AttackCommandTests`).

The click stores the target's building index in the player's block and runs the count of the knights the player can send (below). It then
sets the count the window opens with to the total found, at most 3 for a guard hut, 6 for a watchtower, 12 for a large castle, and 20 for a
castle. The recordings show the cap of 3 (a total of 6 opens the window with 3) and the totals below it. The caps of 6, 12, and 20 are
**not emulated**: they are read from the instruction that loads each (`0x443e92`, `0x443ea5`, `0x443eb8`, `0x443ec4`). The engine holds the
four caps and the reach below as a fact of the target type's catalog entry (`BuildingEntry.Attack`, INV-0014): the History Edition's importer
reads each cap from those instructions and the reach from the compare that ends the count (`0x4448ed`). The basic set states `attack` with its
own reach and offer for each type with a `knightRoom` and for the castle, both **stand-ins**, and refuses the key on any other type.

## The count of knights

**Status:** confirmed. **Emulated:** the window's words (the offer, the buildings listed, the four group sums, and the total) for guard huts
as sources, a watchtower and a large castle as the source, the kept steps 0, 2, and 4 of the front line, the mark of a building taken down (status bit 5),
a target beyond the near group, and the castle with and without defenders (no source in both). **Not emulated:** the kept steps 1 and 3 and
the kept steps of the lines other than the one next to the target.

The routine `0x444780` walks 32 rings of nodes around the clicked node. Ring r (counted from 0) is the ring of distance r + 1: it starts at the
node r + 1 steps east of the click and has six sides of r + 1 nodes each, walked south, west, north-west, north, east, and south-east (the
repository's direction names, [Roads](roads.md)). A node is looked at before the step along its side. For each node the routine `0x444954` runs:

- The node must belong to the player and hold a building object. A building already listed is skipped, by its index (the list holds 64).
- The building type gives the base of its row in the kept table: guard hut 0, watchtower 5, large castle 10. The castle is no source and is not
  listed.
- A building whose status bit 5 is set is skipped. The test is at `0x444954`, in the dump. The bit is the mark of a building that is taken down ([Removal](removal.md)).
- The building is listed. Its kept minimum is the table's entry at the base plus the kept step of the player's line for the building's enemy
  distance (the kept setting, [Military settings](military-settings.md)). The table is the one each type's room table holds
  (`BuildingEntry.OccupationRoom`), so the engine reads the minimum from the catalog. The knights inside above the minimum are added to the
  group of the ring: the rings 0 to 7, 8 to 15, 16 to 23, and 24 to 31 make the near, far, very far, and last groups.

The routine leaves the listed buildings in the order it found them, the number of them, the four group sums, and their total in the player's
block.

## The window's buttons

**Status:** confirmed (the routines). **Emulated:** the lowering and the raising button, the raising one up to the total, above the cap of the
offer. **Not emulated:** the four quick buttons and the refusal of a count of 0.

The window changes one count, the knights to send. The lowering button (`0x44ab85`) takes one off down to 0 and the raising button
(`0x44acdc`) adds one up to the total, never above 100. Four quick buttons (`0x44abba`, `0x44abef`, `0x44ac31`, `0x44ac80`) set the count to
the near group, the near and far groups, the first three groups, and the total. The Attack button (`0x44ad2b`) refuses a count of 0 and
otherwise runs the launch. A count above the offer the click opened with is thus possible: the raising button stops at the total, not at the
cap. The engine's command carries the count in its value and sends at most what the buildings can send.

## The launch

**Status:** confirmed. **Emulated:** the weak and the strong attackers, the kept minimums 0, 2, and 4, a count below, at, and above the offer,
the order of visiting several buildings, the head of the first building going on a tie, a building being taken down (bit 5 set) skipped, a settler of
another player on a flag skipping its building, the vector and the bytes of each knight sent, and the knights inside after the launch (the
buildings' knight levels from the head of the list, the weak ones leaving first). **Not emulated:** a building whose node the player lost, a
settler of the player's own on the flag, and the bit 0 of the target's flag word.

The launch (`0x44ad82`) first checks that the target is still a military building, occupied, at the enemy distance 3. It then visits the listed
buildings in the order of the list and, for each, takes knights while the building has more inside than its kept minimum and the count is above
0:

- A building is skipped where its status bit 5 is set, where its node no longer belongs to the player, and where a settler of another player
  stands on its flag (south-east of it). A settler of the player's own on the flag does not stop it (**not emulated**: the recordings hold none;
the engine's `AttackCommandTests` pin the case).
- The pick runs over the building's list of knights from its head, the newest. The weak attackers (the attackers setting 0) take the knight of
  the lowest level, the strong ones the knight of the highest level, each with a strict comparison, so a tie goes to the first knight met.
- The knight leaves the building's list, the building counts one knight fewer inside, and bit 0 of the target's flag word is set.
- The knight takes the vector from its building's node to the target's node, each part the short way round the map (a part at or above half the
  map's size has the size taken off), in its bytes 11 and 12. Its bytes 13 and 14 become 0 and its byte 15, the state it takes after the step
  out, 0x35. Its state becomes 0x41.

The castle's defenders setting plays no part: the first castle is no source.

## Leaving and walking

**Status:** confirmed. **Emulated:** one knight from a guard hut at (6,6) to a target at (14,6): the states 0x41, 0x05, 0x35, and 0x34
at the sampled passes of the recording (state 0x41 at pass 0, 0x05 at passes 8 and 24, 0x35 from pass 41 to 387, 0x34 at pass 404). The
recording samples every 16 or 17 passes (a sample after pass n is taken after n + 1 passes), so a state's first pass lies between two
samples. The recording's turns of the knight come every 16 or 17 passes, alternating, so "the pass of its slot modulo 16" alone, which gives a fixed
16, does not fit it. A settler's turn at the pass of its slot modulo 16 is **inferred** from one scenario (the recording's slot 25 acts at pass 9, the
engine's slot 11 at pass 11), and the alternation is observed, not explained: the recording and the engine, whose knights stand in other slots,
differ by a few passes, which `AttackEmulatorTests` accounts for. **Not emulated:** the knight turned back by a
settler of another player on the flag, and the walk of several knights.

State 0x41 (`0x43de75`) is the step from the building's door onto its flag, south-east of it, as state 7 is. The knight
waits the step out in state 5 and takes up its next state, 0x35. Where a settler of another player stands on the flag
the original turns the knight back inside (**not ported**, **not emulated**). In state 0x35 the knight walks the free
walk along its vector. That is the walk of [Woodcutting](woodcutting.md#the-walk) behind the check for a knight of
another player (the fight, [The fight](military-fight.md)). The vector is applied from the building's flag, so a vector
from node to node ends the walk on the target's flag.

When the vector is used up the knight takes state 0x34 (`0x43013b`), its bytes holding the used-up walk with the memory 8. The routine that ends
the walk is the generic free walk's arrival. The decompiled reading of that arrival names another state, and the emulator's run decides: 0x34.
The states that follow, the fight and the defenders that come out to meet it (from state 0x2c on), are in [The fight](military-fight.md).

The walk home is a different walk: a knight that walks home holds state 0x35 with the purpose of walking home, and the engine routes by that
purpose, so an attacker and a knight walking home are never confused (`Attacks` and `Home`).

## What the engine does

`CommandKind.Attack` (10) carries the target's node and the count (`Command.Value`). The handler refuses, with no change, a node that is no
target, a count of none or no count, and an offer of no knight. `AttackLaunch` holds the count of the rings and the launch. The knights leave
in `LeavesToAttack` (0x41), walk in `KnightWalks` with the purpose `Attacks` (0x35), and stand in `AtEnemyFlag` (0x34) on the target's flag.
The view's Attack button and a click on an enemy building send the command. The readouts name the offer, the target under attack, and each
attacker's phase; the history holds `attack-launched`, `knight-sent-to-attack`, and `attacker-arrived`. The view draws the cross over a building
that `AttackLaunch.RuleOf` accepts as a target, that is, one whose catalog entry states an attack (INV-0014) and that is occupied, finished,
and at the enemy distance 3 (below).

## The cross

**Status:** confirmed (the drawing routines), **inferred** (that the thick mark at distance 3 is the original's attack marker).

The original has no sprite of its own for an attack marker. The routine `Building_Draw` (`0x44e329`) draws the flag mark of an occupied military
building through the stubs `Building_DrawGuardHut` (`0x44ec2f`), `Building_DrawWatchtower` (`0x44f5dd`), and `Building_DrawLargeCastle`
(`0x44f6b0`): the object 182 plus 4 times the enemy distance plus the clock's phase, entries 502 to 517. At the enemy distance 3 that mark is
the thick cross the install's sprites show, and it is the distance the attack needs, so the cross and the window's condition coincide. The
manual says the same: an enemy building within reach of the player's knights is marked by a thick cross on its flag
(`THE SETTLERS - Manual-EN.pdf`, pp. 61-62). The search covered the building
draw routine, `Render_DrawFlag` (`0x44db26`) and its stubs, and the three stubs above. No other call draws a marker over a building. The
Install test `TheFlagMarkOfDistance3HasMoreDarkPixelsThanThatOfDistance0AndTheSourceDrawsNoCrossOfItsOwn` compares the distance-3 mark with the
distance-0 mark of the install; it does not pin the entries that the mark draws.

The engine draws the cross from the catalog's `attack` fact. The History Edition's source resolves it to the distance-3 flag mark
(`DistanceMarkDraw`); the basic set draws its own cross (**stand-in**).
