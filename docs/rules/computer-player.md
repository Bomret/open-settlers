# Computer player

This note records how the original marks a player as a computer player, which words the player takes from its
character, and when the phases of a pass cycle give it a turn. The rules of the survey and of the executor have
notes of their own. Evidence: the program index rows of `0x42055e`, `0x420ba0`, `0x4293f6`, `0x429580`, and
`0x46986d`, and the emulator verbs `phase` and `character` (`tools/GhidraDump/README.md`).

## The player setup

**Status:** confirmed.

The player setup `0x42055e` reads, for each player, four start parameter bytes in the game state at `+0x1d6 + 4 × player`:
byte 0 is the start byte, byte 2 the intelligence, and bytes 1 and 3 feed other words of the block that this note does not
cover. Four rules matter here:

- A start byte that is not 0 puts the player in the game (byte 2 of its block, bit 6).
- A start byte of 1 to 11 also sets bit 7 of that byte. Both bits together mark a **computer player**
  ([Computer player](../../CONTEXT.md)). The start byte is its **character**. Where the start byte is 0 or above 11, the
  player is no computer player: bit 7 stays clear. A start byte of 12 or more is the free game's other kind of
  player, which the engine does not port.
- For every player in the game the setup stores the word `13535 + 1300 × intelligence` at `+0x1ae` of the block.
  A person's player has the word too, and no routine reads it. For a computer player the word is the threshold of
  the draws of the phases 33 to 48 ([below](#the-phases-of-the-computer-players)): the intelligence goes from 0 to 40, so the
  threshold goes from 13535 to 65535.
- For a computer player the setup also clears the word `+0x1b4`, the **executor state**, and two more words
  (`+0x19a` and `+0x1a0`), sets `Sim_PhaseCount` to 49, and calls `Ai_SetCharacter` at `0x420ba0`. A game with no
  computer player keeps the phase count 33. A second party, which is not in the game, has no bit 6 and is no
  computer player ([Players](layouts.md#a-second-partys-buildings)).

## The character words

**Status:** confirmed.

`Ai_SetCharacter` (`0x420ba0`) copies one word of each of six tables of 11 words into the player block: the word of the
character 1 to 11, from the tables at `0x420c41`, `0x420c57`, `0x420c6d`, `0x420c83`, `0x420c99`, and `0x420caf`, to
`+0x18e`, `+0x190`, `+0x192`, `+0x194`, `+0x196`, and `+0x198`. The words cap the computer player's military level,
weigh its attacks, mask the attack targets it may choose, and cap its drive to expand. The notes of the routines that
read them name each word. `src/Import.HistoryEdition.Tests/Tables/computer-characters.txt` holds the words the routine stores
for each character, as the emulator verb `character` printed them, and the install test of the importer compares the
tables with them.

## The phases of the computer players

**Status:** confirmed. The executor's states are in [Computer executor](computer-executor.md).

A game with a computer player runs 49 phases ([Timing](timing.md#rules-that-count-passes)). The phase table at `0x4292ee` gives the phases
33 to 48 the routines `0x4293f6`, `0x42944d`, `0x4294a4`, and `0x4294fb` in turn: phase 33 + k runs the routine of the player
block `k mod 4`. A routine works as follows:

1. It tests bits 7 and 6 of byte 2 of its player block. Where either is clear, no draw is made.
2. Where both are set, it draws once from the generator through `Rng_Step` (`0x466ade`). The draw is a word.
3. Where the draw is below the player's `+0x1ae`, it calls the executor's entry `0x46986d` and returns. The phase stays
   where it is, and the pass ends there.
4. Otherwise it adds 1 to the phase and the next player's routine runs in the same pass. After the routine of player 3,
   `0x4293f6` runs again until the phase reaches the phase count, where it becomes 0.

So one pass runs the routines of up to every phase from its start to the end of the cycle, and the draws are made
in the order of the players round the blocks, more than once for a computer player where the routines go round again.
The item-table routines of the pass then take their slice of the phase the pass left, which is the slice of phase 0
where the routines wrapped the phase ([Item tables](item-tables.md#how-a-pass-walks-a-table)).

The executor's entry returns at once while the clock step (`+0x1fe`) is 0, a pause the engine skips
([ADR 0012](../adr/0012-the-engine-skips-the-originals-pause-work.md)). Otherwise it jumps by the executor state: state 0
leads to `0x474bf4`. The per-player update of the phases 0 to 31 (`Ai_PhaseUpdate`, `0x429580`) runs the survey
`Ai_UpdatePlayer` (`0x474da3`) for the player `phase & 3` where that player is a computer player.

The emulator verb `phase` runs the four routines on player blocks it writes and stops at the executor's entry.
`src/Application.Tests/Computer/computer-phases.txt` holds 80 of its runs: 16 phases for each of five sets of blocks, with
intelligences 0, 20, and 40 (the thresholds 13535, 39535, and 65535), two computer players, a block with bit 7 alone,
and a call at phase 48 that leaves the phase there. **Oddity:** a computer player draws again each time the routines go
round, so a cycle's draws depend on the phase it starts from.

## In the engine

- `Character`, `Intelligence`, and `ComputerPlayer` in `src/Domain/Computer/ComputerPlayer.cs` hold the three values; `Intelligence.Threshold`
  is the word of `+0x1ae`. `CharacterTable` (`src/Domain/Computer/CharacterTable.cs`) holds the six words of each character, and
  `RuleTables.Characters` hands them over. The History Edition source reads the six tables from the program
  (`ProgramTablesImporter.CharacterWords`, which refuses a routine of another shape). The basic set states its own invented values in
  `content/basic/rules/world.jsonc` (**stand-in**), and a set with no such table is refused: the rule files at load, and a game with a
  computer player on tables with none (`PlayerBlocks`).
- `PlayerBlocks` marks the player a computer player from the setup (`PlayerSetup.Computer`): `IsComputer`, `ComputerOf`, `Threshold`,
  `WordsOf`, `ExecutorState`, and `PhaseCount` (33 or 49). A layout names a computer player on its castle entry
  ([Players](layouts.md#players)). In a seeded game the launch flag `--opponents` names them (`LaunchArgs.Opponents`), each with its character,
  intelligence, start stock level, and settler rate, or takes them from the world number with the value `seed`
  ([The opponents from the seed](map-start.md#the-opponents-from-the-seed)), and each sites its own castle ([The castle's siting](computer-executor.md#the-castles-siting)).
  Only players 1 to 3 can be computer players: player 0 is played by a person.
- `ComputerPhases` (`src/Application/Computer/ComputerPhases.cs`) runs the routines of phases 33 to 48. `MainPass` runs them where the game has a
  computer player and calls the survey entry in the per-player update of phases 0 to 31 (`MainPass.Survey`) and the executor entry
  (`MainPass.Executor`); `GameFactory` sets the survey to `ComputerOpponent.Survey` and the executor to `ComputerExecutor` ([Computer executor](computer-executor.md)).
- **Departures:** the original skips the per-player update of phases 0 to 31 while the clock step is 0 or `Table70_Count` is
  50 or more. The engine skips the first as a pause. `MainPass` checks the second before it calls the survey of the phases 0 to 31
  ([Computer survey](computer-survey.md#the-survey)). The original's start takes the first slot of the flag table for a dummy (`0x421530`), which the
  engine's table lacks, so `MainPass` adds it to `FlagTable.Count`: both stop at 49 standing flags. The player setup `0x42055e` sets the 25 goal timers
  (`+0x402`) to `0xffff`, and the engine starts them at 0, so a computer player's first flag and road goals can come later than in the original. The
  threshold word is held for a computer player only. The executor state starts at 0 and the castle's placement sets it to 1.
- The rules of the game's own pass that run for the player with byte 2 bit 7 alone (the settler countdowns, the take-down of a site in a
  plank emergency and of an empty mine) are in [The emergency program](emergency-program.md). `ComputerCountdowns` holds the countdowns.
- The game's digest mixes each computer player's number, character, intelligence, character words, executor state and count, settler countdowns, goal timers, statistics, and site lists, and mixes
  nothing for a game with no computer player ([ADR 0024](../adr/0024-the-computer-opponent-runs-in-the-simulation-and-acts-through-commands.md)).
  The game's dump lists `phases` and, for each computer player, `computer-N` ([Controls](../controls.md)).
