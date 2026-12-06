# The attack

This note records how the original sends knights against an enemy military building: the click that opens the attack window, the count of
knights the window offers, the window's buttons, the launch that picks the knights and sends them out, and the knights' walk to the target's
flag. The fight at the flag and the knights' return are not ported. Addresses and routine names are in the
[Program index](program-index.md#simulation). The settings that shape the pick (the attackers and the kept minimum of each line) are in
[Military settings](military-settings.md); the buildings and their knights are in [Military buildings](military-buildings.md).

**Emulated.** The offer, the window's buttons, the launch, the order the knights leave in, and the walk to the target's flag were run in the
emulator (ADR 0008) with the verb `attack:` of `tools/GhidraDump/EmulateMapStart.java`. It builds a castle, a second party's building as the
target, and the player's own military buildings with chosen knight levels, clicks the target's node, presses a button of the window, and runs
the passes after the launch. A routine that cannot run alone is named below.

## The click on an enemy building

**Status:** confirmed, **emulated**.

A click on a node that holds a building (inside the click handler `0x440c24`, the branch at `0x443cf0`) opens the attack window where the
building is a guard hut, a watchtower, a large castle, or a castle, it is occupied, and its enemy distance is 3 (the two low bits of its status
byte). Any other building, an empty one, and a node that holds none leave the window shut. The click also asks that a node of the player's own
lies near the building; at the enemy distance 3 another player's land lies in the building's first group, so the check holds for every target
the emulator reached, and the engine does not repeat it (**not ported**).

The click stores the target's building index in the player's block and runs the count of the knights the player can send (below). It then
sets the count the window opens with to the total found, at most 3 for a guard hut, 6 for a watchtower, 12 for a large castle, and 20 for a
castle. The engine holds the four caps and the reach below as a fact of the target type's catalog entry (`BuildingEntry.Attack`, INV-0014):
the History Edition's importer reads each cap from the instruction that loads it (`0x443e92`, `0x443ea5`, `0x443eb8`, `0x443ec4`) and the
reach from the compare that ends the count (`0x4448ed`). The basic set states `attack` with its own reach and offer for each type with a
`knightRoom`, both **stand-ins**, and refuses the key on any other type.

## The count of knights

**Status:** confirmed, **emulated** (the window words of the recordings: the groups, the total, and the offer).

The routine `0x444780` walks 32 rings of nodes around the clicked node. Ring r (counted from 0) is the ring of distance r + 1: it starts at the
node r + 1 steps east of the click and has six sides of r + 1 nodes each, walked south-west, west, north-west, north-east, east, and
south-east. A node is looked at before the step along its side. For each node the routine `0x444954` runs:

- The node must belong to the player and hold a building object. A building already listed is skipped, by its index (the list holds 64).
- The building type gives the base of its row in the kept table: guard hut 0, watchtower 5, large castle 10. The castle is no source and is not
  listed.
- A building whose status bit 5 is set is skipped.
- The building is listed. Its kept minimum is the table's entry at the base plus the kept step of the player's line for the building's enemy
  distance (the kept setting, [Military settings](military-settings.md)). The table is the one each type's room table holds
  (`BuildingEntry.OccupationRoom`), so the engine reads the minimum from the catalog. The knights inside above the minimum are added to the
  group of the ring: the rings 0 to 7, 8 to 15, 16 to 23, and 24 to 31 make the near, far, very far, and last groups.

The routine leaves the listed buildings in the order it found them, the number of them, the four group sums, and their total in the player's
block.

## The window's buttons

**Status:** confirmed (the routines), **emulated** (their effect on the count).

The window changes one count, the knights to send. The lowering button (`0x44ab85`) takes one off down to 0 and the raising button
(`0x44acdc`) adds one up to the total, never above 100. Four quick buttons (`0x44abba`, `0x44abef`, `0x44ac31`, `0x44ac80`) set the count to
the near group, the near and far groups, the first three groups, and the total. The Attack button (`0x44ad2b`) refuses a count of 0 and
otherwise runs the launch. A count above the offer the click opened with is thus possible: the raising button stops at the total, not at the
cap. The engine's command carries the count in its value and sends at most what the buildings can send.

## The launch

**Status:** confirmed, **emulated** (the recordings of weak, strong, kept minimums, a count below, at, and above the offer, the groups, and the
order of leaving).

The launch (`0x44ad82`) first checks that the target is still a military building, occupied, at the enemy distance 3. It then visits the listed
buildings in the order of the list and, for each, takes knights while the building has more inside than its kept minimum and the count is above
0:

- A building is skipped where its status bit 5 is set, where its node no longer belongs to the player, and where a settler of another player
  stands on its flag (south-east of it). A settler of the player's own on the flag does not stop it.
- The pick runs over the building's list of knights from its head, the newest. The weak attackers (the attackers setting 0) take the knight of
  the lowest level, the strong ones the knight of the highest level, each with a strict comparison, so a tie goes to the first knight met.
- The knight leaves the building's list, the building counts one knight fewer inside, and bit 0 of the target's flag word is set.
- The knight takes the vector from its building's node to the target's node, each part the short way round the map (a part at or above half the
  map's size has the size taken off), in its bytes 11 and 12. Its bytes 13 and 14 become 0 and its byte 15, the state it takes after the step
  out, 0x35. Its state becomes 0x41.

The castle's defenders setting plays no part: the first castle is no source.

## Leaving and walking

**Status:** confirmed, **emulated** (the states and the pass at which each is taken).

State 0x41 (`0x43de75`) is the step from the building's door onto its flag, south-east of it, as state 7 is: the knight waits the step out in
state 5 and takes up its next state, 0x35. Where a settler of another player stands on the flag the original turns the knight back inside
(**not ported**). In state 0x35 the knight walks the free walk along its vector, the walk of [Woodcutting](woodcutting.md#the-free-walk) behind
the check for a knight of another player (the fight, **not ported**). The vector is applied from the building's flag, so a vector from node to
node ends the walk on the target's flag.

When the vector is used up the knight takes state 0x34 (`0x43013b`), its bytes holding the used-up walk with the memory 8. The routine that ends
the walk is the generic free walk's arrival; the decompiled reading of that arrival names another state, and the emulator's run decides: 0x34.
The states that follow, the fight and the defenders that come out to meet it (from state 0x2c on), are the next slice's.

The walk home is a different walk: a knight that walks home holds state 0x35 with the purpose of walking home, and the engine routes by that
purpose, so an attacker and a knight walking home are never confused (`Attacks` and `Home`).

## What the engine does

`CommandKind.Attack` (10) carries the target's node and the count (`Command.Value`). The handler refuses, with no change, a node that is no
target, a count of none or no count, and an offer of no knight. `AttackLaunch` holds the count of the rings and the launch; the knights leave
in `LeavesToAttack` (0x41), walk in `KnightWalks` with the purpose `Attacks` (0x35), and stand in `AtEnemyFlag` (0x34) on the target's flag.
The view's Attack button and a click on an enemy building send the command; the readouts name the offer, the target under attack, and each
attacker's phase; the history holds `attack-launched`, `knight-sent-to-attack`, and `attacker-arrived`. The basic set draws a cross over an
attackable building; the History Edition's source draws none, because the original's sprite for it is **not recovered**.
