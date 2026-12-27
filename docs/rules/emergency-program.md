# The emergency program

Every player of the game runs a small program that watches the castle's planks and stones while the first
buildings go up. It starts with the castle's placement, sets flags in the player block's byte `+0x163` when the
castle runs out of planks or stones, and ends once a first woodcutter, sawmill, and stonecutter stand. While its
flags are set the building pass, the digger's request, the toolmaker, and the mines act differently. A few rules of
the game's own pass run for computer players alone. Evidence: the program index rows of `0x42abed`, `0x42abac`,
`0x42d55f`, `0x442704`, `0x449a63`, `0x462ad5`, `0x43dae0`, `0x428a75`, and the emulator verbs `warn`,
`sitepass`, `toolmaker`, `granite`, `mineempty`, and `makesettlers` (`tools/GhidraDump/README.md`), whose
recording is `src/Application.Tests/Computer/emergency-program.txt`.

## The fields

**Status:** confirmed.

The player block holds, from `+0x163`, four things. The first is the flag byte. The second is the planks and the stones the castle's placement set aside
(the bytes `+0x164` and `+0x165`). The third is the slots of the first woodcutter, sawmill, and stonecutter (the words
`+0x166`, `+0x168`, `+0x16a`). The fourth is a timer (the word `+0x16c`). The flag byte's bits:

| Bit | Meaning |
|---|---|
| 0 | The program is over (or never started). Set by the player setup for a player in the game. |
| 1 | Plank emergency: the castle holds no plank. |
| 2 | Stone emergency: the castle holds no stone. |
| 3, 4, 5 | The first woodcutter, sawmill, and stonecutter are ready. |
| 6 | The restriction: set with the first emergency, cleared when the program ends. |

The castle's placement (`Castle_Place`, `0x442704`) takes 7 planks and 2 stones off the start stock, stores them as
the owed goods, clears bits 0 to 5 (the program is on; bit 6 stays), and zeroes the slots and the timer. A player
that is not in the game (bit 6 of byte 2 clear) never runs the program.

**Engine rule (stand-in):** the engine's castle command (`PlaceCastleHandler`) sets the 7 planks and 2 stones aside only where it takes them off the
start stock. A command that names its own stock (`Command.Stock`, used by layouts and tests) takes none off, so it sets none aside and the program
owes the castle nothing. The original always places its castle from the start stock, so it has no such case.

## The first three sites

**Status:** confirmed.

`Building_Place` (`0x449a63`) notes the slot of a woodcutter, sawmill, or stonecutter site in its word, where the
word is 0 and bit 0 is clear. The take-down of a building (`0x462ad5`, from `Building_Remove`) clears a word that
names the removed building's slot. The slot 0 is the castle's.

## The player check

**Status:** confirmed, emulated.

`Player_CheckWarnings` (`0x42abed`, run for the four blocks by `0x42abac`) runs in the phase 32 routine, after the
morale and the settler caps and before the castle's hand-out of goods. It returns for a player not in the game and
where bit 0 is set. Otherwise, in order:

The castle is the item whose slot the player block's word `+0x108` holds (the mini world of the harness writes the player's number there; `Castle_Place` writes
the castle's slot). The check reads that item alone, so the planks and stones of a storehouse count for nothing, and the owed goods go back to the castle's item
(**emulated**: `warn-storehouse-planks-not-counted` and `warn-storehouse-pay-back-to-castle` in `src/Application.Tests/Computer/emergency-program.txt`). The engine reads the player's
first item, the castle's while the castle stands. Once the castle fell the original goes on reading the item the word `+0x108` names: `Table120_Free` clears only the slot's
bit, so the freed item's bytes stay until the allocator gives the slot to another item, and the engine reads the freed item (`PlayerBlocks.FreedCastleItem`) the same way, then whatever item
takes the slot (`EmergencyProgramTests`, the check of a fallen castle).

1. Where bit 1 is clear and the castle's planks are 0: set bit 1. Where bit 2 is clear set bit 6 (and post message
   10). The timer becomes 2.
2. The same for stones with bit 2 and the other bit (message 10, timer 2).
3. Where the timer is not 0 it falls by one. At 0 the owed planks go back to the castle's stock if bit 1 is set,
   and the owed stones if bit 2 is set (each count then 0).
4. For each of the three first slots whose ready bit is clear and whose word is not 0: the building is ready where it
   is finished, or where it is a site whose fill bytes, added as bytes and shifted right by 4, equal its two needs
   added as bytes. Then the bit is set and the word is 0. **Oddity:** the sum carries the goods on the way (the low
   nibbles) into the high nibble, so a site with goods on the way does not count as ready.
5. Where bits 3, 4, and 5 are all set: bit 0 is set. Where bit 1 or 2 is set, bit 6 is cleared (message 11); bits 1
   and 2 are cleared. The owed planks and stones go to the castle, whatever the flags were.

The engine does not post the messages. The player check runs once per pass cycle, as the phase routine runs it.

## What the flags change

**Status:** confirmed, emulated.

- **The building pass, builder** (`0x42d55f`): with bit 6 set and the site not among the first three, the site's
  request-failed bit is set and the pass ends there, after the progress word is set to 1: no builder is asked for
  and no rank is kept.
- **The digger** (`0x42d4e9`, [Digging](digging.md)): with bit 6 set only the woodcutter, stonecutter, and sawmill
  sites ask for a digger. Any other type fails its request.
- **The ranks** ([Construction materials](construction-materials.md)): with bit 1 set and the site not among the
  first three (the three slots are tested from `0x42d67d`), the plank rank is 0 (`0x42d66d`). With bit 2 set (`0x42d7d6`),
  the first woodcutter's and sawmill's sites (`0x42d7f4`, `0x42d805`) keep the normal stone rank, and every other site
  has stone rank 0.
- **The toolmaker** (`0x42e59d` in the handler `0x42e522`, [Toolmaking](toolmaking.md)): with bit 1 set the plank rank is 0. The boat
  builder's handler (`0x42e4a4`) does the same for its word at `+0x14a`. The engine takes that branch
  (`BoatBuilderRules.Turn`, [The boat builder](boat-builder.md#in-the-engine)).
- **The mines** (`Miner_Start`, `0x43dae0`): the start of a granite mine's miner sets bit 5, even when the program
  is over.

## The computer player's rules

**Status:** confirmed, emulated.

Each of these tests bit 7 of the player block's byte 2, the mark the player setup gives a computer player
([Computer player](computer-player.md)), and runs for such players alone (INV-0019):

- **Take-down of a site in a plank emergency** (`0x42d6bc`): after the plank rank branch above the pass takes a
  random draw (one word of the game's generator). The limit is the site's progress word, complemented and shifted
  right by 5 as a 16-bit word. A draw below the limit takes the site down (`Building_Remove`) and ends the turn. A
  person's site keeps rank 0 and takes no draw.
- **Take-down in a stone emergency** (`0x42d82d`): the same, with the stone rank. **Oddity:** only the first
  stonecutter's site takes the draw. Every other site just has stone rank 0.
- **Take-down of an empty mine** (`0x4346ef`): see [Mining](mining.md).
- **Settler countdowns** (`Player_MakeSettlers`, `0x428a75`): the words `+0x1b2` and `+0x1b0` each count down by one
  to 0 each pass of the settler routine for a player in the game with bit 7 set. The word `+0x170` counts down by
  one for a player with bit 2 of byte 2 set (the executor's settings task sets it, `0x46d0b6` in `0x46cf43`, together with bit 4 and the value
  `0x4b0`; [Computer executor](computer-executor.md#the-surge)). At 0 bits 5 and 2 are cleared, and where it reaches `0x3ff` bit 4 is cleared and bit 5 is set. From 0 it
  wraps to `0xffff`. The countdowns do not change who is made a settler.

## In the engine

`EmergencyState` and `EmergencyCheck` (`src/Application/Computer/`) hold the flags and the player check; `PlayerBlocks`
holds one state and one `ComputerCountdowns` for each player. `PlaceCastleHandler` starts the program,
`BuildingPlacement` and `Removal` keep the first slots, and `SitePass`, `ToolmakerRules`, and `MinerRules` read the
flags. **Not ported:** the messages 10 and 11, the effect of the `+0x170` bit 5 on the worker search
(`Building_RequestWorker`, `0x42bf34`; it belongs to the executor), the second view swap of the player block, and
the other uses of the word `+0x16e`. The emergency state is not in the game's digest. Its effects are. The settler pass's countdowns are in the digest of a computer player and of no other player; nothing writes them until the settings task of the executor is ported.

Every game of play runs the program, as every game of the original does: a game of play puts every player with a castle in the game. The program runs for a player whose byte 2 bit 6 ("in the game", `PlayerBlocks.HasGameBit`) is set. The player setup `0x42055e` sets the bit for a player with a non-zero start byte ([Computer player](computer-player.md#the-player-setup)), and the settler supply's start sets it for the emulator verb `supply` (`startSettlerSupply` in `tools/GhidraDump/EmulateMapStart.java`, which writes the block "as `0x42055e` writes it"). The other verbs that place a castle (`construct`, `remove`, `goods`, `mine` among them) call neither, so the player's byte 2 stays 0 (inferred from the verb source and the emulator's zeroed memory, not captured): the player gives its commands but is not in the game, `0x42abed` returns at once, and their recordings hold no program. The engine models the two apart: the command gate (`PlayerBlocks.IsInGame`, the player is in the setup as an economy player) and the bit (`PlayerBlocks.HasGameBit`). A world that replays such a recording (every emulator verb but `supply`, `mission` and the verbs that build on it included) leaves player 0 out through its setup (`PlayerSetup.OutOfGame`, `GameStart.Replay`, `Setups.ReplayWithSecondParty` for a world with a second party, which stays as the mission start makes it), and then `PlaceCastleHandler` starts no program and `EmergencyCheck` skips the player. The setup refuses `OutOfGame` on a computer player, whose bit 7 comes with bit 6, and on a second party, which is already outside the game. The countdowns of the settler pass and the settler supply (`Player_MakeSettlers`, `0x428a75`, and the caps of `0x42a3f1`) read the bit, as the original's routines test byte 2 bit 6, so a player out of the game gets no step and counts in no share. A castle whose stock holds no plank, as the made-up tables' row 0
does, is in the plank emergency at its first check, and a first site that needs nothing counts as ready at once and loses its slot (`warn-site-needs-nothing`),
so the sites of such a game stay restricted until the three first buildings are ready.
