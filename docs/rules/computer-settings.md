# Computer settings

This note records the settings task of the computer opponent (`0x47378a`, slot 0 of the executor's rotation): its military half (`0x46cf43`), its
distribution half (`0x473795`), and the recruiting routine (`0x447770`) the military half calls. Evidence: the program index rows of those
routines, the tables at `0x46d5ff` and `0x46d643`, and the emulator verbs `distribute`, `settings`, and `recruit` (`tools/GhidraDump/README.md`).
The recordings are `src/Application.Tests/Computer/computer-settings.txt`. The task acts through the computer player's commands only
([Computer executor](computer-executor.md#the-command-sink)). The settings it writes are the ones a person's panels write
([Military settings](military-settings.md), [Distribution](distribution.md)).

## The task

**Status:** confirmed.

The task calls the military half and then the distribution half for the player whose turn it is.

## The military half

**Status:** confirmed, apart from the words listed under Stand-ins.

Steps, in order. Word arithmetic is 16-bit.

1. **Attackers.** One draw of the generator. A draw below the character's word `+0x196` sets the strong attackers, any other draw the weak ones.
2. **The surge.** Where the countdowns `+0x1b0` and `+0x170` are both 0, three sums are formed. *Waiting* is 4 times the waiting settlers of job 26, 2 times
   those of job 25, and those of job 24. *Working* is 4 times the knights of level 0 less the waiting ones of job 22, 2 times those of level 1 less
   job 23, and those of level 2 less job 24. *Untyped* is 8 times the word `+0x2e`, 4 times `+0x2c`, and 2 times `+0x18`. A sum that carries is `0xffff`. Where
   *untyped* is below both *working* and *waiting*, byte 2 gets bits 2 and 4, `+0x170` becomes `0x4b0`, and `+0x1b0` becomes `0x3a98` (the write at
   `0x46d0b6`).
3. **Recruiting.** Over the player's storages: the jobless are the sum of the words `+0x40`, and the makeable are the sum of the least of that word, the
   swords, and the shields of each storage. Nothing is made where none is makeable or fewer than 10 are jobless. The count is the makeable less
   what the player's 10 jobless would lack: where the jobless left over are 10 or more, all the makeable; else the makeable less the shortfall to 10,
   and none where that is 0 or less. The count goes to the recruiting routine below.
4. **Defenders.** The knights of every level are summed (the word `+0x1ac`, after the recruiting). The castle wants a quarter of them plus 3. From 30
   the part above 30 counts half, and from 50 again half. At most 99. This is the castle-defenders setting.
5. **The level.** The knights less the defenders (none below 0), less an eighth of that, are the free knights. Each finished guard hut, watchtower, and large
   castle of the player is counted by its enemy distance, 0 to 3. A level is 16 less a row of the table at `0x46d5ff` (17 rows of four occupations,
   from the front line back, 4,4,4,4 at the top down to 0,0,0,0). A row's room is the sum over the buildings of what the table at `0x46d643`
   gives for the occupation of the building's line: for a guard hut 1, 1, 2, 2, 3 knights at occupation 0 to 4, for a watchtower 1, 2, 3, 4, 6, for a
   large castle 1, 3, 6, 9, 12. The task takes the highest level, from 16 down, whose row's room the free knights fill; none fills it: level 0. The
   level is stored uncapped (the word `+0x1aa`) and then held to the character's word `+0x18e`.
6. **The lines.** The row of the capped level gives the occupation of each of the four lines. The kept minimum of a line is its occupation plus
   the line's number less 4 (at least 0), but the front line at occupation 3 keeps 1.

## The recruiting routine

**Status:** confirmed. The four buttons of the person's panel call it with 1, 5, 20, and 100 (`0x4476ff` to `0x447722`). The sound is 2 where any knight was
made and 4 where none.

For each settler in table order that waits in a storage of the player (state 1), has no job, and whose own storage (the byte 14 of the settler) holds a sword and a shield, the routine
takes one of each from that storage, takes 1 from its word `+0x40` (a 16-bit word: 0 wraps to `0xffff`, recording `recruit-mixed-0`), clears the storage's list head of the jobless, and gives the settler the job of a knight of level 0. The player's counts of
knights (`-0x10`, `-0xe`, and `+0x11a`) change with it. It stops where the count is made. The list head is cleared whenever a knight is made,
whether or not it names the settler (recordings `recruit-two-storages` and `recruit-mixed-0`, where the head of the second storage names no settler of
it). It stays where no knight is made (`recruit-no-shield`). The engine's command is `Recruit` (`CommandKind.Recruit`), which applies for players 0 to 3
by this rule and refuses a count outside 1 to 65535 and a call that makes none. `PlayerEconomyTests` replays the one-storage `recruit:` recordings.
`PlayerEconomyTests` replays every `recruit:` recording, the two-storage ones included, with one item of the table for each recorded storage. The map view and the game view offer no control that
sends `Recruit`. Only the settings task sends it.

## The distribution half

**Status:** confirmed.

The routine writes the nine tool weights (`-0x80` to `-0x70`) and the 14 requests (`+0x140` to `+0x15a`) from the player's owned nodes (`+0x112`), the
occupation of the front line (the high nibble of the byte `-1`), and the census's stock words. The words are not multiples of a slider step, so
the engine sends each as an exact word (`Command.Word` of `SetSetting`). The rule is in `ComputerDistribution`.

The boat builder's planks word `+0x14a` (`0x473e43` to `0x473ebc`) is `(8 - boats) * 0x800` with fewer than eight boats
in stock and 0 from eight. It is 0 also where the toolmaker's request is at `0xc000` or above. Goal 3 of the build task
writes the same word ([Computer build task](computer-build.md)), and the later turn's word stays.

## Stand-ins

- The words `+0x16`, `+0x18`, `+0x2c`, and `+0x2e` of the player block have no writer in the program that was found. The engine holds them 0.
  **Inferred.**
- The jobless word `+0x40` of a storage is the count of the player's settlers without a job that wait in it. **Inferred.** The engine's task counts the
  settlers that wait in each storage of the player (`SettingsTask`), since the word is kept only where settlers are created.

## Engine rule

`SettingsTask` runs the task and sends its changes through the command sink with the cause `settings`. It sends only settings whose value changes,
a kept minimum before its occupation where the kept minimum falls and after it where it rises. It stores the level and the knight total in
`OpponentFields.MilitaryLevel` and `OpponentFields.KnightTotal`, which the attack task reads. The surge writes the player's `ComputerCountdowns`. The game's
digest mixes the level and the knight total of every computer player, and the count of a `Recruit` command as it does the count of an `Attack`.
`SettingsTask` counts the military buildings by their stable types (guard hut, watchtower, large castle: the original's types `0xb`, `0x15`, `0x16`),
not by their original codes (INV-0014). The `cycle` recordings of `computer-executor.txt` run the task in slot 0 in the emulator, with its recruiting call
skipped.
