# The fight

This note records how the original settles a fight between two knights of different players: how a defender comes out of an attacked
building, the states of both knights from the first blow to the end, the draw that decides the winner and the draws that shape the blows,
the loss of the loser's weight, and what the two knights do afterwards. Addresses and routine names are in the
[Program index](program-index.md#simulation). The attack's launch and walk are in [The attack](military-attack.md); the player's strength,
counts of knights, and morale are in [Military gold](military-gold.md); the building's knights are in
[Military buildings](military-buildings.md).

**Emulated.** The fight was run in the emulator (ADR 0008) with the verb `fight:` of `tools/GhidraDump/EmulateMapStart.java`
(`tools/GhidraDump/emulate.py`). It sets up two knights of different players and runs the original's turn routine `0x42fc81` for them alone,
at the passes where the settler slice `0x42f3d9` gives them their turn (the pass whose phase is the slot modulo 16), so the generator's draws
are the fight's. The recordings are `src/Adapters.Tests/military-fight.txt`: every attacker level 0 to 4 against every defender level 0 to 4
at the morale word 0x0400 (low) and 0x2C00 (high), the attack at a building's flag (50 runs), four runs against a queue of defenders, and ten
free-walk meetings of two knights (the fixture's header says how to read a line). Each section's status names what the recordings hold. A rule
the recordings do not reach is marked **not emulated**: it was read from the program's instructions.

## Two ways a fight begins

**Status:** confirmed. **Emulated.**

- **At a building's flag.** An attacker arrives on the flag in state `0x34` (`0x43013b`, `Knight_ArriveAtFlag`). Where the building has
  knights in its list (the head, word `+0xa` of the building's item, is not 0), the attacker takes state `0x2c` with frame `0xa7` and timer
  `0xbf`, and a defender comes out (below). Where the list is empty the building is captured (a lead for the conquest slice, below).
- **In the field.** Two knights of different players that meet in state `0x35` fight (`0x435e5d`, `Knight_FreeWalk`). The routine tests
  the six neighbors of the node, one after the other; a neighbor in state `0x35` that belongs to another player starts a fight. The walker that
  found it takes state `0x36` (frame `0x63`, timer `0xff`) and keeps the neighbor's vector bytes in its own `+0xe` and `+0xf` and the
  value 1 in `+0xd`; the neighbor takes state `0x37` with the walker's slot in its link word (`+0xe`) and its direction in `+0xd`. A neighbor
  that is a knight in state 2 branches to `0x43628c`, which was **not read**.

## How a defender comes out

**Status:** confirmed. **Emulated** (the flag runs, three of them with a queue).

State `0x2c` (`0x43196a`, the attacker waits at the flag) tests the building again each turn: it must be a military building of the types
`0x2c`, `0x54`, `0x58`, or `0x60` of another player (the types are the building bytes of a guard hut, a watchtower, a large castle, and a
castle, in their state of occupation). With an empty list the attacker goes back to state `0x34` (frame `0xb3`, timer `0x7f`), which captures.
Otherwise:

1. Where bit 0 of the building's byte 12 is set, the routine clears it and posts a message (`0x431c31`, `Msg_Post`). The launch sets the
   bit (`0x44b27e`); this post is the only reader found. The bit sends no defender. (Slice 05's reading that it forbids a defence was a
   misreading.)
2. The attacker takes state `0x2d` (frame `0xa8`, timer 0).
3. The building's byte 8 goes down by `0xf` (the high nibble, a knight inside, falls by one and the low nibble, a knight outside, rises by one).
   The first castle (byte 8 `0xff`) lowers the player word `+0x18c` by 1 instead.
4. The **last** knight of the building's list (the one that joined first) is unlinked from it. The attacker's link word `+0xe` takes the
   defender's slot. The defender takes state `0x2e` with `0x2f` as its next state (`+0xf`).

The recordings with a queue show the order: with three defenders the last of the list comes out first, then the one before it.

State `0x2e` (`0x432003`) walks the defender onto the flag through state 5 and into state `0x2f` (`0x43216a`), where it stands (frame
`0x54`). State `0x2d` (`0x431ce2`) waits: while the defender is not in `0x2f` it runs the defender's turn; when the defender stands in `0x2f` the
attacker takes state `0x30` and the defender state `0x31`, and the resolution below runs (the code at `0x431d84`, inside the state-`0x2d`
routine).

## The resolution: who wins

**Status:** confirmed by reading and **emulated** (all 50 pairs).

The knight that runs the resolution (A, the attacker at a flag; the knight that takes state `0x3c` in the field) reads its opponent B through the
link word. For each knight the **level** is the job number minus `0x16` (byte 0, bits 2 to 6): jobs `0x16` to `0x1a` are the levels 0 to 4. The
**weight** of a level is 2 to the power of the level (the strength dword's unit, as in [Military gold](military-gold.md)).

1. The knight's **morale factor** m is the owner's player-block word `+0x184` (the morale step's result) where the owner of the node the
   knight stands on differs from the knight's owner, else the neutral value `0x1000`. Morale therefore counts for a knight on foreign land
   only; a defender on its own land fights at `0x1000`. This is the manual's rule that a defender's strength is constant and the motivation
   works for the attack (PDF pp. 87 and 88, printed 86 and 87).
2. The knight's **effective strength** is the high 16 bits of the 16-bit product `(0x400 << level) * m`.
3. Draw 1 from the game's generator (`Rng_StepSettler`, `0x44257a`, the same step as `0x466ade`; INV-0002): r is the new first word. With the sum S of the
   two effective strengths (16-bit), **A wins where the high 16 bits of S * r are below A's effective strength**, else B wins. A's chance is
   its share of the sum.
4. The loser's weight leaves the loser's player: the strength dword `+0x11a` falls by 2 to the power of the loser's level (`0x431fcd`) and the
   count word of the loser's level (`-0xe + 2 * level`) falls by 1 (`0x431fe7`). Both happen at the resolution, before the blows are shown. The
   other writer of the strength, `0x461bdf`, is in the takedown of a building (below).

At the morale 0x0400 an attacker of level L against a defender of level L on its land has the effective strengths 0x40 << L against 0x100 << L, a
chance of 1 in 5; at 0x2C00 the attacker's share is 11 in 15. The recordings pin the first draw of each pair. The manual says the strength
ratio must be 4 to 1 for a chance (PDF p. 87); the program gives a weaker side a chance in proportion to its share, never a certain loss, which
differs from the manual's wording (**inferred** that the wording is a rule of thumb).

## The blows

**Status:** the draws are **emulated**; the table's meaning is **inferred** from the code and the recordings.

After the winner is drawn, draw 2 selects (by `r & 0x70`) one of eight blow sequences at `0x43217f`, 16 entries each. An entry is a blow value
0 to 4; an entry with the top value set ends the sequence (the table is read from the program when a port needs the values).

The blow state (`0x30` for the attacker at a flag, `0x3c` in the field; both run `0x4321ff`) takes one blow value per turn. Each blow draws twice from
the generator and picks the pose frames from two tables: `0x432745` holds the number of choices for each blow value (10, 11, 14, 11, 10) and
`0x43274a` holds ten pose bytes whose nibbles are added to the frame bases `0x92` and `0x9c` of the two knights. A value is mirrored (4
minus the value) where the knight is the one that lost. The blow adds `0x48 + (r & 0x18)` to the timer, and the next blow follows while the
add does not carry. The sequence's end ends the blows. The blows only play out the result of draw 1: they decide when the fight ends, not who
wins. A port needs the number of draws each blow takes and their order to keep the generator in step (INV-0002); the frames can come from
the view.

## At the end at a flag

**Status:** confirmed, **emulated**.

- **The attacker wins** (the defender's weight is gone): the attacker takes state `0x32` (`0x43279b`) and the defender becomes a dying figure
  (job `0x1b`, frame `0x93` plus its level, timer `0xff`). State `0x32` frees the defender's slot, clears the link, and returns the attacker to
  state `0x2c` for the next defender. The building's byte 8 goes down by 1 (the sortie's knight is gone).
- **The defender wins:** it steps back into the building through state 4 with mode `0xff`, which enters through `Knight_Start` (`0x43d6e9`)
  and raises the byte 8 by `0xf` again. The attacker is the dying figure (job `0x1b`, frame `0x98` plus its level) in state `0x33`
  (`0x432857`), which clears its node word and frees the slot.
- With defenders left the next one comes out when the attacker is back in `0x2c` (above). With none left the attacker's state `0x34` captures.

## At the end in the field

**Status:** confirmed by reading, **emulated** (ten runs).

The walker W that found the neighbor N and N fight through these states (all runs reached them in this order):

| State | Routine | What it does |
| --- | --- | --- |
| `0x36` (W) | `0x4362ba` | Counts its timer down. |
| `0x37` (N) | `0x4362fc` | At the timer's end takes `0x38` (frame `0xa7`, timer plus `0xbf`). |
| `0x38` (N) | `0x43635a` | N takes `0x39` (frame `0xa8`) and W takes `0x3a`. The jump table at `0x436409` is a table of the six directions (8-byte entries indexed by byte `+0xd`; bodies at `0x4364b9` to `0x436679`). Each body moves W onto N's node, changes W's vector bytes by one, clears the node word W left, and sets W's step frame and time (the tail `0x4366a2`, the step times at `0x43f248`, `Settler_StepTimes`). |
| `0x3a` (W) | `0x4367ed` | At the timer's end takes `0x3b` (a stub, `0x43683a`). |
| `0x39` (N) | `0x436748` | Waits for W in `0x3b` (it runs W's turn meanwhile); then N takes `0x3c` and W `0x3d`, and the resolution runs. |
| `0x3c` (N) | `0x4321ff` | The blows, as state `0x30`. `0x3d` is the stub of `0x31`. |
| `0x3e` (N won) | `0x43683b` | After the loser's timer ends it frees the loser's slot, restores the vector bytes from W's saved bytes (`+0xb` is W's 1, `+0xc` W's `+0xe`, `+0xd` W's `+0xf`), and takes `0x40` (frame `0xb3`, timer `0x7f`). |
| `0x3f` (W won) | `0x43693d` | After the loser's timer ends it frees the loser, clears `+0xd` to `+0xf`, and takes `0x35` (frame `0xb3`). |
| `0x40` | `0x436a1a` | At the timer's end the knight with no vector left walks home (state `0x19`), else it clears `+0xf` and takes `0x35`. |

Where N loses in `0x3c`, the node word of N's node takes W's slot, W gets frame `0xb4` and timer 0, and N becomes the dying figure (state
`0x33`). Both knights keep their weight in the player's strength until the resolution lowers the loser's.

## What the winner does next

A winning defender at a flag goes back into its building (above). A winning attacker with defenders left stays in `0x2c` for the next. A
winner in the field walks on (`0x35`) or home (`0x19`) as the table says. A knight that fought keeps its level and gains nothing for the win.
**Inferred:** the program has no experience for fights; the recordings show every level unchanged at the end.

## Lead for the conquest (not read in full)

The capture at `0x43013b` (list empty) posts two messages (`0x4304c8`, `0x4304f6`). A castle (type `0x60`) is taken down (`0x430595`), and the
conqueror's player word `+0x15e` rises by 1 (a morale adjustment, [Military gold](military-gold.md#the-morale-step)). Any other
building changes hands: the flag's goods are released (`0x4305a9`), the owner counts move (`+0x116`, `+0x112`, the count word of the type), the
buildings on the second ring around it are taken down (`0x430719`), the roads of the building's flag are taken down (`0x430985`), and the
seven nodes around it take the new owner's bits (`0x430c5b` takes down the roads and flag on each). The building's byte 4 takes the owner
bits, its byte 8 becomes 1, and the attacker enters (state 4, mode `0xff`). `Territory_Update` (`0x430b61`) follows, then an entry of a list at
the player's `+0x1bc` where player byte 2 bit 7 is set (its purpose is unknown). The emulator run of the capture left the building standing
(type byte `0x2d` to `0x2c`, owner 0, byte 8 `0x10`, the attacker inside as state `0x46`). `Territory_Assign` runs the take-down `0x45ed5f` for a
node that changes owner (see [Territory](territory.md)); whether that take-down reaches the captured building itself was **not shown** beyond this
run. The branch for an own building is as the program index says.

The takedown loop at `0x461b22` to `0x461c3e` (in the neighborhood of `Building_Remove`, `0x4617fd`) sends a settler inside the building home (state
`0x1c`), and for each knight inside it lowers the strength dword (`0x461bdf`) by its weight and the count of its level by one and frees its
slot: a building taken down loses its knights. **Inferred** from reading; not emulated.

## Port notes

- Order of the draws in one resolution: draw 1 (the winner), draw 2 (the sequence), then two draws per blow (INV-0002). The recordings list
  every draw with the pass it falls at.
- The loss lowers the strength and the count at the resolution's pass; the figures fall later by their timers.
- A fight needs the knights' turns at their slots (slot modulo 16, as in the settler slice), not a step of its own.
- **Not emulated:** the state-2 knight branch at `0x43628c`, a fight with several knights meeting in one walk, the capture with a castle, the
  message codes, and any fight of a knight that is not at full health (the program has none).

## In the engine

`src/Application/FightBehavior.cs` holds the fight's handlers, `src/Domain/FightActivities.cs` the typed states (each cites its states and
addresses), and `src/Domain/FightBlows.cs` the blow tables. The importer reads the three tables into `RuleTables.FightBlows`
(`ProgramTablesImporter`); the basic set gives a marked **stand-in**. `src/Adapters.Tests/FightEmulatorTests.cs` replays the 64 scenarios of the
recordings and compares the winner, the bytes of both knights and the draws at each pass, and the counts. The engine takes the original's
draws in the original's order (INV-0002) and applies the loser's weight and count at the resolution to `PlayerBlocks.Strength` and
`KnightsAt`.

- A fight at a flag (states `0x2c` to `0x33`) and in the field (states `0x36` to `0x40`) are both ported. `FightStarted` is recorded on the knight
  that runs the resolution, `FightWon` on the winner at the end of the blows; both change no state.
- **Not ported:** the capture where an attacker that won finds the list empty (state `0x34` stays, the seam for the conquest), and the first
  castle's byte 8 value `0xff` in the defender's step back in.
- A defender that won steps back in through `Door { Defends: true }` and skips the first entry's effects, because the engine counts a building
  occupied by its list of knights where the original reads a bit that the sortie leaves set.
- A dying figure and a fight's finished slot: the figure is the unported job `0x1b`, and a slot freed by a fight is reused by the next settler
  and trimmed at the end of the table, as the building table does.
