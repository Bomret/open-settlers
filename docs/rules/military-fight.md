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
are the fight's. The recordings are `src/Adapters.Tests/Military/military-fight.txt`: every attacker level 0 to 4 against every defender level 0 to 4
at the morale word 0x0400 (low) and 0x2C00 (high), the attack at a building's flag (50 runs), four runs against a queue of defenders, and ten
free-walk meetings of two knights (the fixture's header says how to read a line). Each section's status names what the recordings hold. A rule
the recordings do not reach is marked **not emulated**: it was read from the program's instructions.

## Two ways a fight begins

**Status:** confirmed. **Emulated.**

- **At a building's flag.** An attacker arrives on the flag in state `0x34` (`0x43013b`, `Knight_ArriveAtFlag`). Where the building has
  knights in its list (the head, word `+0xa` of the building's item, is not 0), the attacker takes state `0x2c` with frame `0xa7` and timer
  `0xbf`, and a defender comes out (below). Where the list is empty the building is captured ([The capture](#the-capture)).
- **In the field.** Two knights of different players that meet in state `0x35` fight (`0x435e5d`, `Knight_FreeWalk`). The routine tests
  the six neighbors of the node, one after the other; a neighbor in state `0x35` that belongs to another player starts a fight. The walker that
  found it takes state `0x36` (frame `0x63`, timer `0xff`) and keeps the neighbor's vector bytes in its own `+0xe` and `+0xf` and the
  value 1 in `+0xd`; the neighbor takes state `0x37` with the walker's slot in its link word (`+0xe`) and its direction in `+0xd`. A neighbor
  that is a knight in state 2 branches to `0x43628c`: the look ends and the walk goes on ([The races](#the-races)).

## How a defender comes out

**Status:** confirmed. **Emulated** (the flag runs, three of them with a queue).

State `0x2c` (`0x43196a`, the attacker waits at the flag) tests the building again each turn: it must be a military building of the types
`0x2c`, `0x54`, `0x58`, or `0x60` of another player (the types are the building bytes of a guard hut, a watchtower, a large castle, and a
castle, in their state of occupation). With an empty list the attacker goes back to state `0x34` (frame `0xb3`, timer `0x7f`), which captures.
Otherwise:

1. Where bit 0 of the building's byte 12 is set (the building is under attack), the routine clears it (`0x431aa4` tests it, `0x431ac3` to
   `0x431ad0` clear it) and posts a message (`0x431c31`, `Msg_Post`). The launch sets the bit (`0x44b27e`). This state is the only place found
   that reads or clears it, so the bit stays set from the launch until the first attacker that reaches the flag of a building with a knight
   left. A building captured by an attacker that finds the list empty keeps it, and so does the one whose attackers all fall before any arrives.
   The bit sends no defender. (Slice 05's reading that it forbids a defence was a misreading.) **Confirmed** by reading the code at those
   addresses; `AttackCommandTests.TheAttackersArrivalAtAFlagOfABuildingWithKnightsClearsItsUnderAttackFlag` pins the engine to it
   (`Building.UnderAttack`). The message is not ported.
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
  state `0x2c` for the next defender. The engine frees the slot only while it still holds the dying figure and leaves a settler that took
  the slot alone (**inferred**: no address checks it and no recording reaches the case). The building's byte 8 goes down by 1 (the sortie's knight is gone).
  The first castle's byte 8 (`0xff`) stays (`0x432388`): its player's `+0x18c` fell when the defender came out.
- **The defender wins:** it steps back into the building through state 4 with mode `0xff`, which enters through `Knight_Start` (`0x43d6e9`)
  and raises the byte 8 by `0xf` again. A defender of the first castle goes back to the head of the castle's list in state `0x4b`, and its
  player's `+0x18c` rises by 1 ([Military buildings](military-buildings.md#the-knights-arrival)); **confirmed** by reading, not emulated. The attacker is the dying figure (job `0x1b`, frame `0x98` plus its level) in state `0x33`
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
| `0x3e` (N won) | `0x43683b` | After the loser's timer ends it frees the loser's slot (the engine only while the slot still holds the dying figure, **inferred**), restores the vector bytes from W's saved bytes (`+0xb` is W's 1, `+0xc` W's `+0xe`, `+0xd` W's `+0xf`), and takes `0x40` (frame `0xb3`, timer `0x7f`). |
| `0x3f` (W won) | `0x43693d` | After the loser's timer ends it frees the loser (the engine only while the slot still holds the dying figure, **inferred**), clears `+0xd` to `+0xf`, and takes `0x35` (frame `0xb3`). |
| `0x40` | `0x436a1a` | At the timer's end the knight with no vector left walks home (state `0x19`), else it clears `+0xf` and takes `0x35`. |

Where N loses in `0x3c`, the node word of N's node takes W's slot, W gets frame `0xb4` and timer 0, and N becomes the dying figure (state
`0x33`). Both knights keep their weight in the player's strength until the resolution lowers the loser's.

## What the winner does next

A winning defender at a flag goes back into its building (above). A winning attacker with defenders left stays in `0x2c` for the next. A
winner in the field walks on (`0x35`) or home (`0x19`) as the table says. A knight that fought keeps its level and gains nothing for the win.
**Inferred:** the program has no experience for fights; the recordings show every level unchanged at the end.

## The capture

**Status:** confirmed by reading `Knight_ArriveAtFlag` (`0x43013b`) and **emulated** with the verb `capture:` of
`tools/GhidraDump/EmulateMapStart.java` (recordings in `src/Adapters.Tests/Military/military-capture.txt`; the fixture's header says how to read a
line). The verb starts the attack's world, cuts the target's list of knights, places attackers on the flag in state `0x34` (or a few nodes west
in state `0x35`, so they arrive later), and runs only the attackers' turns at their slots.

**The test at the flag.** After its timer ends the attacker looks at the building north-west of the flag. The node must hold a building (object
code 2 to 4) that is not marked for take-down and is one of the four military types (guard hut, watchtower, large castle, castle). Any other
node sends the attacker home (state `0x19`, mode 0, timer 0, `0x43044e`). **Emulated** with a burning target (`capture-burn`).

**Two owners, list not empty:** the attacker calls a defender out, as above. **Two owners, list empty:** the capture below.

**The building of the attacker's own player** (`0x43028d`, **emulated** by `capture-own`, `capture-own-full`). A castle sends the attacker home. The
room is 3 for a guard hut, 6 for a watchtower, and 12 for a large castle; where the high nibble of byte 8 (knights inside) plus the low
nibble (knights on the way) reaches it, the attacker goes home. Else it reinforces: byte 8 rises by 1, the attacker takes the building's node, and
it steps in (frame `0x28` plus the height difference, state 4, mode `0xff`, the door's time scaled by the door speed); `Knight_Start` enters it.

**The capture** (`0x430469` onward):

1. Two messages go through `Msg_Post` (`0x431c31`): to the building's old owner the code of the attacker's player shifted by 5 plus 2 with
   the building's node as the position (`0x4304c8`), and to the attacker's player the same shift plus 3 with the attacker's node, the flag
   (`0x4304f6`). `Msg_Post` sets bit 3 of the player's byte 2 and writes the code and position into one of 64 slots of the player (codes at
   `+0x1df4`, positions at `+0x1e34`). The recordings read `msg0=3:<flag>` and `msg1=2:<building>` and bit 3 of both players' byte 2 set.
2. **A castle** (`0x60`): the attacker's timer becomes 0, the conqueror's `+0x15e` rises by 1 (the morale adjustment, [Military
   gold](military-gold.md#the-morale-step)), and `Building_Remove` (`0x4617fd`) takes the castle down. The attacker stays in state `0x34` with
   timer 0; at its next turn the castle burns, so it takes the walk home of the building of its own player or of a node with no building
   (state `0x19`, mode 0). `Building_Remove` runs the territory update for a castle always (a hut type runs it only with knights inside), takes the
   storage branch (the castle's item freed, [Storehouse](storehouse.md#the-take-down)), and leaves byte 5 bit 4 set. It takes the worker branch only
   where byte 5 bit 6 is set: bit 3 of the owner's byte 3 (set at the castle's placement, read by no routine of the dump) is cleared, the owner's
   `+0x15e` falls by 1, the building's word `+10` becomes `0x1fff` (the burn then counts down from it), and the settler the owner's word `+0x16e`
   names (the castle's first settler, job 4, written at `0x442fd4`; 0 names none) loses its job bits and takes state `0x19` where it holds its node,
   else `0x1c`. `capture-castle` stood the castle with bit 6 clear (the owner's `+0x15e` stays 0) and `capture-castle-worker` with it set (`+0x15e` -1,
   morale `0001`, a burn of 356 passes). The conqueror's castle (building 1) is a site in both recordings (byte 4 `0xE0`, bit 7 under construction, progress word `+0xc` 0), and its first
   settler (job 4, slot 0) builds it during the burn: its stamps in `set=` (`0x16B0`, `0x1838`) less the units the word rose by (`0x5800` and `0x11C00` shifted right 7)
   give 5632 in both, 32 units after the clock of the capture (`down rng=`, `clock=5600`). The word ends at `0x5800` with byte 4 `0xE0` in `capture-castle` (the castle is still a
   site, so its handler sums no gold) and wraps to `0x1C00` with byte 4 `0x60` in `capture-castle-worker` (the castle stands, its handler sums the 2 gold, `g=0.0.2`, `gt=2`). Both replay in `CaptureEmulatorTests`, which stands
   the castle as the engine's placement gives it (a site) and runs the burn as the recording does: the engine's capture comes at another pass than the recording's, so the castle's settler (job 4), the conqueror's knights,
   and the escaping settlers stand dormant until the burn's first pass, the attacker and the owner's castle settler (the recording's second party has none) stand dormant for good (the recording's attacker has walked home alone for 695 passes and stands away from the
   castle), and at the burn's first pass the engine takes the recording's clock (`clock=5600` of `down rng=`), phase (700 passes from phase 0 leave 700 mod 33 = 7, and the burn's last pass runs phase 0), generator (`down rng=`: `3C8D,FEC4,AAC3`),
   the heights and objects of the 17 by 17 nodes around the castle (`down heights=` and `down objects=`, which decide the escapers' walk and the search for a node to walk to), and the second party's settlers in the slots of the recording (32 on). It compares: the freed and
   the escaping settlers, both players' strength and knight counts at the burn's last pass (the promotion of one of the conqueror's knights in `capture-castle-worker`, 3 to 4 strength and `3.0.0.0.0` to `2.1.0.0.0`, is a draw of
   `CastleRoster.KnightIdle` that the replay reproduces: the generator moves at the same 28 passes as the original's, 0 to 355), both adjustments, both
   morale words, the castle bit, the castle's item, the castle's occupied bit, its flag's storage mark (read from the recording's `flag=` line), the change of the
   game's gold total, both players' weight counters (`w=`: the owner's falls by the castle's 20, 29 to 9; the harness points the state's word `+0xdc` at
   `Building_Weights`), both players' gold sums and gold total, the conqueror's castle (byte 4 and the high byte of its progress, `burned` passes after its settler stands by), the morale words (the engine's share `+0x5a` is 0 where the players' setup is left out,
   as the recordings' `m=` shows), both players'
   owned nodes, and every building's owner, burn mark, byte 8, enemy distance, and gold. **Not replayed:** the line `burned` and the bytes of `set=` (the escaped settlers' states at the end are not compared),
   `world=` (the engine holds no node bytes), `tc=` (0.0.0 at the start and the end of both recordings), `b2=` and the lines `msg0=` and `msg1=` (bit 3 of
   the player's byte 2 is `Msg_Post`'s, and the engine posts no message, `FightBehavior.CaptureCastle`), byte 0 of the conqueror's flag 1 (`00>0C`, `00>84`: a
   field of the flag item that the engine does not hold, [Item tables](item-tables.md)), and the flag bytes `0x34`, `0x36`, and `0x37` of the castle's flag
   (the goods of its request words, which the engine does not hold). The castle's own settler sent
   home (`+0x16e`) is in no recording (the owner's word names no job-4 settler); `CastleFallsTests` pins it in a made-up world. The owner's land is lost with the castle: a storehouse of the
   owner stands on only where an occupied military building of the owner still claims its nodes ([Territory](territory.md)).
3. **Any other type:** the flag's goods are released (`Flag_ReleaseGoods`, `0x4312ed`); each owner's `+0x116` and `+0x112` move by the
   building's weight (the table byte at `0x41e615`, `0x4305c8` to `0x430661`, [The weight counter](computer-executor.md#the-weight-counter)) and 7, and each owner's count of that type moves by 1 (the old owner's falls to 65535 where it held 0, as
   the mission's placement does not count its huts); every building on the second ring, 12 nodes, is taken down with `Building_Remove`
   whoever owns it (`0x430719`); the seven nodes of the building (its flag south-east, then south-west, west, the node, east, north-east,
   north-west) take the conqueror's owner bits; the roads and a flag on the five nodes other than the flag and the building are taken
   down (`0x430c5b`); the flag's owner bits change; the roads that leave the flag are taken down by their direction bits (`0x430985`); the
   attacker's node link is cleared and it takes the building's node; the building's byte 4 takes the conqueror's owner bits and byte 8
   becomes 1. The attacker takes state 4, mode `0xff`. `Territory_Update` (`0x45e375`) runs for the building. Where player byte 2 bit 7 is set (the computer
   mark, [INV-0019](../invariants.md#inv-0019); the code at `0x430b9b` tests that bit, and the capture recordings of `computer-capture-list.txt` show the effect) an entry with the flag's position joins a list at `+0x1bc` (`0x430b9b`, [Computer flag roads](computer-flag-roads.md#the-captured-list)). The engine's capture fills the list for a computer player.
4. The building stays standing with its flag. The recordings show the owner bits 1 to 0, byte 5 `0x10` (occupied, distance 0), byte 8 `0x10`
   after the attacker's entry, the list head the attacker's slot, the flag's owner bits changed, the conqueror's owned count up by what the
   other player lost (217 to 407 and 190 to 0 in `capture-hut`), and every building's enemy distance 0. Strength and counts of knights, the gold
   total of the game, and `+0x15e` (outside the castle) stay.

**What a captured building does.** The new owner's settings drive its handler, so it asks the new owner's castle for knights at its enemy
distance (**not emulated**: the verb runs no building handler, and the castle's stock of knights was empty). Its gold stays in byte 9 and counts for
the new owner where byte 5 bit 6 (the worker inside) is set (`capture-gold`, `capture-gold-worker`; without the bit the handler's tail does not
count it). Only a castle's take-down loses gold; a hut's does not. The building's knights sent home are the takedown's (the loop of
`0x461b22` to `0x461c3e` is the castle branch of `Building_Remove`: it acts on settlers on the castle's node in state 1 or `0xf` and
lowers the strength at `0x461bdf`; it is not the knight-list loop of a hut, which sends each knight home with no loss; **emulated** by `capture-castle`, which runs the capture to the end of the burn, [Storehouse](storehouse.md#the-take-down)).

**Does the update take the captured building down?** No. The capture writes the owner bits of the building's seven nodes before the update,
so `Territory_Assign` finds them the conqueror's and leaves them; where the other player's claim still outweighs the conqueror's on those nodes the
update would take the building down again. An idle building of the second party (its list cut and its occupied bit clear) on the lost land is
taken down by the update's pass `0x45ed5f` (`capture-lost`: byte 5 `0x23`, the countdown word `0x7ff`). A ring-2 building of the second party,
occupied or not, is burn-marked and its owner's count of the type falls by 1 more (`capture-ring`); its knights keep their counts.

### The races

| Race | What the program does | Evidence |
| --- | --- | --- |
| An attacker arrives after the building was captured | It finds the building its own player's: with room it reinforces (byte 8 plus 1, state 4, mode `0xff`), without room it goes home (`0x19`, then the walk home). The late attackers of `capture-spare` enter one by one, the fourth finds no room (byte 8 ends `0x30`) | emulated (`capture-spare`) |
| An attacker arrives at a burning building (marked for take-down) | State `0x19`, mode 0, timer 0; nothing else changes | emulated (`capture-burn`) |
| An attacker arrives at a building that became its own party's | The own-building branch above | emulated (`capture-own`, `capture-own-full`) |
| An attacker whose home is lost | Its walk home does not read the home: the walks of `capture-home` (home razed before pass 100) and `capture-home-kept` are identical, and the razed home gets the burn mark and its byte 8 low nibble goes to 0. Nothing else differs | emulated, but alone it checks only what the verb sees; the engine ports the walk home, which reads no home building |
| A second attacker while a fight is in progress | It waits in state `0x35` mode 0 on the flag's neighbor node until the flag is free (the walk's node test), reaches state `0x34` and takes `0x2c`. In `capture-second` the first attacker lost, the defender returned inside (mode `0xff`), the second attacker called it out, fought and lost; both attackers' strength is gone | emulated (`capture-second`) |
| The state-2 knight branch at `0x43628c` | The look at the six neighbors ends when a neighbor is another player's knight in state 2 (a knight on the road or in the door's step); the walk goes on with no fight. No verb reaches state 2 in a free walk | read only, **not emulated** |
| Every knight counted once | A fight lowers strength and counts at the resolution (above); the capture lowers none; the attacker that enters is the same knight and is not counted again. A castle's take-down loop lowers strength for knights of the castle only | emulated (counts in every recording) |

**Cases that cannot run alone:** the first castle's byte 8 value `0xff` and a capture of a castle by an attacker that arrives while the castle's
defenders (state `0x4b`) stand inside are not reachable by the verb. The capture's effect on the
building's request for knights, and the messages' effect on the game view, are **not emulated**.

## Drawing the fight

A knight in a fight is drawn as any settler is: the view pass builds a record from the settler's frame and the time left of its step
(`Settler_BuildRecord` at `0x43f537`), and the job's figure handler turns the figure byte of the frame's sequence into the sprite. The fight adds
one thing to the walk: where the frames lie and which add a figure byte takes.

**Emulated.** The `draw:` verb with the verbs `fight` and `attack` (`tools/GhidraDump/README.md`) runs the view pass's settler draw over the
passes of a fight and records each settler's sprite entries and positions. The recordings are `src/Import.HistoryEdition.Tests/fight-draws.txt`: seven
fights at a flag (attacker and defender levels 0 to 4, the defender in state `0x31`) and in the field (the walker and the neighbor), each from the
walk to the flag through the call of the defender, the blows, the dying figure, and the winner's step through the door.

- **The adds of a knight's figure handler** (`Knight_FigureLevel0` at `0x4404ab`, one handler for each level): a figure byte below `0x80` takes
  the level's walk add, one from `0x80` below `0xc0` the level's fight add after the sound call (`Knight_FightSound` at `0x440611`), one from `0xc0`
  the level's high add. The fight frames of the knight's own blows and its stance use the first two bands; the bytes from `0xc0` of the frames
  `0x9d` to `0xa6` are the dying-and-hit frames of the stub states. **Status:** confirmed by the recordings.
- **The dying figure** is the job `0x1b` (the loser keeps its state, `0x31` or `0x33`, with the job byte `0x6c`): its handler (`Knight_FigureDying` at
  `0x4405aa`) adds one constant to every figure byte, whatever the knight's level. The frames are the loser's `0x93` or `0x98` plus its level, as
  the fight sets them. **Status:** confirmed by the recordings. The dying figure takes the view pass's extra turn each pass in every state.
- **Which states have a record.** The attacker at the flag (`0x2c` to `0x30`, `0x32`, `0x34`) and the knights of a meeting in the field have a
  record of their own. The defender that steps out of the building (state `0x2e`, frame 0) has none. The defender in the stub `0x31` and the walker in
  the stub `0x3d` have none of their own either: the blow state of the other knight builds their record through the opponent entry of the record
  builder (`0x43f551`, finished at `0x4408ed`), and the stubs take no view turn, so the time left of that record is the timer as it stands,
  not the timer run down by the clock. **Status:** confirmed by the recordings.
- **One pass without a record.** A defender that won takes up the step through its door (state 4) in the other knight's turn, after its own turn of
  that pass; the view pass draws nothing for it until the next pass. **Status:** confirmed by the recordings; the engine, whose settlers take one turn
  each pass, has no such gap, and the replay leaves that settler out for that pass.
- **Not ported:** the hit effect (a second figure of the frames `0x92` to `0x9b`, words from `0xc6`, kept in a list at the view's `+0x1aa`) and
  the sound of `Knight_FightSound`. **Inferred:** the knights' walk (state `0x35`) and the step from the door (state `0x41`) are drawn as the other
  walkers are, with the frame and the time left they hold; no recording reaches them, the `attack` verb's passes before the launch draw no settler.
- The engine draws a knight in these states the same way: each fight activity is a drawn activity (`Activity.IsDrawn`) except the defender's step
  out, and the stubs take no extra view turn (`Settler.TakesEveryPassTurn`, which is true for the dying figure).

## Port notes

- Order of the draws in one resolution: draw 1 (the winner), draw 2 (the sequence), then two draws per blow (INV-0002). The recordings list
  every draw with the pass it falls at.
- The loss lowers the strength and the count at the resolution's pass; the figures fall later by their timers.
- A fight needs the knights' turns at their slots (slot modulo 16, as in the settler slice), not a step of its own.
- **Not emulated:** the state-2 knight branch at `0x43628c`, a fight with several knights meeting in one walk, and any fight of a knight that
  is not at full health (the program has none).

## In the engine

`src/Application/Military/FightBehavior.cs` holds the fight's handlers, `src/Domain/Military/FightActivities.cs` the typed states (each cites its states and
addresses), and `src/Domain/Military/FightBlows.cs` the blow tables. The importer reads the three tables into `RuleTables.FightBlows`
(`ProgramTablesImporter`); the basic set gives a marked **stand-in**. `src/Adapters.Tests/Military/FightEmulatorTests.cs` replays the 64 scenarios of the
recordings and compares the winner, the bytes of both knights and the draws at each pass, and the counts. The engine takes the original's
draws in the original's order (INV-0002) and applies the loser's weight and count at the resolution to `PlayerBlocks.Strength` and
`KnightsAt`.

- A fight at a flag (states `0x2c` to `0x33`) and in the field (states `0x36` to `0x40`) are both ported. `FightStarted` is recorded on the knight
  that runs the resolution, `FightWon` on the winner at the end of the blows; both change no state.
- **The capture** is `FightBehavior.AtFlag` (the branches of the test at the flag), `FightBehavior.Capture`, `Removal.HandOver` (the goods, the ring
  of two, the roads, the flag's owner, which becomes the conqueror's player as "the flag's owner bits change" does (`0x430985` neighborhood), and
  the flag's roads), and `Territory.HandOver` (the seven nodes and the blind counts, then `Territory.Update` and
  `ScanEnemyDistance`). The building's owner is `Building.Player`, which is writable. The attacker goes in through `Door { IntoBuilding: true }` (state 4,
  mode `0xff`), as a defender that won steps back in. `src/Adapters.Tests/Military/CaptureEmulatorTests.cs` replays sixteen recordings (hut, tower, large
  castle, own, own with a full list, burning, spare attackers, lost land, ring, home razed, home kept, second attacker, gold, gold with the worker, castle, castle with the worker) and
  compares each building's owner, burn mark, occupied bit, enemy distance, gold and byte 8, both players' owned nodes, which attackers end inside, and,
  for the two gold recordings, the game's gold total of both players after the passes of the whole simulation. The staging places the second party's
  buildings in the list's order with their knights, clears the object the generated map holds on a node (the mission start does not judge the node), and
  places the home building of player 0 once the castle stands. `CaptureLogicTests.cs` holds the ring of two, the event, the counts, the new owner's
  request for knights, and the first entry of a reinforcement in made-up worlds, and in a world of two parties the capture by player 1 of
  player 0's hut (the building, its flag, and its land read player 1; the geologist test
  `AGeologistPlayer1SendsToTheCapturedHutsFlagLeavesPlayer1sCastle` fails with the flag left at player 0), the attacker of player 1 that
  takes player 0's castle with no defender down (the conqueror's adjustment rises), the attacker that calls out the castle's first defender, and the defender that wins and
  stands in the castle again. The castle (`capture-castle`, `capture-castle-worker`, recorded to the end of its burn) replays in `CaptureEmulatorTests` and `CastleFallsTests`; the castle's defence is replayed by no recording.
- **Events and readouts:** `Captured` is recorded on the building after the hand-over, naming the old and the new owner; the building's readout
  names `player` live, and the digest mixes the owner, the occupied bit, and byte 8.
- **The arrival** of a knight at the flag clears its timer (`0x43858f`), so the attacker acts at its next turn; the first port left the timer of the last
  step (up to a full word).
- **The castle's defence:** `FightBehavior.AtFlag` and `FightBehavior.Calls` take the castle as one of the four types. Where the building is the
  castle, `Calls` lowers `PlayerBlocks.Defenders` in place of the building's count of knights on the way, `FightBehavior.Finish` leaves the
  castle's counts alone when the attacker wins, and `KnightRules.EnterCastle` takes a defender that won back as a castle defender and raises
  `PlayerBlocks.Defenders`.
- **Not ported:** the messages (`Msg_Post`), the owner's type count word and the owned nodes' adjustment of 7 (`+0x112`;
  the engine derives the node count; the weight `+0x116` moves, [The weight counter](computer-executor.md#the-weight-counter)). The state-2 knight branch is ported in part: the look ends on a knight of another player in a `Walks` activity (slice 06, part B).
- `Building.Occupied` is a stored flag, set at the first knight's entry (`KnightRules.Start`), at a layout's or a roster's placement of knights
  (`Garrison`, `CastleRoster`), and at a capture, and cleared by the take-down, as the original's bit 4 of byte 5. A defender out in a fight and an
  attacker on its way in leave it set, so the building keeps its claim and a defender that won is no first entry. `FightEmulatorTests` compares the
  bit at every pass.
- A dying figure and a fight's finished slot: the figure is the unported job `0x1b`, and a slot freed by a fight is reused by the next settler
  and trimmed at the end of the table, as the building table does.
- **Drawing:** the History Edition source picks each fight figure from the frame alone (`KnightLook`, `SettlerFigureTables.Pick`, the adds in
  `RuleTables.FightFigureAdds`); `FightDrawTests` and `src/Launch.Tests/SettlerDrawTests.cs` replay `fight-draws.txt`. The basic set draws three
  **stand-in** frames made by `tools/basic-art.py` (`settler/knight/fights`, `settler/knight/defends`, `settler/knight/dying`): one for every blow and
  level, the two knights of a node on its two sides.
