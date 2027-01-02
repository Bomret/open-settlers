# Program index

This index records where routines and data lie in `Siedler1.exe`. Read it before you search the dump or
open the program in REA. It names places and states their role in one line. The rules themselves are in the rule notes that
it links to.

- Build and address notation: [Rule notes](AGENTS.md#reference-build).
- The game code band and the platform layer: [Game code](game-code.md).
- The local dump for searching the whole program: [Ghidra dump](../../tools/GhidraDump/README.md).

The index holds addresses and our own words only ([INV-0001](../invariants.md#inv-0001)). Decompiler
output, REA databases, snapshots, and evidence bundles stay on the local machine.

## Conventions

A routine row has these fields:

- **Address:** the entry of the routine.
- **Name:** our name, in the form `Subsystem_Verb`. Data names use the form `Subsystem_Noun`. REA takes
  the routine names from this index (see [Rule notes](AGENTS.md#program-index)).
- **Role:** one line.
- **Status:** **confirmed** when the code was read and shows the role, **inferred** when the role
  follows from callers, strings, or names but the code was not read, **unknown** when the role is open.
  "Entry inferred" marks a routine whose entry is not a Ghidra function and follows from a preceding
  return or a jump.
- **Layer:** **game** inside the game code band, **platform** outside it.
- **Anchor:** the string, save field, constant, import, or caller that leads to the routine.

A data row's role starts with "Data:". The Ghidra project gives it a label, also for a table inside the
code section (`ApplyIndexNames.java`).

A site is an address inside a routine where a specific thing happens. Topics list sites. The address
table lists only routines and data.

The game code passes a register and state block in `EDI` (see [Game code](game-code.md)). This index
calls it the EDI block; it lies at `0x674000`. The offset `+0x34` of the EDI block holds a pointer to the
game state block, which lies at `0x6740a2`. An offset such as `+0x202` without other context is an
offset into the game state block.

Several routines in the game code only return: `0x41e8c8`, `0x424fc9`, `0x425c59`, `0x4615cd`, and
`0x4615ce`. They have no rows.

## By topic

### Program start and game flow

The platform creates a game thread, and the game thread enters the game code once. From then on, each
start routine jumps into `Main_Loop`, and `Main_Loop` leaves only by jumping to a start routine. Only
the quit request returns.

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x417c50` | `Platform_StartGameThread` | Creates the game thread at `0x417bb0` once the display mode is set. | confirmed | platform | String `DDrawApplication::DDSetCooperativeLevel`. |
| `0x417bb0` | `Platform_GameThreadMain` | Game thread: calls `Platform_RunGame`, then marks the thread done. Entry inferred. | confirmed | platform | Thread start address in `Platform_StartGameThread`. |
| `0x407480` | `Platform_RunGame` | Loads the language, allocates the game buffers, starts `Timer_ThreadMain`, fills the EDI block, and calls `Game_Entry`. | confirmed | platform | Strings `LANGUAGE`, `Unable to load language file`. |
| `0x41da10` | `Game_Entry` | Entry into the game code: sets up the EDI block and the state block pointer, derives `Memory_SizeClass`, and calls `0x41dbea`. | confirmed | game | Only caller is `Platform_RunGame`. |
| `0x41dbea` | — | Lays out the item tables and their bitmaps. It computes their slot limits from the memory class (the flag table: 16391 at `+0x258`, [Item tables](item-tables.md#the-slot-limits)). It then lays out the map pointer and the save buffer. It stores the address of `Mission_Records` in the start word `+0xec` and jumps to `Game_InitOnce`. Its full role is unknown. | unknown | game | Called by `Game_Entry`. |
| `0x41e6c0` | `Game_InitOnce` | One-time start-up sequence; ends with a jump to `FreeGame_NewSeed`. | confirmed | game | Jump at `0x41e610`. |
| `0x424fca` | `Game_InitSettings` | Runs the resource loaders, seeds the random generator, and sets the defaults of the start settings. | confirmed | game | Called by `Game_InitOnce`. |
| `0x41ee84` | `Game_Start` | Start screens, or with `Game_Flags` bit 3 a new game: map geometry, `MapGen_Generate`, player placement, then `Main_Loop`. | confirmed | game | Jumped to from `Game_Restart` and `FreeGame_NewSeed`. |
| `0x41e706` | `Game_Restart` | Calls `Game_StartClock` and jumps to `Game_Start`. | confirmed | game | `Main_Loop` at `0x425a9c` and `0x425b51`. |
| `0x41f4d7` | `Game_ResumeLoaded` | Continues a game read from a save game, without map generation, then jumps to `Main_Loop`. | inferred | game | `Main_Loop` at `0x425b8f`; request set by `StartScreen_ResumeLoaded`. |
| `0x468717` | `Game_SetStartParams` | Fills the start parameters and the map seed from a mission record or from the free-game settings; returns the size class. A mission's record is the entry at its index times `0x24` in `Mission_Records`, which it reaches through the start word `+0xec`; the record's bytes give the players' start bytes. The record of training mission 6 (index 5) gives player 1 a start byte of 0, so the mission's second party is not in the game. | confirmed | game | Sites `0x4688f4`, `0x468b3d`. [New settlers](new-settlers.md#the-cap). |
| `0x674b2c` | `Mission_Records` | Data: the mission records, `0x24` bytes each, indexed by mission; each holds a mission's start parameters and map seed. | confirmed | game | Its address is stored in the start word `+0xec` by `0x41dbea`; read by `Game_SetStartParams`. |
| `0x41eeeb` | `Game_PlacePlayers` | After map generation, calls `0x41f1f4` once per player block with its start values. Where the start parameters name the mission type 1, number 6, it then sets up the mission's second party: it gives the node `(0x14, 0x1a)` and its six neighbors to player 1, sets bit 0 of player 1's byte 2 (the castle bit, though player 1 has no castle; no other bit of that byte) and the word 0 to 1, sets its counts and its occupation bytes (`0x44444444`; player 0 gets `0x40404040` in the same branch), and places four military buildings through `0x41f2d2`. It runs after `0x42055e`, which leaves player 1 out of the game (its start byte in the mission's record is 0), so the second party has the castle bit and not the in-game bit. | confirmed | game | Called by `Game_Start`. See [Military buildings](military-buildings.md#a-second-partys-buildings). |
| `0x42593a` | `Game_ResetCounters` | Zeroes the clock, the statistics, and other counters at a new game. | confirmed | game | Called by `Game_Start`. |
| `0x42055e` | — | Sets up the player blocks at a new game and sets `Sim_PhaseCount`; with a player block at `+0x30` of the EDI block it calls `Player_SetTransportPriorities` among other routines that fill default orders. Its full role is unknown. For each player block it sets byte 2 to 0, then sets bit 6 (the player is in the game) where the player's start-parameter byte is not 0, and bit 7 where that byte is also below `0xc`, that is 1 to 11: bit 7 with bit 6 marks a computer player, the byte is its character, and the setup then clears `+0x1b4` (the executor's state), `+0x19a`, and `+0x1a0`, sets `Sim_PhaseCount` to 49, and calls `Ai_SetCharacter`. It starts the 25 goal timers from `+0x402` at `0xffff` ([Computer executor](computer-executor.md#the-threshold-decay)) and the 8 entries of the captured flags from `+0x1bc` at -1 ([Computer flag roads](computer-flag-roads.md)). For every player in the game it stores the word `13535 + 1300 × byte 2 of the start parameters` at `+0x1ae` (a computer player's intelligence, [Computer player](computer-player.md#the-player-setup)). Training mission 6's record gives player 1 a start byte of 0, so its second party is not in the game. It also stores the second start parameter byte of each player at `+0x162` of its block, the start stock level that `Castle_Place` and `Ai_GoalCondition24` read ([Computer survey](computer-survey.md#the-goal-conditions)). Its inline stores write the four line bytes of the military settings (the occupation in the high nibble, the kept minimum in the low one, from `0x4207a5`, 8 bytes each) and the castle's wanted defenders (the word at player `+0x18a`, from `0x42082f`); it clears the player byte that holds the attackers bit ([Military settings](military-settings.md#the-settings)). It sets the winner `+0x5e` to -1, or to 0 in a free game with no start byte for the players 1 to 3 (`0x420570` to `0x4205c5`, [Statistics and the winner](statistics.md#the-winner)). | unknown | game | Called by `Game_Start`; `ProgramTablesImporter.MilitaryDefaults` reads the stores. [Computer player](computer-player.md). |
| `0x445570` | `Player_SetTransportPriorities` | Writes the default transport priority of each good 1 to 26 into the player block of `+0x30` of the EDI block, at `-0x55 + good`: for each good, in steps of 8 bytes, a load of the rank as a constant and its store, so the rank of good g is the byte at `0x445571 + 8 * (g - 1)`. The ranks are 1 to 26, each once ([Goods](goods.md#transport-priorities)). | confirmed | game | Called by `0x42055e`. |
| `0x467c03` | `StartScreen_HandleClick` | Click handler of the start screens; dispatches 42 actions through the table at `0x468148`. | inferred | game | Called by `0x440b01`. |
| `0x467547` | `StartScreen_ShowSeed` | Cuts the seed at `+0x364` to `+0x369` into four overlapping 12-bit groups and shows each through `StartScreen_FormatSeedGroup` ([Map start](map-start.md)). | confirmed | game | Only caller is `0x4679e2`. |
| `0x4678c7` | `StartScreen_FormatSeedGroup` | Writes a 12-bit group as four digits, bits 11 to 9, 8 to 6, 5 to 3, and 2 to 0, each plus `1`, into the text at `0x674a27`. | confirmed | game | Called by `StartScreen_ShowSeed`. |
| `0x466b94` | `StartScreen_SwitchPage` | Moves a requested start-screen page into the current page and runs its handler. | confirmed | game | `Main_Loop` while `Game_Flags` bit 4 is set. |
| `0x4685bc` | `StartScreen_StartGame` | Action 38: sets the start parameters and the map size, then requests a new game. Entry inferred. | confirmed | game | Slot `0x468278` of the table at `0x468148`. |
| `0x4684b6` | `StartScreen_ResumeLoaded` | Action 40: resets the countdowns and requests the resume of a loaded game. Entry inferred. | confirmed | game | Slot `0x468288`. |
| `0x468577` | `StartScreen_OpenLoad` | Action 39: opens the archive window in load mode. Entry inferred. | inferred | game | Slot `0x468280`. |
| `0x4694e0` | `Game_RequestQuit` | Action 11: requests the end of the main loop. Entry inferred. | confirmed | game | Slot `0x4681a0`. |
| `0x4696a1` | `StartScreen_SmallerMap` | Action 7: takes 1 off the free-game map size value (`+0x362`) and leaves 1 as it is. Entry inferred. The dump holds no function there. | confirmed | game | Slot `0x468180` of the table at `0x468148`. [Map form](map-form.md#map-sizes). |
| `0x4696cb` | `StartScreen_LargerMap` | Action 8: adds 1 to the free-game map size value (`+0x362`) and leaves the memory class (`+0x30c`) as it is. Entry inferred. The dump holds no function there. | confirmed | game | Slot `0x468188` of the table at `0x468148`. [Map form](map-form.md#map-sizes). |
| `0x448418` | `Game_ConfirmEnd` | Panel action 169: asks for confirmation while the countdown runs; otherwise ends the game. Entry inferred. | inferred | game | Slot `0x446bd4` of the table at `0x44668c`. |
| `0x448436` | `Game_EndToStartScreen` | Panel action 171: advances the mission number in mission mode and requests the start screens. It writes no winner. Entry inferred. | confirmed | game | Slot `0x446be4`. [Statistics and the winner](statistics.md#no-draw-no-surrender-and-no-other-end). |
| `0x41e958` | `StartScreen_PlayLogo` | Runs the start-up logo sequence: ten draw steps, each followed by a frame present and `StartScreen_WaitOrSkip`, and returns early when that reports input. | inferred | game | Called by `Game_InitSettings`; draws entries 40 and 41 in palette 3998. |
| `0x41ea82` | `StartScreen_LogoStep1` | Draws entry 40 through `0x41ea59`, then entry 41 at 144,56. | confirmed | game | First step of `StartScreen_PlayLogo`. |
| `0x41edea` | `StartScreen_LogoStepLast` | Redraws entry 40 alone by a call of `0x41ea59`. | confirmed | game | Last step of `StartScreen_PlayLogo`. |
| `0x41edf0` | `StartScreen_DrawList` | Draws the list at `0x674824` (entry, x, y words, ended by a negative entry) to the surface record `0x6744b6` through `Gfx_DrawSprite`. | confirmed | game | Called by `Game_InitSettings`; entries 42 to 57. |
| `0x445643` | `Player_SetGoodsOrder` | Writes a default order of the 26 goods into player `+0x60` to `+0x79`; the phase routine `0x42965c` reads it in the branch for a storage whose item has bit 1 of its second byte set ([The switches](storehouse.md#the-switches)), which picks the stocked good with the highest value (`ProgramTablesImporter` reads it as `GoodEntry.EvacuationRank`); the request search and the hand-out steps do not read it ([Grain split](grain-split.md#the-second-order-of-the-goods)). | confirmed | game | Called by `0x42055e`. |
| `0x445716` | `Player_SetDefaults1` | Writes default words into player `+0x140` to `+0x146`: the food each of the four mines asks for, as the rank base of its request ([Distribution settings](distribution.md#the-words)). | confirmed | game | Called by `0x42055e`; `ProgramTablesImporter.DistributionDefaults` reads the words. |
| `0x445752` | `Player_SetDefaults2` | Writes default words into player `+0x148` to `+0x150`: the planks to a building site, to the boat builder, and to the toolmaker, and the iron to the toolmaker and to the weaponsmith ([Distribution settings](distribution.md#the-words)); the high byte of the word at `+0x148` (`0xffdc`) is the rank a building site's request for planks starts from ([Materials](construction-materials.md#the-building-passs-turn-of-a-site)). | confirmed | game | Called by `0x42055e`; `ProgramTablesImporter.DistributionDefaults` reads the words. |
| `0x44579c` | `Player_SetDefaults3` | Writes default words into player `+0x152` to `+0x15a`: the coal to the iron smelter, the gold smelter, and the weaponsmith, and the grain to the pig farm (`+0x158`, [Pig farming](pig-farming.md#the-rank-of-the-request-for-grain)) and the mill (`+0x15a`, [Milling](milling.md#the-rank-of-the-request-for-grain)); the grain's split between the two requests is their ranks in the request search ([Grain split](grain-split.md)). | confirmed | game | Called by `0x42055e`; `ProgramTablesImporter.DistributionDefaults` reads the words. |
| `0x466cc7` | `StartScreen_BuildPage` | Builds the start and load screen pages. | inferred | game | Only caller is `0x4679e2`; calls `0x406730`, `0x467b9f`. |
| `0x46736c` | — | Lays out part of the lists and text of the start screen. | unknown | game | Only caller is `StartScreen_ShowSeed`; calls `0x451111`. |
| `0x4679a3` | — | Part of the start screen layout. | unknown | game | Only caller is `StartScreen_ShowSeed`. |
| `0x468ba9` | — | Resets a start-screen page. | inferred | game | Called at `0x420452`, by `Load_LoadSlot`, `0x4692aa`, `0x4694f8`. |
| `0x468c1c` | — | Resets a start-screen page. | inferred | game | Called by `Load_LoadSlot` and `0x4694f8`. |
| `0x4694f8` | — | An action of the start screens; calls `0x468ba9` and `0x468c1c`. | inferred | game | Entry of the table at `0x468148`. |

Sites:

- `0x425a9c`, `0x425b51`, `0x425b8f`: `Main_Loop` handles the requests new game, end of game, and resume
  of a loaded game. `0x425b12`: it returns on the quit request.
- `0x468702`, `0x4484cf`, `0x468508`, `0x4694e3`: the actions set the request bits 1, 2, 3, and 0.
- `0x46813a`: the start-screen action dispatch. `0x44667e`: the panel action dispatch (255 slots at
  `0x44668c`).
- `0x467841`, `0x46786b`, `0x467899`, `0x4678c1`: the four calls that hand one 12-bit seed group each in EDI `+8` to `StartScreen_FormatSeedGroup` (in `StartScreen_ShowSeed`).
- `0x467941`: the end of the four character stores (in `StartScreen_FormatSeedGroup`).
- `0x467e12` to `0x467f39`: the parse of the 16 typed seed characters into the three seed words; `0x467f49`: the error exit for a character below `1` or above `8` (in `StartScreen_HandleClick`).
- `0x4685cf`: the start of the map size loop; `0x4685da` to `0x468603`: doubles the columns and the rows in turn, the columns first, once for each step of the size value above 1; `0x468620`: the end of the doubling (in `StartScreen_StartGame`).
- `0x468ba8`: the return after the seed mask code at `0x468b3d` stores `Map_Seed` (in `Game_SetStartParams`).

### Main loop

Note: [Timing](timing.md).

`Main_Loop` reads and clears `Game_Request`, then runs one pass. The order of a pass: the mode switches,
`Main_ComputeElapsed`, the start screens or the simulation and input, the views and panels, the frame
wait, and the key handling.

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x425a10` | `Main_Loop` | The main loop. | confirmed | game | Jumped to from every start routine. |
| `0x426dfc` | `Main_ComputeElapsed` | Computes the whole clock units elapsed since the previous pass, counts down the game countdowns, and posts their messages. | confirmed | game | Called by `Main_Loop`. |
| `0x426abe` | `Main_HandleKeys` | Handles the current key code; calls the pause on `P`. | inferred | game | Called by `Main_Loop`. |
| `0x45d718` | `Frame_WaitAndPresent` | Waits until `Timer_CallCount` is at least 4 above its value at the previous frame, then presents the frame. | confirmed | game | Called by `Main_Loop`. |
| `0x406c60` | `Frame_Handshake` | Releases one semaphore and waits on another. | confirmed | platform | Imports `ReleaseSemaphore`, `WaitForSingleObject`. |
| `0x406880` | `Frame_Present` | Hands the screen buffer to the platform output. | inferred | platform | Called by `Frame_WaitAndPresent`. |
| `0x4080e0` | `Palette_Present` | Takes the palette from `Frame_Present` and shifts each packed color left by 2 bits, so a shown component is the 6-bit value times 4 ([Graphics images](graphics-images.md)). Not read in full. | inferred | platform | Called by `Frame_Present` and `0x4067e0`. |
| `0x425cb9` | `Stats_RecordHistory` | The last work of a pass: every 1500 clock units it takes each player's shares of the land, the buildings, and the strength into the history rings. It sets the marks `+0x380` and goes on at `Stats_CheckWinner`. In game mode 1 it tests the mission's goal by `+0x354`. | confirmed | game | Called by `Main_Loop`. [Statistics and the winner](statistics.md). |
| `0x42639a` | `Stats_CheckWinner` | The winner check of each share check. It runs where the players' `+0x116` sum to 50 or more (`0x4263ec`) and `+0x5e` holds no winner. It writes the first player with both marks there and sets `+0x381`. Its tail (`0x4264f7`) moves the goods made into their rings every 6000 clock units. | confirmed | game | Reached from `Stats_RecordHistory`. [Statistics and the winner](statistics.md). |
| `0x44cb6e` | `Msg_RunTimers` | Counts down each player's timed messages by the elapsed units and posts the expired ones. | confirmed | game | Called by `Main_Loop` and the start routines. |
| `0x44cb8f` | `Msg_RunPlayerTimers` | The part of `Msg_RunTimers` for one player: counts the timed messages down by the elapsed units and posts each that goes below zero ([Timing](timing.md)). | inferred | game | Only caller is `Msg_RunTimers`. |
| `0x431c31` | `Msg_Post` | Writes a message into the first free of 64 slots of a player block. | confirmed | game | Called by `Main_ComputeElapsed`. |
| `0x426350` | `Stats_SumRing` | Adds the 120 bytes of a goods ring into a sum, for the goal of a training mission. | confirmed | game | Called by `Stats_RecordHistory`. |
| `0x42637e` | `Stats_MissionWon` | The goal of a training mission is reached: writes the winner 0 to `+0x5e`, sets byte `+0x381` to `0xff`, and falls through into `Stats_CheckWinner`. | confirmed | game | Reached from `Stats_RecordHistory`. [Statistics and the winner](statistics.md). |
| `0x426664` | `Stats_Scale` | Scales a strength by the morale: 64 times the strength, times half the morale plus `0x800`, the high word. It never returns 0 for a non-zero input. | confirmed | game | Called by `Stats_RecordHistory`. [Statistics and the winner](statistics.md). |
| `0x4266d7` | `Stats_ComputeShares` | Turns four values into their shares of the sum in percent, less the smallest step, so that three quarters give 74. It halves all values while the sum exceeds `0xfffe`. It marks each share of 75 or more. | confirmed | game | Called by `Stats_RecordHistory`. [Statistics and the winner](statistics.md). |
| `0x446f54` | — | Toggles a game state and restarts the map: calls the map start routines and both palette loads (`0x4471f9`, `0x447200`). | unknown | game | Only caller is `Main_HandleKeys`, so a key reaches it. |
| `0x44d19c` | — | Short helper of the message timers. | unknown | game | Only caller is `Msg_RunPlayerTimers`; [M13](../milestones/m13-free-play-release.md). |
| `0x44d1c0` | `Msg_DrawIcon` | Draws the message icon (raw images 1782 to 1785, site `0x44d24f`) through `Gfx_DrawSprite`. | inferred | game | Called by `Msg_RunPlayerTimers` and `Panel_HandleClick`. |
| `0x44d263` | — | 13-byte helper of the message timers. | unknown | game | Only caller is `Msg_RunPlayerTimers`. |
| `0x44d270` | `Msg_DrawIconAlt` | Draws the message icon (raw images 1782 to 1785, site `0x44d2e8`) through `Gfx_DrawSprite`; sibling of `Msg_DrawIcon`. | inferred | game | Only caller is `Msg_RunPlayerTimers`. |

Sites:

- `0x425a44`: on a new game, `Main_Loop` sets `Game_Countdown` to 6000 and the two notice countdowns at
  `+0x17e` and `+0x182`. `0x426e8b`: `Main_ComputeElapsed` subtracts the elapsed units from
  `Game_Countdown`.
- `0x45d71b` to `0x45d755`: the frame wait of `Frame_WaitAndPresent`.
- `0x425c08`: `Main_Loop` waits until `Timer_WaitFlag` is 0. `0x479e1c`: `Timer_Handler` clears it.

### Timing

Note: [Timing](timing.md).

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x405fe0` | `Speed_SetFactor` | Stores the speed factor and sets the timer rate to match. | confirmed | platform | Writes `Speed_Factor` and `Timer_RateHz`. |
| `0x406c90` | `Timer_ThreadMain` | Timer thread; calls `Timer_GameEntry` at the timer rate. | confirmed | platform | Reads `Timer_RateHz`. |
| `0x479cb2` | `Timer_GameEntry` | The game code's timer entry point; sets `EDI` to the EDI block and calls `Timer_Handler`. | confirmed | game | Called by `Timer_ThreadMain`. |
| `0x479cc0` | `Timer_Handler` | Counts the call, adds the clock step to the game clock, reads the pointer devices, runs pointer input and sound. | confirmed | game | Called by `Timer_GameEntry`. |
| `0x41e710` | `Game_StartClock` | Sets the clock step to 2.0. | confirmed | game | Called by `Game_InitOnce`, `Game_Restart`, `Game_ResumeLoaded`. |
| `0x425c9c` | `Timer_WaitNextCall` | Resets the interrupt counter and waits for the next timer call. | confirmed | game | No known caller. |
| `0x45772e` | `Game_Pause` | Saves the clock step and sets it to 0. | confirmed | game | Called by `Main_HandleKeys`. |
| `0x457751` | `Game_Resume` | Restores the clock step. | confirmed | game | Called by `Main_HandleKeys`. |

| Address | Name | Role | Status | Layer |
| --- | --- | --- | --- | --- |
| `0x67d608` | `Timer_RateHz` | Timer calls per second; 50 at program start. | confirmed | platform |
| `0x674048` | `Speed_Factor` | Game-speed factor: 1, 2, 4, or 8, plus two values that make the timer run without waiting. | confirmed | platform |

The clock fields are in the game state block (see "Game state block").

Sites:

- `0x4168c7`, `0x4168d5`: set the two speed-factor values that make the timer thread run without waiting.
- `0x426adf`: the main loop's key handling calls the pause on the `P` key code.
- `0x426f91`: the countdown of each view record fires when it reaches 0 or goes below (in `Main_ComputeElapsed`).

### Input

Note: [Timing](timing.md).

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x47a4c3` | `Input_UpdatePointer` | Updates one player's pointer; timing thresholds scale with `Speed_Factor`. Changed by the History Edition. It sets bit 3 of the view's flag byte at `+1` while the second pointer button is down (the second button word of the platform layer's pointer state) and clears it on release; `Input_BufferKey` clears it, with the pointer's click bits, on a key press (`0x426dc7`). No other code in the game band writes that bit. | inferred | game | Called twice by `Timer_Handler`. See [Roads](roads.md#a-flag-on-a-road). |
| `0x427062` | `Input_ApplyPointerMotion` | Moves the accumulated pointer motion into the EDI block and runs the input handlers of each view. | confirmed | game | Called by `Main_Loop`. |
| `0x4069f0` | `Input_ReadPointerA` | Reads the first pointer device's position into the EDI block. | confirmed | platform | Called by `Timer_Handler`. |
| `0x406a30` | `Input_ReadPointerB` | The same for the second device. | confirmed | platform | Called by `Timer_Handler`. |
| `0x406b20` | `Input_ReadButtons` | Sets the button words and adds a device's motion to the EDI block. | confirmed | platform | Reached from `Timer_Handler` through `0x406bd0` and `0x406be0`. |
| `0x406980` | `Key_ReadCode` | Takes the next key from the key buffer and writes its code to the EDI block. | confirmed | platform | Called by `Main_Loop`, `Main_HandleKeys`. |
| `0x430ee9` | `Player_SwapInSecondView` | Swaps a second view's fields into player 1's block. | confirmed | game | Called by input and panel code when `+0x37e` bit 6 is set. |
| `0x430fd3` | `Player_SwapOutSecondView` | The reverse of `Player_SwapInSecondView`. | confirmed | game | Same callers. |
| `0x426b57` | `Input_BufferKey` | Puts a key code into the text buffer at `+0x23a` (count `+0x238`, size `+0x23e`); code `0xfc` deletes the last; with bit 2 of `+0x1ca` only the digits 1 to 8 are taken. | confirmed | game | Called by `Main_HandleKeys`. |

### Sound

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x479e54` | `Sound_UpdateChannels` | Counts down four sound channels and starts the requested sounds. | inferred | game | Called by `Timer_Handler`. |
| `0x47a32d` | `Sound_Play` | Picks a sound variant with an inline step of the random generator and starts it. | confirmed | game | Called by `Sound_UpdateChannels`; site `0x47a374`. |
| `0x44fd5f` | `Sound_Request` | Inserts a sound code into a view's four-slot request list. | inferred | game | 17 callers. |
| `0x428964` | `Sound_RunAmbient` | For each view, may request a random ambient sound. | inferred | game | Called by `0x4286d8`; calls `Rng_Step` through `0x428985`. |
| `0x407130` | `Sound_Start` | Scales the volume and starts playback. | inferred | platform | Called by `Sound_Play`. |
| `0x406fb0` | `Sound_LoadFile` | Tries the sound file numbers 1 to 99 in `snd/`, reads each file present whole, and passes it to `Sound_CreateBuffer`. | confirmed | platform | String `snd/%02d.SND`; called by `Platform_RunGame`. |
| `0x40b8c0` | `Sound_CreateBuffer` | Describes a sound to DirectSound as 8-bit mono PCM at 8403 Hz and copies the whole file into the buffer. | confirmed | platform | Called by `Sound_LoadFile`. |

Note: [Sound files](sound-files.md).

### Music

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x419a60` | `Music_ApplyOption` | When the music option changes, stops the player or reads `snd/music_1.midi` whole, loads it, and starts the stream. | confirmed | platform | String `snd/music_1.midi`; called by `Timer_ThreadMain`. |
| `0x415130` | `Music_LoadFile` | Checks the header and track tags of the music file in memory and records the format, division, and each track's start and length. | confirmed | platform | Called by `Music_ApplyOption`. |
| `0x415940` | `Music_ReadVarLen` | Reads a variable-length number of a track, 7 bits per byte while bit 7 is set; fails at the end of the track or on a finished track. | confirmed | platform | Called by `Music_LoadFile` and `0x415730`. |
| `0x415390` | `Music_Stop` | Stops and closes the MIDI stream. | inferred | platform | Calls `midiStreamStop` and `midiStreamClose`. |
| `0x415480` | `Music_SetVolume` | Caps the stored volume option at 100 and sends it, scaled to 127, to every MIDI channel as a volume controller message. | inferred | platform | Calls `midiOutShortMsg`; called at `0x419b7b`, in `Music_ApplyOption`, and at `0x406fa8`, in `Music_SetVolumeFromEdi`. |
| `0x406fa0` | `Music_SetVolumeFromEdi` | Passes the first word of the EDI block to `Music_SetVolume` as the volume. | inferred | platform | Calls `Music_SetVolume` at `0x406fa8`; called at `0x425c89` and `0x452226`. |

Note: [Music file](music-file.md).

### Graphics archives

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x405e00` | `Archive_Load` | Takes the length of the archive file, allocates a buffer of that size, and reads the whole file into it; returns the buffer, which is the archive base. | confirmed | platform | Called by `Platform_RunGame`; calls `Archive_ReadFile`. |
| `0x405d70` | `Archive_ReadFile` | Opens a file in binary mode and reads the requested number of bytes, or the whole file, into a buffer. | confirmed | platform | Called by `Archive_Load`. |
| `0x407290` | `Archive_FillAliases` | Copies the size and offset of source rows over the rows that repeat them: 255 rows in four kinds of block. | confirmed | game | Called by `Platform_RunGame`; data `Archive_Base`. |
| `0x405f60` | `Archive_Free` | Frees the archive buffer, or each entry's own buffer first when the header flag is 1. | confirmed | platform | Called by `Platform_RunGame` at the end. |
| `0x6812ec` | `Archive_Base` | Data: pointer to the loaded archive; an entry lies at the base plus its row's offset, and offset 0 means no entry. | confirmed | platform | Written once in `Platform_RunGame`; read at `0x406120`, `0x406610`, `0x4071c0`, `0x4073d0`. |
| `0x4073d0` | `Archive_FindEntry` | Finds one entry: stores the archive base plus the offset of the row whose number is in the EDI block's field `+0x8` into the field `+0x24`, and stores 0 when the row's offset is 0. | confirmed | platform | Called at `0x41de6e`, in the routine at `0x41dbea` (row 40), and at `0x41e8f6`, in `RuleData_Load`; data `Archive_Base`. |
| `0x41e8e0` | `RuleData_Load` | Finds entry 2, skips its first 4 bytes, byte-swaps the next 200 dwords in place, and stores the address after the skipped bytes in the game state block's field `+0xb0`. | confirmed | game | Called by `Game_InitSettings`; read through `+0xb0` by `0x43f537`. |

Note: [Graphics archives](graphics-archives.md).

### Graphics images

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x4071c0` | `Palette_Load` | Reads the 768 bytes of the archive entry whose row number is in `CX` as 256 colors of three bytes, reduces each component to 6 bits, stores them in `Palette_Current`, and forces color 0 to black. | confirmed | platform | Called by `Palette_LoadGameFlagged`, `Palette_LoadGame`, and `Platform_RunGame`; data `Archive_Base`. |
| `0x407250` | `Palette_LoadGameFlagged` | Loads the palette of entry 3, then sets a flag at `0x6812d8`. | confirmed | platform | Called at `0x4471f9` and `0x447200`. |
| `0x407400` | `Palette_LoadGame` | Loads the palette of entry 3 by a jump into `Palette_Load`. | confirmed | platform | Called at `0x4250a8` and `0x45229d`. |
| `0x407410` | `Palette_LoadTitle` | Loads the palette of entry 3997 by a jump into `Palette_Load`. | confirmed | platform | Called at `0x451ee9`, in the title scene. |
| `0x6816d0` | `Palette_Current` | Data: the current palette, 256 colors of three bytes with 6-bit components. | confirmed | platform | Written by `Palette_Load`; read by `Frame_Present`. |
| `0x405730` | `Gfx_BlitRaw` | Copies the width x height palette indices of a raw image to the surface row by row, clipped to the clip rectangle, with no transparency. | confirmed | platform | Called by `Gfx_DrawSprite`, which hands it the entry's address and the position. |
| `0x405590` | `Gfx_BlitSprite` | Draws a transparent sprite: per row, runs of a skip byte, a count byte, and that many palette indices copied to the surface, a count of 0 ending the row; clipped to the clip rectangle. | confirmed | platform | Called by `Gfx_DrawSpriteTransparent`, `Gfx_DrawSpriteGrowing`, `Gfx_DrawSpriteNoOffset`, and `Gfx_DrawSettler`. |
| `0x405880` | `Gfx_BlitSpriteOneColor` | Draws the same stream as `Gfx_BlitSprite` but writes one color value for every drawn pixel and skips the stored indices. | confirmed | platform | Called by `Gfx_DrawSpriteOneColor` and `Gfx_DrawSettler`. |
| `0x4062e0` | `Gfx_DrawSpriteTransparent` | Loads the clip rectangle of the target surface and calls `Gfx_BlitSprite` with the entry and the position of the EDI block. | confirmed | platform | Called at `0x4286b8`, `0x44dace`, `0x44dec8`, `0x44fd59`. |
| `0x406490` | `Gfx_DrawSpriteOneColor` | Loads the clip rectangle and calls `Gfx_BlitSpriteOneColor` with the entry, the position, and the color of the EDI block. | confirmed | platform | Called at `0x4512da` and `0x45130f`. |
| `0x406350` | `Gfx_DrawSpriteGrowing` | Draws a transparent sprite through `Gfx_BlitSprite` with its top moved by a fraction of its height, which the EDI block holds, and the top clipped to the clip rectangle; the entry is the base 1250 plus a script index. | inferred | platform | Called at `0x44ff45`. See [Graphics images](graphics-images.md). |
| `0x406590` | `Gfx_DrawSpriteNoOffset` | Draws a transparent sprite through `Gfx_BlitSprite` with the entry's two offsets set to 0 for the call and restored after; the entry is the base 1250 plus a script index. | confirmed | platform | Called at `0x44db12`. See [Graphics images](graphics-images.md). |
| `0x406610` | `Gfx_DrawSettler` | Draws a settler: the figure from the base 1850 through `Gfx_BlitSprite`, the overlay of the same index plus 2500 through `Gfx_BlitSpriteOneColor` in the player color (40 hex plus four times the player), then, where a second figure is set, an entry from the base 3150 through `Gfx_BlitSprite`, moved by header bytes 0 and 1 of the first figure as signed offsets. | confirmed | platform | Called at `0x450189`. See [Graphics images](graphics-images.md). |
| `0x44fff3` | `Gfx_DrawSettlerRecords` | Reads the draw records of an object (flags, figure word, position). For each, it loads the pair of words at 4 times the high byte of the figure word from the figure bases at `0x4501a1`. It loads the pair at 4 times the low byte from the figure offsets at `0x4503c5`. The `lea` instructions are at `0x4500fb` and `0x450128`. Both addresses are odd, so the words are read unaligned. It adds the offsets and calls `Gfx_DrawSettler`. | confirmed | game | Called at `0x44d3ae`. See [Settlers](settlers.md#drawing-the-walk-leads). |
| `0x44ffe7` | `Render_DrawRowSettlers` | Takes the next row list pointer of the view (`+0x92`, through `+0x2c` of the EDI block) and falls into `0x44fff3`, which draws the row's settler records. `0x44d3ae` calls it once for each row of the view, after the row's tiles. | confirmed | game | Called by `0x44d3ae`. Run by the `draw:` verb. |
| `0x43f744` | `Settler_FigureStubs` | Data-like code: 8 bytes for each job (`jmp rel32`), reached by `0x43f537` from byte 0 bits 2 to 6; each jumps to the job's figure handler, which adds the job's constant to the figure byte. | confirmed | game | Stub 0 to `0x43f8ae` (carrier), stub 3 to `0x43faf4` (builder), stub 5 to `0x43fb6b` (woodcutter), stub 8 to `0x43fd88` (forester), stub 11 to `0x43fed8`. |
| `0x43f8ae` | `Carrier_FigureWord` | The carrier's figure handler: in state 3 or 0xe with a good in byte 11 (not 0) it adds the 16-bit word at `0x43f4b7` plus 2 * good (`0x43f904`) to the figure word; it adds nothing else, so the word is the figure byte plus that word. | confirmed | game | Reached by the stub at `0x43f744`. The table at `0x43f4b7` has 27 words, the high byte the row of the figure bases (log: `0x1400`). [Drawing a carrier with a good](goods.md#drawing-a-carrier-with-a-good). |
| `0x43f8a4` | `CastleSettler_FigureWord` | The figure handler of job 4, a storage's keeper: nothing in state 10, else the carrier's add of the good in byte 11 (`0x43f8ce`) ([Settlers](settlers.md)). | confirmed | game | Stub 4 of `0x43f744` (`0x43f764`); the engine's `CastleSettlerLook`. |
| `0x43f92f` | `Boatman_FigureWord` | The boatman's figure handler (stub 1 of `0x43f744`): in state 3 with a good in byte 11 it adds the word at `0x43f4f7` plus 2 * good, else `0x200` in state 3, `0x1a`, and `0x1b` (`0x43fa7c`), and `0x100` in every other state (`0x43f952`). In a boat it asks for the sound of the oar (`0x44fe13`), marked in bit 7 of byte 0. | confirmed | game | Reached by the stub at `0x43f74c`. [Carriers](carriers.md#drawing-the-boatman). |
| `0x43fb6b` | `Woodcutter_FigureWord` | The woodcutter's figure handler: a figure byte below 0x80 gets `0x0b00` (`0x43fc16`), or `0x1000` (`0x43fc0b`) on the way back with the log (byte 13 0x80, byte 14 1, state 0x10); a byte from 0x80 gets `0x0e80` (`0x43fbe5`). | confirmed | game | Reached by the stub at `0x43f76c`. Screenshots of `play/woodcutter-figures.play`. |
| `0x4511d5` | `Text_DrawGlyphs` | Draws a string of characters as one-color sprites: for each character, a shadow glyph (entry plus 809) in the shadow color when one is set, then the glyph (entry plus 749) in the text color; steps 8 pixels per character. | inferred | game | Entered by jumps at `0x45103e`, `0x4510a3`, `0x45110c`, `0x451171`, `0x4511d3`, the ends of the five sites that start at `0x450fde`, `0x451043`, `0x4510a8`, `0x451111`, `0x451173`; calls `Gfx_DrawSpriteOneColor`. |
| `0x405b80` | `Gfx_BlitShadow` | Draws a mask to the surface, clipped, storing palette index `0x80` on every covered pixel with no blending. | confirmed | platform | Called at `0x4061fa`, in `Gfx_DrawShadow`, and at `0x4062c9`, in the second shadow routine at `0x406210`, which `0x44ff2a` calls with an object's number plus 1500 (reached from `0x44fcd0`, from `0x44fd2f` by the jump at `0x44e56a`, and by a third path that reads the table at `0x44fcfe` (at `0x44fc4f`) after the call at `0x44fc21` and jumps to `0x44fee2` at `0x44fc70`). |
| `0x4061a0` | `Gfx_DrawShadow` | Sets the clip rectangle and draws the mask whose entry number is in the draw block's third field through `Gfx_BlitShadow`. | confirmed | platform | Called at `0x44daa4` (the entry is an object's number plus 1500, in `Gfx_DrawObjectSprite`, which about 38 sites reach) and at `0x45007d` (entry 4). |
| `0x44da4d` | `Gfx_DrawObjectSprite` | Draws an object: scales the position field by 8 and moves the position by 16 and 8, draws the mask of the entry plus 1500 through `Gfx_DrawShadow`, then the sprite of the entry plus 1250 through `Gfx_DrawSpriteTransparent`. | confirmed | game | Called at `0x44d6e8` and `0x44dcad`, in the routines at `0x44d5b4` and `0x44db26`; a scan of the code band finds 38 call or jump sites, not all read. See [Graphics archives](graphics-archives.md). |
| `0x44de9a` | `Gfx_DrawSpriteBase320` | Moves the position by 16 and 8 and draws the sprite of the entry plus 320 through `Gfx_DrawSpriteTransparent`. | confirmed | game | 39 call or jump sites, listed with the entries they reach in [Graphics archives](graphics-archives.md#entries-no-routine-reads); four are tail jumps. |
| `0x44fd4a` | `Gfx_DrawSpriteBase320Low` | Moves the position by 8 and 9 and draws the sprite of the entry plus 320 through `Gfx_DrawSpriteTransparent`. | confirmed | game | Only caller is `0x45b526`. |
| `0x405b40` | `Gfx_FillTextured` | Hands the mask and the texture entry to `Gfx_BlitTextured`. | confirmed | platform | Called at `0x40618c`, in `Gfx_DrawTexturedFill`. |
| `0x406120` | `Gfx_DrawTexturedFill` | Sets the clip rectangle, finds the texture entry from the draw block's fourth field, and fills the mask of its third field with it. | confirmed | platform | Called at `0x4279a9`, `0x427b0d`, and `0x428363`, in the routines at `0x4278be`, `0x427a25`, and `0x428008`, `0x428105`, `0x4281cc`, which form the mask (60 plus an index, 141 plus an index, or a base of 234, 243, or 252 plus a height difference) and the texture (260 or 300 plus an offset). |
| `0x427642` | `Terrain_DrawTiles` | Draws the terrain triangles of the view rows with the routines at `0x4278be` and `0x427a25` and the tables of [Terrain drawing](graphics-images.md#terrain-drawing). | confirmed | game | Called by `0x4275d6`. |
| `0x4278be` | `Terrain_DrawUpper` | Draws the upper triangle of a tile: forms the index `(a + 4 - l) + 9 x (a + 4 - r)` from the heights of the apex `a` and the base nodes `l` and `r` and reads `Render_TriangleVariantsUpper` at it with no range check on a slope, so a slope outside 0 to 8 reaches another row (or, for an index outside 0 to 80, a byte before or past the table); a texture byte with bit 7 set (`0xff`) draws nothing. | confirmed | game | Called by `Terrain_DrawTiles`; calls `Gfx_DrawTexturedFill` at `0x4279a9`. [Terrain drawing](graphics-images.md#terrain-drawing). |
| `0x427a25` | `Terrain_DrawLower` | Draws the lower triangle of a tile in the same way, with the index `(l + 4 - a) + 9 x (r + 4 - a)` of the top nodes `l` and `r` over the apex `a` and `Render_TriangleVariantsLower`, again with no range check on a slope. | confirmed | game | Called by `Terrain_DrawTiles`; calls `Gfx_DrawTexturedFill` at `0x427b0d`. [Terrain drawing](graphics-images.md#terrain-drawing). |
| `0x42f7ea` | `View_PlaceCursorList` | Places the road cursor's list at view `+0xa4`: entry 0 at the screen position of the node at `+0xfc` and `+0xfe` of the view's player block, wrapped at the map size and raised by its height, and entries 1 to 6 at its six neighbors, each raised by its own height. Hides the list (bit 7 of its first byte) where the node lies outside the view's window. | confirmed | game | Called by `View_HandleClick`, `Render_RedrawViewBase`, and `0x440b01`. See [Roads](roads.md#the-road-markers). |
| `0x406420` | `Gfx_DrawSpriteOverColor8` | Sets the clip rectangle from the target surface and draws the entry of the draw block through `Gfx_SpriteOverColor8`. | confirmed | platform | Called at `0x44ffcd`, in `0x44ff59`. |
| `0x405d00` | `Gfx_SpriteOverColor8` | Passes the surface, the position, and the entry's address to `Gfx_BlitSpriteOverColor8`. | confirmed | platform | Called at `0x40647a`, in `Gfx_DrawSpriteOverColor8`. |
| `0x44ff59` | `Gfx_DrawPhaseSprite` | Picks one of the 16 entries 630 to 645 from the tile record's address (`& 0x3c`, doubled, `^ 0xa8`) plus the counter at the game state block's `+0x206`, shifted right 3 and masked to 4 bits, and draws it through `Gfx_DrawSpriteOverColor8`. | confirmed | game | Called by `0x44d5b4`; the add of 630 is at `0x44ffc7`. See [Map objects](map-objects.md#water). |
| `0x674824` | `StartScreen_SpriteList` | Data: a list of words (entry, x, y) ended by a negative entry, the images 42 to 57 that `0x41edf0` draws through `Gfx_DrawSprite`; game state `+0x782`. | confirmed | game | Read by `0x41edf0` (called at `0x424fca`). |

| Address | Name | Role | Status | Layer |
| --- | --- | --- | --- | --- |
| `0x4279d4` | `Render_TriangleVariantsUpper` | Data: 81 bytes, by height-difference index, the texture variant (a multiple of 4, `0xff` none) of an upper triangle. | confirmed | game |
| `0x427b38` | `Render_TriangleVariantsLower` | Data: the same 81 bytes for a lower triangle. | confirmed | game |
| `0x427b89` | `Render_TerrainTextures` | Data: 128 bytes, 8 for each terrain code, the texture number minus 260 by variant. | confirmed | game |
| `0x44e114` | `Gfx_SpriteLists` | Data: the flame lists of a burning building, inline in the code band: 25 word offsets from the data's start, one list per building type. Each list holds 3-byte flames: a size byte 0 or 8, then a signed x and y. A byte of `0x80` or more ends a list. Types 7 and 8 share a list. Read by the burning branch of `Building_Draw`, drawn at `0x44e0d1`. | confirmed | game |
| `0x44f225` | `Gfx_BuildingPairTable` | Data: 128 byte pairs inline in the code band (up to `0x44f325`); first bytes 162 to 173, read with an even index by the eight sites from `0x44ee56`. | confirmed | game |
| `0x44fd16` | `Gfx_ObjectNumberTable` | Data: inline byte table in the code band of object numbers (152 to 193) for the shadow path through `0x44fcd0` to `0x44ff2a`; sibling of the table at `0x44fcfe`. | confirmed | game |
| `0x44d87d` | `Render_WaitingCarrierPhases` | Data: in the code band, 16 words, the phase of a waiting carrier's figure by the tile record's address. | confirmed | game |
| `0x44d89d` | `Render_WaitingCarrierFigures` | Data: in the code band, 128 figure words of a waiting carrier, in the figure rows 0 and `0x88`; read at the phase plus the clock. | confirmed | game |
| `0x674923` | `Render_WaitingCarrierOffsets` | Data: 64 pairs of signed bytes, x then y, one for each value of the six road direction bits of a tile's record A byte 0. Only `Render_AddWaitingCarrier` reads it. | confirmed | game |
| `0x6749a3` | `Render_WaitingCarriers` | Data: the list of draw records `Render_DrawRowTiles` builds for one row; `Render_DrawViewRows` draws it through `Gfx_DrawSettlerRecords` right after the row's settler records (`0x44d4c1`, `0x44d56e`). | confirmed | game |
| `0x4501a1` | `Settler_FigureBases` | Data: in the code band, 8 words for each job (137 pairs): the figure base in the entries from 1850 and a second figure from 3150. | confirmed | game |
| `0x4503c5` | `Settler_FigureOffsets` | Data: in the code band, two words for each figure byte, added to both entry fields by `Gfx_DrawSettlerRecords` at `0x450128` to `0x45014c`. | confirmed | game |

Note: [Graphics images](graphics-images.md).

Sites:

- `0x40669a`, `0x4066bf`, `0x4066d2`, `0x4066e4`: `add 0x9c4` forms the overlay entry (figure plus 2500); the call at `0x4066bf` draws it through `Gfx_BlitSpriteOneColor` in the player color; `0x4066d2` and `0x4066e4` read header bytes 0 and 1 of the figure as signed offsets for the second figure (in `Gfx_DrawSettler`).
- `0x4075ac`: loads the palette of entry 3998 through `Palette_Load`, before the first screens (in `Platform_RunGame`).
- `0x41ea7c`, `0x41eaaa`: draw entry 40 and entry 41 of the logo (in `0x41ea59` and `StartScreen_LogoStep1`).
- `0x41ee33`: draws each entry of the list at `0x674824`, entries 42 to 57 (in `StartScreen_DrawList`).
- `0x420d97`: the draw call of each list piece, entries 1780 to 1805 (in `View_DrawFrameList`).
- `0x42105f` to `0x4213e9`: the draws of entries 600 to 603; `0x421251` to `0x42136d`: the draws of entries 3880 to 3882 (in `View_DrawFrameBorders`).
- `0x421412` to `0x42152a`: the draws of entries 660 to 663 (in `View_DrawPanelFrames`).
- `0x425926`: draws image 42 plus an index of 0 to 15 through `Gfx_DrawSprite`, in palette 3 (in a code piece after `Game_InitSettings` that it jumps out to and back from; no Ghidra function).
- `0x44d157`: draws raw image 1750 plus a byte through `Gfx_DrawSprite` (in `Msg_RunPlayerTimers`).
- `0x44d24f`: draws raw images 1782 to 1785 through `Gfx_DrawSprite` (in `Msg_DrawIcon`, `0x44d1c0`).
- `0x44d2e8`: draws raw images 1782 to 1785 through `Gfx_DrawSprite` (in `Msg_DrawIconAlt`, `0x44d270`).
- `0x44da9e`, `0x44dac8`: forms the shadow entry (index plus 1500), then the sprite entry (index plus 1250) (in `Gfx_DrawObjectSprite`).
- `0x44dba2`, `0x44dbf2`, `0x44dc42`, `0x44dcfd`, `0x44dd4d`, `0x44dd9d`, `0x44dded`, `0x44de3d`: call `Gfx_DrawSpriteBase320` with an object byte masked to 0 to 31, entries 320 to 351 (in `Render_DrawFlag`).
- `0x44de86`: draws raw image 870 plus a tile index through `Gfx_DrawSprite` (in `0x44de56`).
- `0x44e0d1`: calls `Gfx_DrawSpriteBase320` with a flame's size byte (0 or 8, from the lists at `Gfx_SpriteLists`) plus a phase of 0 to 7 plus 136, entries 456 to 471. Lies in the burning branch (`0x44dedc` to `0x44e113`) of `Building_Draw` (`0x44e329`), which jumps there at `0x44e37f` ([Removal](removal.md#the-burning-draw)).
- `0x44ff24`, `0x44ff3f`: forms the shadow entry (index plus 1500, drawn by `0x406210` at `0x44ff2a`), then the sprite entry (index plus 1250, drawn by `Gfx_DrawSpriteGrowing` at `0x44ff45`), in `Gfx_DrawGrowingWithShadow` (`0x44fee2`).
- `0x45006a`: stores shadow entry 4 for the call to `Gfx_DrawShadow` at `0x45007d`; `0x450128` to `0x45014c`: adds a word of the table `Settler_FigureOffsets` to both entry fields (in `Gfx_DrawSettlerRecords`).
- `0x450ada` (in `0x450a8f`): calls `Gfx_DrawSpriteBase320` with a run-time list word; not bounded. The routine is called from `Render_DrawViewLayers`.
- `0x450fc5` (in `Render_DrawCursorList`): calls `Gfx_DrawSpriteBase320` with a word of the road cursor's list: 32 or 33, 44, 45, or 39 plus a height difference, the entries 352, 353, 364, 365, and 355 to 363 for a difference up to 4 either way ([Roads](roads.md#the-road-markers)).
- `0x450f2f` (in `BuildHelp_DrawRowMarkers`): calls `Gfx_DrawSpriteBase320` with the build marker, 47 to 50, so the entries 367 to 370 ([Build sites](build-sites.md#the-build-site-overlay)).
- `0x452394`, `0x452400`, `0x452443`: draw raw images 1, 5 to 11, and 15 to 21 through `Gfx_DrawSprite` under palette 3997 (title scene). Code not covered by a Ghidra function; containing routine not established.
- `0x45cf10`: draws raw images 660 to 663; `0x45cf57` to `0x45d02c`: 670 to 677 (in `Panel_CopyViewToScreen`, `0x45ce7b`).
- `0x467bd4`: draws the raw image of a tile index plus 870 through `Gfx_DrawSprite` (in `0x467ba4`).

### Views, panels, and drawing

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x440aae` | `Ui_HandleViews` | For each view, runs the start-screen click handler or the in-game click and panel handlers. | inferred | game | Called by `Main_Loop`. |
| `0x440b01` | — | The handlers of one view: the start-screen click handler, or the game view's click (`View_HandleClick`) and panel handlers; where bit 2 of the view's byte 1 is set, clears it and runs `Road_UpdateCursor`, `0x44c768`, and `View_PlaceCursorList`. | confirmed | game | Called by `Ui_HandleViews`. See [Roads](roads.md#the-road-markers). |
| `0x44c768` | — | Writes the panel's button list at view `+0x60`: one list where bit 5 of the state's byte `+0x37e` is set, another in road mode, and otherwise the one the handler of the jump table at `0x44c80f` writes for the player's byte `+0x100`, with a pointer to view `+0xa4` for the road cursor's list. In road mode it leaves the list at `+0xa4` alone. | confirmed | game | Called by `0x440b01`, `View_RunButtonAction`, `Flag_PlaceFromButton`, `Castle_PlaceFromClick`, `Click_Remove`, and `Click_RemoveRoad`. See [Roads](roads.md#the-road-markers). |
| `0x447956` | `Switch_AcceptGoods` | Storage panel action 195: clears bits 0 and 1 of the item's byte 1 and sets bit 7 of the flag's `+0x44`; the item and flag come from the player's selected node through `0x447c38`. | confirmed | game | [The switches](storehouse.md#the-switches); in the table at `0x44668c`. |
| `0x4479a3` | `Switch_RefuseGoods` | Action 196, with the second pointer button held: sets bit 0 and clears bit 1 of byte 1, clears bit 7 of `+0x44`, and runs `0x4311e6`. | confirmed | game | [The switches](storehouse.md#the-switches). |
| `0x447a35` | `Switch_EmptyGoodsOut` | Action 197, with the second pointer button held: sets bits 0 and 1 of byte 1, clears bit 7 of `+0x44`, and runs `0x4311e6`. | confirmed | game | [The switches](storehouse.md#the-switches). |
| `0x447ac7` | `Switch_AcceptSettlers` | Action 198: clears bits 2 and 3 of byte 1 and sets bit 7 of the flag's `+0x42`. | confirmed | game | [The switches](storehouse.md#the-switches). |
| `0x447b14` | `Switch_RefuseSettlers` | Action 199, with the second pointer button held: sets bit 2 and clears bit 3 of byte 1, clears bit 7 of `+0x42`, and runs `0x4310bd`. | confirmed | game | [The switches](storehouse.md#the-switches). |
| `0x447ba6` | `Switch_EmptySettlersOut` | Action 200, with the second pointer button held: sets bits 2 and 3 of byte 1, clears bit 7 of `+0x42`, and runs `0x4310bd`. | confirmed | game | [The switches](storehouse.md#the-switches). |
| `0x447c38` | `Panel_SelectedStorageItem` | Resolves the player's selected node (`+0xfc`, `+0xfe`) to the building there, its item (`+0xe`), and the item's flag, for the six switch handlers. | confirmed | game | [The switches](storehouse.md#the-switches). |
| `0x4310bd` | `Flag_ReleaseSettlers` | The settlers part of `Flag_ReleaseGoods`: a settler whose target is the flag, on its way in state 2, 1, or `0xf` (5 or 7 with next state 2), gets mode `0xfe` and target 0 and picks a storage again. | confirmed | game | Called by `0x447b14`, `0x447ba6`, and `Flag_ReleaseGoods`. |
| `0x4311e6` | `Flag_ReleaseCarrierGoods` | The carriers' goods part of `Flag_ReleaseGoods`: goods with the flag as destination lose it (state 3 or `0xd`, or 5 or `0xb` with next state `0xd`), then the shared tail `0x43144f`: the goods on the flags and the storage items' outstanding slots. | confirmed | game | Called by `0x4479a3`, `0x447a35`, and `Flag_ReleaseGoods`; ported as `Removal.ReleaseCarrierGoods` (the switch) and in the take-down's release. |
| `0x43584a` | `Settler_Wander` | State `0x49`: the walk of a settler a storage emptied out (mode `0xfd`): two draws of the generator, each byte masked with 15 and moved 8 to 15 nodes away, redrawn until the node has no object and a height; then state `0x10` (`0x35` for the knights) with the offsets as the walk. | confirmed | game | [The switches](storehouse.md#the-switches); reached from `0x43de51`. |
| `0x44591d` | `Panel_HandleClick` | Hit-tests a panel's buttons and dispatches the action through the table at `0x44668c`. | inferred | game | Called by `0x440c24` and `StartScreen_HandleClick`. |
| `0x451355` | `Panel_Update` | For each view, runs the handler of the requested or current panel screen. | inferred | game | Called by `Main_Loop`. |
| `0x45ce5a` | `Panel_CopyToScreen` | For each view, copies the panel into the view's screen. | inferred | game | Called by `Main_Loop`. |
| `0x44d38d` | `Render_DrawMapView` | Draws the map of each view: names the view record at `+0x78` of the game state block as the view and runs `Render_DrawViewRows`, then the same for the view record at `+0x7c`. It calls nothing else. | confirmed | game | Called by `Main_Loop` in a game, before `Render_DrawViewOverlay`. See [Build sites](build-sites.md#the-build-site-overlay). |
| `0x44d3ae` | `Render_DrawViewRows` | Walks the rows of one view two at a time and runs `Render_DrawRowTiles` for each. | confirmed | game | Called by `Render_DrawMapView`. See [Map objects](map-objects.md). |
| `0x44d77e` | `Render_AddWaitingCarrier` | Appends a draw record (the low two bits of record B byte 1, the figure word, x, y) to the list at `Render_WaitingCarriers` for a tile whose record B byte 1 has bit 7 set. Where bit 6 of the tile's record A byte 0 is set, the figure word is `0x203` and the position the tile's (x the column counter times 8, y the row position less 4 times the height). Otherwise it takes a phase word from `Render_WaitingCarrierPhases` by bits 2 to 5 of the tile record's address (`0x44d832`), adds the clock (`+0x206`), shifts right 2, masks with `0xfe`, and takes that byte offset in `Render_WaitingCarrierFigures` as the figure word (`0x44d85d`). It then adds the two signed bytes of `Render_WaitingCarrierOffsets` at twice the low six bits of record A byte 0 to the position (`0x44d9b2`). | confirmed | game | Called at `0x44d5ef` by `Render_DrawRowTiles`. It does not look at the settler's job, so the word `0x203` is a waiting boatman's boat on a node with the mark. [Carriers](carriers.md#drawing). |
| `0x44d5b4` | `Render_DrawRowTiles` | Draws the tiles of one row from west to east. For each tile it first reads byte 1 of record B (at the state's `+0x36` from the tile's record) and calls `Render_AddWaitingCarrier` where bit 7 is set (`0x44d5ef`). Then, for the object code in byte 3 of record A: no sprite for 0, other routines for 1 to 7, the animated or still sprite through `Gfx_DrawObjectSprite` from 8 on. It starts the list at `Render_WaitingCarriers` and ends it with `0xffff`. | confirmed | game | Called by `Render_DrawViewRows`. See [Map objects](map-objects.md). |
| `0x44e329` | `Building_Draw` | Draws the building of a tile. A building marked as taken down (status bit 5) jumps at `0x44e37f` to the burning branch at `0x44dedc`: the sound `0x54` request, the countdown taken down by the clock and written back with the stamp (nothing drawn where it borrows), the building through `Building_DrawByType` (`0x44dfc2`), then its flames from `Gfx_SpriteLists` (`0x44e0d1`). Any other building is drawn by its type through the jump table at `0x44e3aa`. | confirmed | game | Called by `Render_DrawRowTiles`. [Removal](removal.md#the-burning-draw). |
| `0x44e385` | `Building_DrawByType` | The tail of `Building_Draw` that draws a building by its type byte (with the construction bit) through the jump table at `0x44e3aa`. | confirmed | game | Called at `0x44dfc2` by the burning branch of `Building_Draw`. |
| `0x44e64b` | `Building_DrawBoatBuilder` | The draw stub of the building type 3: the object 174 (`0xae`), then, where byte 9 of the building is not 0, the sprite of the good 174 plus byte 9 at the column times 8 plus 6, 13 below the row ([The boat builder](boat-builder.md#drawing)). | confirmed | game | Entry 3 of `0x44e3aa`; `ObjectSprites.BoatEntry`. |
| `0x450a35` | `Render_DrawViewOverlay` | Runs `Render_DrawViewLayers` for the first view and then for the second (the view records that the game state block's `+0x78` and `+0x7c` name). | confirmed | game | Called by `Main_Loop` in a game. |
| `0x41f86b` | `View_Setup` | Sets up a view record at the start of a game: clears byte 0 and byte 1, then sets byte 0 bit 4 and byte 1 bits 1 and 2, names the player block (`+0x82`), and points the build-marker buffer (`+0xda`) at a buffer of the game state block (`+0x100`). The build-site overlay starts off. | confirmed | game | Called by `0x41f7b9`. |
| `0x427133` | `Render_RedrawViewBase` | Unless view byte 0 bit 0 is set, redraws the base of one view (`0x427360`, `0x427375`, `0x427507`, `Render_DrawRoadsAndBorders`) and clears view byte 0 bit 7, so the next frame judges the build markers again. | inferred | game | Called by `Input_ApplyPointerMotion`. |
| `0x450a56` | `Render_DrawViewLayers` | The overlay of one view: draws nothing where view byte 0 bit 0 is set; otherwise the build markers (`BuildHelp_DrawMarkers`) while bit 6 is set, then the sprite lists of `Render_DrawCursorList` and `0x450a8f`. | confirmed | game | Only caller is `Render_DrawViewOverlay`. See [Build sites](build-sites.md#the-build-site-overlay). |
| `0x450ae7` | `BuildHelp_DrawMarkers` | Draws the build marker of every node in the view's window of nodes for the view's player (view `+0x82`): saves the player's node and result (`+0xfc` to `+0x102`), runs `BuildHelp_DrawRowMarkers` for each half row, restores them, and sets view byte 0 bit 7. | confirmed | game | Only caller is `Render_DrawViewLayers`. See [Build sites](build-sites.md#the-build-site-overlay). |
| `0x450d85` | `BuildHelp_DrawRowMarkers` | Draws the build markers of one row of nodes: per node, judges it with `BuildSite_Evaluate` (keeping the player's byte `+3`) and stores the marker in the view's buffer (`+0xda`), or reads the stored marker while view byte 0 bit 7 is set, then draws a marker that is not 0 through `Gfx_DrawSpriteBase320`, raised by the node's height times 4. | confirmed | game | Called by `BuildHelp_DrawMarkers`. See [Build sites](build-sites.md#the-build-site-overlay). |
| `0x450f6e` | `Render_DrawCursorList` | Draws the road cursor's list, above the build markers: up to seven entries of the list at view `+0xa4`, each a sprite-list word and a position. The list is empty where its first byte is negative, and an entry with the word 0 draws nothing. `View_Setup` fills the words with 32 and 33. | confirmed | game | Called by `Render_DrawViewLayers`. See [Roads](roads.md#the-road-markers). |
| `0x450a8f` | — | Draws the second sprite list of a view, after `Render_DrawCursorList`: the entries of the list that view `+0x1aa` points to, each a position and a sprite-list word, as many as the count at `+0x1ae` plus 1 (none at -1). `View_Setup` and `0x4409d5` set the count to -1. What the list shows is open. | confirmed | game | Called by `Render_DrawViewLayers`. See [Build sites](build-sites.md#the-build-site-overlay). |
| `0x44d2fc` | — | For each view, copies a rectangle from the surface at `+0x108` into the view's screen. | unknown | game | Called by `Main_Loop` in a game. |
| `0x424d87` | `Minimap_Build` | Writes one byte per tile from terrain and height to the buffer at `+0x8c`. | inferred | game | Called by `MapGen_Generate` and `Game_ResumeLoaded`. |
| `0x406500` | `Gfx_CopyRect` | Copies a rectangle between two surfaces. | confirmed | platform | Called by panel and view code. |
| `0x4060b0` | `Gfx_DrawSprite` | Finds a raw image by its entry number and draws it opaque to the surface through `Gfx_BlitRaw`. | confirmed | platform | 55 call sites in 13 callers. See [Graphics images](graphics-images.md). |
| `0x420cc5` | `View_DrawFrameList` | Sets bit 0 of `+0x383`, picks one of the four piece lists of `View_FramePieceLists` by `Game_Flags` bit 7 and `Game_ModeFlags` bit 2 (surface record `0x674506` or `0x6744b6`), and draws each entry, x, y triple through `Gfx_DrawSprite` until a negative entry. | confirmed | game | Called by `0x41e6c0`, `Game_Start`, `0x41f4d7`, and `0x447200`; entries 1780 to 1805. |
| `0x420d9f` | `View_FramePieceLists` | Data: four lists at `0x420d9f`, `0x420e19`, `0x420eab`, `0x420f25` of entry, x, y words ended by a negative entry; one view or two, each on either surface record. | confirmed | game | Selected by `View_DrawFrameList`. |
| `0x421021` | `View_DrawFrameBorders` | Draws the screen frame pieces 600 to 603 at fixed positions, with a variant when `Game_Flags` bit 7 is set and extra pieces 3880 to 3882 when `Game_ModeFlags` bit 2 is clear. | confirmed | game | Called by `0x420fff`. |
| `0x4213ef` | `View_DrawPanelFrames` | Draws pieces 660 to 663 into the surface records `0x67457e` and `0x674592`. | confirmed | game | Called by `0x420fff`. |
| `0x43fed8` | `Settler_FigureJob11` | The figure handler of job 11, the fisher: adds `0x2c00`, `0x2f00`, `0x2c80`, or `0x2d80` to the figure byte. | confirmed | game | Reached by the stub at `0x43f79c` from `0x43f537`. The walk is confirmed by the `job11` recording of the `draw:` verb. The other adds are read from the code only. |
| `0x4404ab` | `Knight_FigureLevel0` | The figure handler of the knight of level 0, the first of five that follow at 0x33 bytes (the stubs of jobs 22 to 26): a figure byte below 0x80 takes the level's walk add, one from 0x80 below 0xc0 the call `0x440611` and then the level's fight add, one from 0xc0 the level's high add. | confirmed | game | Reached by the stub of job 22 from `0x43f537`. The fight and high adds are confirmed by the `fight` recordings of the `draw:` verb (`src/Import.HistoryEdition.Tests/fight-draws.txt`). |
| `0x4405aa` | `Knight_FigureDying` | The figure handler of job 27, the dying figure of the knight that lost a fight: adds one constant to every figure byte (the immediate at `0x440606`). | confirmed | game | Confirmed by the `fight` recordings. |
| `0x440611` | `Knight_FightSound` | Called by a knight's figure handler for a figure byte of the fight band: where the knight's opponent is in a blow state (0x30 or 0x3c) it starts a sound once, by the opponent's timer and a bit of its first byte. | inferred | game | Read from the code only; it changes no figure word. |
| `0x441062` | `Msg_HandleOpenClick` | While the game runs, opens the current message (`0x4415c0`, then `0x441ba2`); on some panel screens (`0x17` to `0x1a`, `0x22`, `0x23`, `0x25`) asks for sound 4 instead. | inferred | game | Called by `View_HandleClick`. |
| `0x44126d` | `Msg_StepNext` | Steps the player's message index (`+0x172`, up to `0x40`) and reads the next slot; sound 4 where a second view swap blocks it. | inferred | game | Called by `View_HandleClick`. |
| `0x4415c0` | `Msg_Open` | Reads the first message slot of the player block (`+0x1df4`) and sets the view up by its type. | inferred | game | Called by `0x441062`. |
| `0x441987` | `Panel_Reset` | Clears bit 6 of the view's byte 1, writes 10, 12, 14 into the list at view `+0x62`, sets bits 1 and 2, and sets the panel screen (`+0x72`) to 0. `0x441b31`, `0x441ba2`, `0x441d2e`, and `0x442509` are byte-identical copies. | confirmed | game | Called by `View_RunButtonAction` and `0x44362b`. |
| `0x441b31` | — | Byte-identical copy of `Panel_Reset`. | confirmed | game | Called by `View_RunButtonAction`. |
| `0x441ba2` | — | Byte-identical copy of `Panel_Reset`. | confirmed | game | Called by `View_RunButtonAction` and `0x441062`. |
| `0x441d2e` | — | Byte-identical copy of `Panel_Reset`. | confirmed | game | Called by `View_RunButtonAction`. |
| `0x442509` | — | Byte-identical copy of `Panel_Reset`. | confirmed | game | Called by `View_RunButtonAction`. |
| `0x443cf0` | `AttackWindow_Open` | The branch of `View_HandleClick` for a click on a node that holds a military building: it needs a guard hut, watchtower, large castle, or castle that is occupied at the enemy distance 3, runs `Map_CountPlayerObjects`, sets the offered count (the total, at most 3, 6, 12, or 20 by the type), and opens the attack window (panel screen `0x14`). The caps are the immediates at `0x443e92`, `0x443ea5`, `0x443eb8`, and `0x443ec4`. | confirmed | game | Inside `0x440c24`. [The attack](military-attack.md#the-click-on-an-enemy-building). |
| `0x444780` | `Map_CountPlayerObjects` | Counts the knights the player can send against the clicked node: walks 32 rings of nodes around it (the ring limit is the compare at `0x4448ed`), calls `0x444954` for each node, and leaves the listed buildings, their number, the four group sums, and the total in player `+0x128` to `+0x132`. | confirmed | game | Called by `View_HandleClick`. [The attack](military-attack.md#the-count-of-knights). |
| `0x444954` | `Map_CountNodeObject` | For a node owned by the player that holds a hut, tower, or large castle not listed yet and not marked as taken down (status bit 5), lists the building and adds the knights above its kept minimum (the table at `0x444b1a`) to the ring's group. | confirmed | game | Called by `0x444780`. [The attack](military-attack.md#the-count-of-knights). |
| `0x444b1a` | — | Data: 15 bytes, the kept minimum of each of the three source types at each of five steps; the room tables of the types. | confirmed | game | Read by `0x444954` and `0x44ad82`. [The attack](military-attack.md#the-count-of-knights). |
| `0x44ab85` | `AttackWindow_Lower` | The window's lowering button: takes one off the count, down to 0. | confirmed | game | Action `0x4a` of the screen's button table (`0x446547`). [The attack](military-attack.md#the-windows-buttons). |
| `0x44abba` | `AttackWindow_SetNear` | The quick button that sets the count to the near group. The next three (`0x44abef`, `0x44ac31`, `0x44ac80`) add the far, the very far, and the last group. | confirmed | game | Actions `0xd3` to `0xd6`. [The attack](military-attack.md#the-windows-buttons). |
| `0x44acdc` | `AttackWindow_Raise` | The raising button: adds one to the count, up to the total and never above 100. | confirmed | game | Action `0x4b`. [The attack](military-attack.md#the-windows-buttons). |
| `0x44ad2b` | `AttackWindow_Attack` | The Attack button: refuses a count of 0, otherwise runs `Attack_Launch`. | confirmed | game | Action `0x4c`. [The attack](military-attack.md#the-windows-buttons). |
| `0x44ad82` | `Attack_Launch` | Visits the listed buildings in order and sends knights out one at a time while a building has knights above its kept minimum and the count is above 0: the weak attackers take the lowest level, the strong the highest. Each knight gets the vector to the target and the state `0x41`. | confirmed | game | Called by `0x44ad2b`. [The attack](military-attack.md#the-launch). |
| `0x44c8cf` | `Panel_WriteButtonList` | Writes a short button list through the EDI block's `+0x24` pointer (0, then 0x10 or 7 by bit 0 of byte 2 of the `+0x30` record) and stores 0x20 and 0x21 through the `+0x28` pointer, the words of entries 0 and 2 of the road cursor's list. | confirmed | game | Only caller is `0x44c80f`; [M3](../milestones/m3-first-loop.md) guesses the build menu. |
| `0x45080d` | `Render_MarkTwoDirty` | Sets bit 0x10 in the bytes that the game state block's `+0x78` and `+0x7c` pointers name, saving and restoring the EDI block's `+0x20`. Meaning of the bit unknown. | confirmed | game | Called by `Road_Cancel`, `Castle_Place`, and `Territory_Update`. |
| `0x4513a8` | `Panel_UpdateView` | The part of `Panel_Update` for one view: runs the handler of the panel screen at view `+0x72`. | inferred | game | Only caller is `Panel_Update`. |
| `0x45ac83` | `Minimap_DrawPanel` | Draws the minimap panel by calling sixteen layer routines from `0x45afcf` to `0x45ccc6`. | inferred | game | Only caller is `0x45591a`; [M13](../milestones/m13-free-play-release.md). |
| `0x45ae45` | `Minimap_DrawTiles` | Part of the minimap panel; draws raw images through `0x44de56`. | inferred | game | Only caller is `0x45591a`. |
| `0x45afcf` | — | First layer routine of `Minimap_DrawPanel`; calls `0x406790`. | unknown | game | Only caller is `Minimap_DrawPanel`. |
| `0x45bb96` | — | A layer routine of `Minimap_DrawPanel`; calls `0x406790`. | unknown | game | Only caller is `Minimap_DrawPanel`. |
| `0x45ce7b` | `Panel_CopyViewToScreen` | The part of `Panel_CopyToScreen` for one view: copies the panel through `Gfx_CopyRect` and draws raw images 660 to 677 through `Gfx_DrawSprite` (sites `0x45cf10`, `0x45cf57`, `0x45d02c`). | inferred | game | Only caller is `Panel_CopyToScreen`. |
| `0x4517dd` | `Panel_ShowResult` | The handler of the panel `0x36`, the end of a game. It stops the clock through `Game_Pause`. It reads the winner `+0x5e` to choose the image and the text. Entry inferred. | confirmed | game | Slot `0x45165a` of the jump table at `0x4514b2` in `Panel_UpdateView`. [Statistics and the winner](statistics.md#the-winner). |
| `0x45f961` | `Panel_DrawStateImage` | Draws the raw image 25 plus the state word `+0x5c` at (8, 9) to the surface of the record at EDI `+0x20`, clears bit 1 of the record's byte 1, then runs `Panel_CopyToScreen` and `0x45d716`. Entry inferred. | confirmed | game | Called at `0x451841` and `0x451cd7`; Gfx_DrawSprite at `0x45f9ae`. |

| Address | Name | Role | Status | Layer |
| --- | --- | --- | --- | --- |
| `0x43f4b7` | `Settler_CarriedFigures` | Data: 27 words, one for each good, added to a carrier's figure word; the high byte is the row of the figure bases ([Goods](goods.md#drawing-a-carrier-with-a-good)). | confirmed | game |
| `0x43f4f7` | `Boatman_CarriedFigures` | Data: 27 words, one for each good, the figure word a boatman rows with it in; loaded at `0x43f9f0` ([Carriers](carriers.md#drawing-the-boatman)). | confirmed | game |

Sites:

- `0x43f742`: jumps by job through the table of 8-byte jumps at `0x43f744` to the job's figure routine (in `0x43f537`).
- `0x43f551`: the entry of `0x43f537` that builds the record of another settler (the opponent), taken from a knight's figure handler in a blow state; `0x4408ed` is where that record is finished (in `Settler_BuildRecord`).
- `0x43f904`: loads the carried-goods table at `0x43f4b7`; `0x43f92a`: the jump out at the end (in `Carrier_FigureWord`).
- `0x43f952` and `0x43fa7c`: add the word on land and in the empty boat. `0x43f9f0`: loads the table at `0x43f4f7` (in
  `Boatman_FigureWord`).

### Simulation

The simulation runs while `Game_Flags` bit 3 is set. Each phase from 0 to 31 processes one slice of
each item table ([How a pass walks a table](item-tables.md#how-a-pass-walks-a-table)).

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x4291c2` | `Sim_StepPhase` | Advances `Sim_Phase` and calls the routine for the new phase. Phases 0 to 31 use the table at `0x42923c`: the per-player update for player `phase & 3`, skipped while the clock step is 0 or `Table70_Count` is 50 or more. Phase 32 and up use the table at `0x4292ee`. The random draws happen in those phase-table routines ([Timing](timing.md#rules-that-count-passes)). | confirmed | game | Called by `Main_Loop`; tables at `0x4292ee` and `0x42923c`. |
| `0x474da3` | `Ai_UpdatePlayer` | The computer opponent's survey: tries `8 * (width / 32) * (height / 32)` random nodes (two `Rng_Step` draws each, high word first, masked to the node offsets of record A), and ends at the first node that passes. A free node of the player's own land (nobody's before its castle) is judged by `0x44b63a`; with a node state of 5 or more and a site, it takes the goal mask of `0x475230`, runs `Ai_RunSearches` and `Ai_ChooseGoal`. A node of another player with a finished, occupied military building of enemy distance 3 and own land within 258 spiral entries runs the searches of class 0 and `Ai_RunActions` ([Computer survey](computer-survey.md#the-survey)). | confirmed | game | Reached from `Ai_PhaseUpdate` (`0x429580`); calls `Rng_Step`, `0x44b63a`, `0x478f2b`, `0x47619e`, `0x4754b0`. |
| `0x475230` | — | Data: the goal masks of the site classes 1 to 5, five dwords. | confirmed | game | Read at `0x474f6f`. |
| `0x44b63a` | `BuildSite_EvaluateAt` | The evaluator entered with a node offset in register `+0x1c` (the survey's): sets bit 1 of byte 3 of the player block, clears the node state and the site, builds the 37 node offsets and goes on at `0x44ba52`; the caller has tested the node's owner, object, and roads. | confirmed | game | Called by `Ai_UpdatePlayer`. |
| `0x46414d` | `Table70_Pass` | Processes the phase's slice of `Table70` (the flags whose slot divided by 32, modulo 32, is the phase, phases 0 to 31): for each flag in use, its goods (not read), then through `0x464c36` its roads. | confirmed | game | Called by `Main_Loop`. [Carriers](carriers.md#the-flag-pass). |
| `0x464c36` | `Flag_VisitRoads` | The part of `0x46414d` after a flag's goods: for each direction from north to east that holds a road, sets the flag status bit of a road that holds a carrier and is not busy, and asks `0x42b455` for a carrier for a road whose byte shows none, unless the flag's status bit 7 says a request found none since the retry scan. A busy road (three or more goods heading along it, byte `+0x219` of the load) sets no bit and asks for another carrier unless one is on the way or its carriers equal `Road_CarrierCapacities` (read at `0x465189`); at a flag with 7 or more goods (`+0x24e`) the bits of the busy roads and of the roads that just asked go out at `0x46520b`. The same Ghidra function holds the end of a good's direction step: at `0x46501a` a good given a road on which another good waits takes the waiting place only with a higher transport priority ([Goods](goods.md#the-turn-of-a-flags-goods)). | confirmed | game | Called by `0x46414d`. [Carriers](carriers.md#the-flag-pass), [A busy road](carriers.md#a-busy-road). |
| `0x464bb2` | `Flag_SeedRoadSearch` | Seeds the search for a good's direction with the flag's carrier roads, by the number of goods heading that way ([Goods](goods.md)). | confirmed | game | Called by `Table70_Pass`. |
| `0x462ca4` | `Good_ReleaseRequest` | Gives back the request of a good that cannot reach its destination; a storage counts none ([Goods](goods.md)). | confirmed | game | Called by `Good_CountLost` and `Flag_VisitRoads`. |
| `0x45d3ea` | `Flag_StorageSearch` | Searches level by level from a flag over the roads that hold a carrier for the flag of a storage, and answers the building's flag word or none. A flag is a storage's when bit 7 of its byte `+0x44` is set (the castle's placement and a storehouse's keeper write it); the search answers none at once where its start flag has the bit, a good on a storage's own flag included, and else answers the first marked flag it reaches ([Storehouse](storehouse.md#the-searches)). It saves and restores the work register that the road choice of a good with no storage reads ([Goods](goods.md#the-road-of-a-good-that-reaches-no-storage)). | confirmed | game | Called by `Table70_Pass`. |
| `0x42abac` | `Players_CheckWarnings` | Calls `Player_CheckWarnings` (`0x42abed`) for the four player blocks, from the phase 32 routine `0x42965c` after the morale, the settler caps, and `0x42a74a`. | confirmed | game | Called by `0x42965c` ([The emergency program](emergency-program.md)). |
| `0x42abed` | `Player_CheckWarnings` | The player check of the emergency program, run for each player block by `0x42abac` in the phase 32 routine: sets the plank and stone shortage flags of byte `+0x163` from the counts at `+0x14` and `+0x18` of the `Table120` item that the player word `+0x108` names (the castle's; no other storage counts), posts messages 10 and 11 through `Msg_Post`, pays back the owed planks and stones, and notes the first woodcutter, sawmill, and stonecutter as ready ([The emergency program](emergency-program.md)). | confirmed | game | Only caller is `0x42abac`. |
| `0x42cb2d` | `Table18_Pass` | Processes the phase's slice of `Table18` (slots `32 * phase` on, in groups of 32 every 1024): a finished building goes to its type's handler through the table at `0x42cd1d`, a building under construction to the countdown. | confirmed | game | Called by `Main_Loop`. [Settlers](settlers.md#the-pass). |
| `0x42f3d9` | `Table16_Pass` | Processes the phase's slice of `Table16`: the slots whose number is the phase modulo 16 plus a multiple of 16, each through `0x42fc81`. | confirmed | game | Called by `Main_Loop`. [Settlers](settlers.md#the-pass). |
| `0x42f4f1` | `View_BuildSettlerRecords` | For each view (the pointers at `+0x78` and `+0x7c` of the game state block), runs `0x42f512` with the view at `+0x20` of the EDI block. So a settler on a shown tile takes one more turn every pass, others every 16th, and gets a draw record. | confirmed | game | Called by `Main_Loop`. Run by the `draw:` verb ([Settlers](settlers.md#the-draw-path-emulated)). |
| `0x42f512` | `View_ScanSettlers` | One view: returns for a hidden view (bit 0 of its byte 0); clears the row lists (`0x4409d5`); scans the nodes of the view row by row (two rows a step, the columns from the view's west edge) for the settler word of each node (`+2` of the second layer); for each settler runs its turn (`0x42fc81`) and builds its record (`0x43f537`); ends the row lists with `-1` (`0x440a53`). | confirmed | game | Called by `0x42f4f1`. |
| `0x43f537` | `Settler_BuildRecord` | Builds the draw record of the settler at the item pointer. It ends at once unless the node's settler word is the settler's slot. It takes the view row: the view's `+0x4c` plus the node's row plus the signed byte of the frame in the table at `0x43f402`. It takes the position `(32 x - 16 y + view +0x9a, 20 y + view +0x90 - 4 * height - 2)`. It takes the triple of the sequence of its frame (entry 2, through `+0xb0`) at 3 times the timer shifted right 3. Then it jumps to the job's handler (`0x43f744`). The handler appends (flags, figure word, x, y) to the row's list at `+0x92` of the view if the row is below the view's `+0x50`. | confirmed | game | Called by `0x42f512`. |
| `0x43f402` | `Settler_FrameRows` | Data: 181 signed bytes, one for each frame of a settler (up to the table at `0x43f4b7`): what `0x43f537` adds to the row of the record; -1 for the frames 9 to 26, 63 to 80, 121 and 122, and 125 to 128, else 0. | confirmed | game | Read by `0x43f537`. `RuleTables.FrameRows`. |
| `0x4286d8` | — | Runs `0x428728`, `Sound_RunAmbient`, and `0x428d10`, then `Player_MakeSettlers` for each player block. | unknown | game | Called by `Main_Loop`. |
| `0x428728` | `Sim_ClearRetryBits` | First tells a declared winner. Where `+0x381` is set and view 0 shows no panel that forbids it, it clears the byte and asks for the panel `0x36` ([Statistics and the winner](statistics.md#the-winner)). Each pass clears bit 2 of the status of a window of `Table18` buildings from a cursor (`+0x54`, the window `+0x52`, stops after 10 set bits), and bit 7 of the flag status of a window of `Table70` (cursor `+0x56`). | confirmed | game | Called by `0x4286d8`. [Settlers](settlers.md#the-retry-scan). |
| `0x42be63` | `Building_RequestWorker` | A building asks the storages for a settler of the job in the registers. The search runs over the flags that land roads join (byte `+4` of a flag item), from the building's flag. At a storage flag (bit 6 of the flag's byte `0x42`, tested at `0x42c046`; [The searches](storehouse.md#the-searches)) it takes the waiting settler of the job (state 15, mode 255, target the building's flag). It can also make one of a jobless settler and a tool from the stock ([the worker request](construction.md#the-worker-request)). It tests no player: the search follows the roads from the building's flag, and the player of the building's item (byte 4, two low bits) only picks the block whose counts it moves. With the job -1 (a military building's request) it takes the waiting knight of the highest level (words `0x76` down to `0x6e` of the storage item). Else it makes a knight of a jobless settler with a sword and a shield ([Military buildings](military-buildings.md#the-request-for-a-knight)). The scratch word it counts down (`0x42c720`) tells the caller how the search ended ([What a request leaves](construction.md#what-a-request-leaves)). | confirmed | game | Called by the building handlers (`0x42e0b8` and its siblings through `0x42cd1d`) and by `0x42d55f`. [Settlers](settlers.md#the-request). |
| `0x42b455` | `Road_RequestCarrier` | A land road asks the storages for a carrier: the search of `0x42be63` started at both ends of the road marks every flag with the end it was reached from; at a storage's flag (bit 6 of byte `0x42`, tested at `0x42b67b`; [The searches](storehouse.md#the-searches)) it takes the waiting settler of job 0, or makes one of a waiting settler of job 21 (no tool), sends it (state 15, mode the direction of the road at the end the storage's flag was reached from, target that end's flag), and sets bit 7 of the road byte at both ends. | confirmed | game | Called by `0x464c36`. [Carriers](carriers.md#the-request). |
| `0x42b4bc` | `Road_RequestBoatman` | The same search for a water road (the flag item's `+4` bit of the direction clear): it asks for a settler of job 1 and, failing that, for a settler of job 21 and a unit of good 9, the boat (the count at `+0x16` of the storage item, entry 8: [Castle](castle.md)). The search, the busy rule, and the failure bit are the carrier's. | confirmed | game | Called by `0x464c36`. [Carriers](carriers.md#the-boatman). |
| `0x43ad78` | `Settler_WalkRoad` | State 3: a carrier on its road. When the timer has run out it steps from a flag in the direction of its heading or from a road node in the road's other direction, through `0x43b788` and its siblings (the entries of the table at `0x43b508`); a step from a road node that would end at a flag is its last, and a carrier that carries a good, or finds a good waiting for its road at that flag, steps onto the flag. On a flag it delivers a good it carries to the flag's own destination (`0x43c45e`, state 0xe) or swaps goods with the flag (`0x43af07`). It then steps out through the table at `0x43b423`. That path leaves out the check for the flag at the end of the road. | confirmed | game | Entry 3 of `0x42fca1`. [Carriers](carriers.md#the-carriers-walk), [Goods at a flag](goods.md#the-carriers-exchange-at-a-flag). |
| `0x43c4ea` | `Settler_DeliverGood` | State 0xe (entered at `0x43c45e`): the carrier on a building's flag. When the timer has run out, a good carried gains `0x0f` in byte 8 or 9 of the building's item and, on a carry out of the byte, one in the building's storage word for the good (at most 50000); then the frame is turned round and, at the next run-out, the carrier takes state 3 again. | confirmed | game | Entry 0xe of `0x42fca1`. [Goods at a flag](goods.md#the-delivery-into-the-castle). |
| `0x43b788` | `Settler_StepRoadEast` | The step east of `Settler_WalkRoad` (the siblings `0x43b9eb`, `0x43bda1`, `0x43c008`, `0x43c156`, `0x43c29c` step south-east, south, west, north-west, north): the carrier next to the flag at the end of its road takes state 0x42; a free node is stepped to as in state 2; an occupied one is marked in the heading (the direction less 6) and tried again, or, on a step east, south-east, or south, swapped with a settler coming the other way. | confirmed | game | Entries of the table at `0x43b508`. A step tried again enters through the table at `0x43adea`. A step out of a flag enters through the one at `0x43b423`. Both tables hold `0x43b83a` and the matching points of the siblings, after the check for the flag at the end of the road. The step leaves byte 15. [Carriers](carriers.md#the-carriers-walk). |
| `0x42ff81` | `Settler_CarrierWaits` | State 0x42: a carrier waits next to a flag at the end of its road. A good waiting at the near flag or at the far end of the road sends the carrier on (state 0x43, which `0x43001a` runs at once, then state 3); else the item does not change. In the state `0x43` part (`0x43001a`), where its node's settler word is 0, it clears byte 1 of record B of the node and takes the node. | confirmed | game | Entry 0x42 of `0x42fca1`. [Carriers](carriers.md#the-carriers-walk), [Goods at a flag](goods.md#the-carrier-told-to-fetch). |
| `0x42ca7a` | `Route_NextGeneration` | Counts the generation (`+0x26e`) that marks the flags a search has reached; when it wraps, clears the mark of every `Table70` item. | confirmed | game | Called by the searches and by `0x42965c`, `0x45d3ea`, `0x46414d`. |
| `0x42fc81` | `Settler_Dispatch` | Runs the turn of the settler at the item pointer: jumps through the table at `0x42fca1` (8 bytes an entry) by the state byte (item `+0xa`). | confirmed | game | Called by `0x42f3d9` and `0x42f512`. |
| `0x438df7` | `Settler_KeepStorage` | State `0xc`: a storage's keeper, when his timer has run out, no settler is leaving (`+0x4a`), and the first outstanding slot holds a good, takes the good and its destination, moves the second slot up, and steps out through `0x43e228` ([The keeper](storehouse.md#the-keeper)). | confirmed | game | Entry `0xc` of `0x42fca1`; the engine's `CastleRoster.KeepStorage`. |
| `0x438eeb` | `Settler_WaitInStorage` | State 1: a settler in a storage enters its slot in the storage's list of waiting settlers by its job (`+0x42` plus twice the job); the knights' jobs take their own branches. | confirmed | game | Entry 1 of `0x42fca1`. |
| `0x43f17a` | `Settler_StandByCastle` | State 10: the first settler of the castle adds the elapsed units times 128 to the castle's build progress (`+0xc`); when it wraps the castle stands (type byte bit 7 off), the settler word of the castle's node becomes 0, and the settler takes state 12. | confirmed | game | Entry 10 of `0x42fca1`. |
| `0x43dd4a` | `Settler_LeaveBuilding` | State 15: a settler of a storage steps south-east onto the building's flag when that node and the door node are free, takes the time of the step times the door's speed, and waits it out in state 5. | confirmed | game | Entry 15 of `0x42fca1`. |
| `0x43dceb` | `Settler_WaitStep` | State 5: takes the elapsed units off the timer (`+2`) and goes to the state in `+0xf` when they were more than the time left. | confirmed | game | Entry 5 of `0x42fca1`. |
| `0x4398ea` | `Settler_Walk` | State 2: when the timer has run out, chooses the next direction (the road's other direction on a road node, the route search's first direction on a flag, over land roads; with no route the settler gives up what the walk was for, [Water roads](settlers.md#water-roads)), steps through `0x43a64c` and its five siblings, and enters the building at the flag it walks to. | confirmed | game | Entry 2 of `0x42fca1`. [Settlers](settlers.md#the-walk). |
| `0x43a64c` | `Settler_StepEast` | The step east of `Settler_Walk` (the siblings `0x43a7fd`, `0x43a9b0`, `0x43ab63`, `0x43abf9`, `0x43ac8b` step south-east, south, west, north-west, north) with the rest of the walk's turn merged in. | confirmed | game | Entries of the table at `0x43a2d8` and `0x43a3bd`. |
| `0x43c96b` | `Settler_PassDoor` | State 4: waits out the step through a building's door, then runs the job's start routine through the table at `0x43ca54` (8 bytes an entry) when the building's status bit 5 is clear; else the settler takes state 0x19. | confirmed | game | Entry 4 of `0x42fca1`. [Woodcutting](woodcutting.md#the-start-at-the-hut). |
| `0x43cf15` | `Woodcutter_Start` | The start routine of job 5, entry 5 of `0x43ca54`: where the settler is not sent home (mode `0xfe`) it leaves the hut's node and takes state 0x12; sent home, it goes back into the storage's list (state 1). | confirmed | game | Entry of `0x43ca54` for job 5. |
| `0x438b8c` | `Woodcutter_SearchTree` | State 0x12: when the timer has run out, draws a node of the spiral table's entries 1 to 128 around the hut until an object code from 8 to 0x17 stands on it, adding 400 to the timer for each miss until that wraps; on a hit sets the vector to the tree and steps to the flag as state 7 does. | confirmed | game | Entry 0x12 of `0x42fca1`; draws through `0x44257a`. |
| `0x43cfdd` | `Stonecutter_Start` | The start routine of job 7, entry 7 of `0x43ca54`: where the settler is not sent home (mode `0xfe`) it leaves the hut's node and takes state 0x15; sent home, it goes to `0x43cd06`. | confirmed | game | Entry of `0x43ca54` for job 7. [Stonecutting](stonecutting.md#the-start-at-the-building). |
| `0x435b17` | `Stonecutter_SearchHeap` | State 0x15: when the timer has run out, draws a node of the spiral table's entries 1 to 128 around the building until a node with the flag bit 6 clear has an object code from `0x48` to `0x4f` on the node north-west of it, adding 100 to the timer for each miss until that wraps; on a hit sets the vector to that node and goes to `0x43e02e` (the step to the flag, state 7) with the state 0x16 after it. | confirmed | game | Entry 0x15 of `0x42fca1`; draws through `0x44257a`. [Stonecutting](stonecutting.md#choosing-a-heap). |
| `0x436a84` | `Stonecutter_WalkToHeap` | State 0x16: the free walk of `0x436c38`, with a check before each step: where no settler stands on the node north-west of the settler and that node holds a heap, what is left of the vector joins the way back (bytes 13 and 14), the vector is 0, and byte 15 is 8, so the walk has arrived. | confirmed | game | Entry 0x16 of `0x42fca1`; goes on at `0x436c70`. [Stonecutting](stonecutting.md#the-walk-out). |
| `0x438025` | `Stonecutter_FreeWalkArrived` | The arrival of job 7 at the end of the free walk, entry 7 of `0x437dfb`: on the flag (byte 13 equal `0x80`) puts a stone (good 10, `0x438182` through `0x436b46`) on the flag where byte 14 is more than 0 and enters the building; beside a heap steps onto the heap's node where no settler stands on it and the object is still a heap, with the step's time as timer and state 0x17, else turns back with no stone. | confirmed | game | Reached from `0x437ddd`. [Stonecutting](stonecutting.md#the-stone-on-the-flag). |
| `0x435c5c` | `Stonecutter_Cut` | State 0x17: the step onto the heap's node is waited out to its last quarter, then 0x600 units of the stroke (frame `0x7b`), then the heap's object code goes up by one (the code `0x4f` is removed, with bit 6 of the node's flag byte) and the settler steps back south-east, taking three quarters of the step's time, and starts the way back with the stone (state 0x10, byte 13 `0x80`, byte 14 1). | confirmed | game | Entry 0x17 of `0x42fca1`. [Stonecutting](stonecutting.md#the-cut). |
| `0x43fcd8` | `Stonecutter_FigureWord` | The stonecutter's figure handler: a figure byte below 0x80 gets `0x0d00` (`0x43fd7d`), or `0x1200` (`0x43fd55`) on the way back with the stone (byte 13 0x80, byte 14 1, state 0x10) and in the step back off the heap (state 0x17, byte 13 2, `0x43fd72`); a byte from 0x80 gets `0x1280` (`0x43fd2f`). | confirmed | game | Reached by the stub at `0x43f77c`. |
| `0x43d009` | `Forester_Start` | The start routine of job 8, entry 8 of `0x43ca54`: where the settler is not sent home (mode `0xfe`) it leaves the building's node and takes state 0x13; sent home, it goes to `0x43cd06`. | confirmed | game | Entry of `0x43ca54`. [Forestry](forestry.md#the-start-at-the-building). |
| `0x438c9f` | `Forester_SearchSpot` | State 0x13: when the timer has run out, draws a node of the spiral table's entries 1 to 128 around the building until a node whose flag byte (without bit 7) and object byte (without bit 7) are 0 and whose tile and the tile north-west of it have the terrain byte `0x55` comes up, adding `0x2bc` to the timer for each miss until that wraps; on a hit sets the vector to the node, the free walk's state 0x10 as the next state, and steps to the flag as state 7 does. | confirmed | game | Entry 0x13 of `0x42fca1`; draws through `0x44257a`. [Forestry](forestry.md#choosing-a-node). |
| `0x438194` | `Forester_FreeWalkArrived` | The arrival of job 8 at the end of the free walk, entry 8 of `0x437dfb`: at the node (byte 13 not `0x80`) takes the way back as the vector and, where no object stands on the node, waits as state 0x14 (frame `0x79`, timer `0xbf`), else turns back; on the flag (byte 13 equal `0x80`) goes home where byte 14 is negative, else into the building through `0x43c7c2`. | confirmed | game | Reached from `0x437ddd`. [Forestry](forestry.md#waiting-and-planting). |
| `0x4389bf` | `Forester_Plant` | State 0x14: when the timer has run out the first part draws the sapling (`0x67`, or `0x68` where the draw's low bit is set), puts it on the node where no object and no road stands, complements byte 14, and adds `0x80` to the timer; the second part walks him back (byte 13 `0x80`, state 0x10). | confirmed | game | Entry 0x14 of `0x42fca1`; draws through `0x44257a`. [Forestry](forestry.md#waiting-and-planting). |
| `0x4290d5` | `Sapling_GrowFirst` | The handler of the object code `0x67` in the table at `0x428eb8`: one draw; where its bits 8 and 9 are clear the code becomes `0x10` plus the draw's low three bits (bit 7 kept). | confirmed | game | Entry 20 of `0x428eb8`, reached from `0x428d10`. [Forestry](forestry.md#growth). |
| `0x42910f` | `Sapling_GrowSecond` | The handler of the object code `0x68` in the table at `0x428eb8`: one draw; where its bits 8 and 9 are clear the code becomes 8 plus the draw's low three bits (bit 7 kept). | confirmed | game | Entry 21 of `0x428eb8`, reached from `0x428d10`. [Forestry](forestry.md#growth). |
| `0x43fd88` | `Forester_FigureWord` | The forester's figure handler: a figure byte below 0x80 gets `0x0e00` (`0x43fdea`); a byte from 0x80 toggles the sound bit of the settler's byte 0, asks for the sound `0x30`, and gets `0x1080` (`0x43fddf`). | confirmed | game | Reached by the stub at `0x43f784`. |
| `0x43e036` | `Settler_StepToFlag` | State 7: the step from a building's node onto its flag (south-east) when the nodes are free; the time of the step is scaled by the door's speed and the settler waits it out in state 5. | confirmed | game | Entry 7 of `0x42fca1`. |
| `0x436c38` | `Settler_FreeWalk` | State 0x10: the walk along a vector of east and south steps kept in bytes 11 and 12 of the settler item; each step takes the first direction of the row `0x4388ff` names for the vector's heading class, and the arrival (vector 0, byte 15 equal 8) goes to `0x437ddd`. | confirmed | game | Entry 0x10 of `0x42fca1`. |
| `0x4388ff` | `Settler_WalkRows` | Data: 8 bytes for each heading class of the free walk, the directions to try in order, each as 4 times its number plus 4. | confirmed | game | Read by `0x436c38`. |
| `0x437ddd` | `Settler_FreeWalkArrived` | The arrival of the free walk: jumps by the job to the job's end of the walk; for job 5 to `0x437f53` (at the tree: start cutting; back at the flag: put the log on the flag and enter the hut), for job 7 to `0x438025`, for job 8 to `0x438194`. | confirmed | game | Reached from `0x436c38`. |
| `0x438a9e` | `Woodcutter_Cut` | State 0x11: each time the timer runs out writes the next code of the felled tree (`0x5d` to `0x66`) into the object byte and sets the frame; after the fifth the settler walks back with the log (byte 13 = `0x80`, state 0x10). | confirmed | game | Entry 0x11 of `0x42fca1`. |
| `0x436b46` | `Flag_PutGood` | Puts a good (the byte in the first register) on the first empty one of the 8 places of the flag the settler stands on (item bytes `0xc` to `0x13`), clears the place's word at `0x14` plus twice the place, sets bit 7 of byte 4 of the flag item, and counts the good made in the player block, up to 255 (`0x436c22`, [Statistics and the winner](statistics.md#the-goods-made)). | confirmed | game | Called by `0x437ffd` (a log) and `0x438182` (a stone). |
| `0x43cd06` | `Settler_EnterStorage` | The routine the job entries of `0x43ca54` (all but those of the jobs 4 and 21) go on at for the mode `0xfe`: clears the node's settler word and puts the settler into the storage of the building it stands in (state 1, mode 0, word 12 0, storage slot as bytes 14 and 15). | confirmed | game | Jump target of the job entries of `0x43ca54`. [Settlers](settlers.md#walking-home). |
| `0x45d09b` | `Storage_Pick` | The walk home's choice of a storage: a breadth-first search over the flags that land roads join (directions 5 to 0), from the flag a settler stands on, for the nearest flag whose item has bit 7 in byte `0x42` (tested at `0x45d10f`; [The searches](storehouse.md#the-searches)); the result is the word at 6 of the building at that flag (its flag slot), or -1. | confirmed | game | Called by `Settler_Walk` (`0x4398ea`) at `0x439b75`. [Settlers](settlers.md#walking-home). |
| `0x43c7c2` | `Settler_EnterBuilding` | The step from a flag into the building north-west of it, and the turn of state 6 (`0x43c7ca`): takes the node when no settler stands on it, the step's time as timer, the part of it the door's speed leaves in word 12, and state 4; else frame `0x55` and state 6. | confirmed | game | Entry 6 of `0x42fca1`. |
| `0x42d945` | `Building_HandleType2` | The handler of the building type 2, the woodcutter's hut: asks for a settler of job 5 when bits 2, 6, and 7 of its status are clear. | confirmed | game | Entry 2 of `0x42cd1d`. |
| `0x42e0b8` | `Building_HandleType1` | The handler of the building type 1: asks for a settler of job 11, the fisher, whose work (`0x433f71`, state 0x1f) looks for a node with no object and no road at a shore. | confirmed | game | Entry 1 of `0x42cd1d`. [Fishing](fishing.md#the-building-and-the-job). |
| `0x42d987` | `Building_HandleType4` | The handler of the building type 4, the stonecutter's building (his work puts the stone, good 10, on the flag): asks for a settler of job 7 with the tool of the stock word `0x2e` (good 23), as `Building_HandleType2` does. | confirmed | game | Entry 4 of `0x42cd1d`. [Build sites](build-sites.md#the-building-types). |
| `0x42d9c9` | `Building_HandleType9` | The handler of the building type 9, the forester's building (his work puts the saplings `0x67` and `0x68` on the map): asks for a settler of job 8 with no tool. | confirmed | game | Entry 9 of `0x42cd1d`. [Build sites](build-sites.md#the-building-types). |
| `0x42da0b` | `Building_HandleType17` | The handler of the building type 0x11, the sawmill: asks for a settler of job 6 with the tool of the stock word `0x2c` (good 22), and with the worker inside (status bit 6) keeps the rank of its flag's request for logs through the pointer at `+0xe` of its item: the byte at `0x45` is `0xff` shifted right by the goods the fill byte 9 counts (both nibbles), 0 where they are 8 or more. | confirmed | game | Entry 0x11 of `0x42cd1d`. [Build sites](build-sites.md#the-building-types), [Sawmilling](sawmilling.md#the-rank-of-the-request-for-logs). |
| `0x42e25e` | `Building_HandleFarm` | The handler of the building type 0xc, the farm: asks for a settler of job 14 with the tool of the stock word `0x28` (good 20); asks for no input. | confirmed | game | Entry 0xc of `0x42cd1d`. [Food buildings](food-buildings.md#the-six-types). |
| `0x42e1b3` | `Building_HandleButcher` | The handler of the building type 0xd, the butcher: asks for a settler of job 13 with the tool of the stock word `0x26` (good 19, the butcher's knife); with the worker inside (status bit 6) sets the rank of the flag's first request word, `0xff` shifted right by the goods the fill byte 8 counts, 0 at 8 or more. | confirmed | game | Entry 0xd of `0x42cd1d`; the engine's `ButcherRules.Turn`. [Butchering](butchering.md#the-rank-of-the-request-for-pigs), [Food buildings](food-buildings.md#the-six-types). |
| `0x42e0fa` | `Building_HandlePigFarm` | The handler of the building type 0xe, the pig farm: asks for a settler of job 12 with no tool; with the worker inside (status bit 6), after a request that found none, or on the turn of a request that makes the pig farmer, sets the rank of the first request word at flag `+0x43` from the high byte of the player word at `+0x158` shifted right by the goods the fill byte 8 counts (both nibbles), and to 0 where they are 8 or more. It has no step that loads the player block's pointer (the mill's has): it reads the scratch word `+0x30` of the item block as the code before it left it. After the castle's handler (`0x42e7e0`, which leaves a map-table address there on every turn) in the same group of 32 slots, with no handler between that loads the player block, it reads its rank from unrelated memory (the emulator shows 0); the engine always reads the player word, a stand-in. | confirmed | game | Entry 0xe of `0x42cd1d`. [Food buildings](food-buildings.md#the-six-types), [Pig farming](pig-farming.md#the-rank-of-the-request-for-grain); the engine's `PigFarmerRules.Turn`. |
| `0x42e2a0` | `Building_HandleMill` | The handler of the building type 0xf, the mill: asks (at `0x42e2d2`) for a settler of job 15 with no tool; with the worker inside (status bit 6) sets the rank of the first request word at flag `+0x43` from the high byte of the player word at `+0x15a` shifted right by the goods the fill byte 8 counts (both nibbles), and to 0 where they are 8 or more. | confirmed | game | Entry 0xf of `0x42cd1d`. [Food buildings](food-buildings.md#the-six-types), [Milling](milling.md#the-rank-of-the-request-for-grain); the engine's `MillerRules.Turn`. |
| `0x42e37e` | `Building_HandleBaker` | The handler of the building type 0x10, the baker: asks (at `0x42e3a4`) for a settler of job 16 with no tool; with the worker inside (status bit 6) sets the rank of the first request word at flag `+0x43` to `0xff` shifted right by the goods the fill byte 8 counts (both nibbles), and to 0 where they are 8 or more. The start rank is a constant of the handler, not a player word as the mill's is. | confirmed | game | Entry 0x10 of `0x42cd1d`. [Food buildings](food-buildings.md#the-six-types), [Baking](baking.md#the-rank-of-the-request-for-flour). |
| `0x433f71` | `Fisher_SearchWater` | State 0x1f (entry 0x1f of `0x42fca1`): when the timer has run out, draws a node of the spiral table's entries 1 to 64 around the building until a node with no object and no road stands at a shore (the east test `0x434022`, the west test `0x434056`), adding 100 to the timer for each miss until that wraps; on a hit sets the vector and steps onto the flag. | confirmed | game | Entry 0x1f of `0x42fca1`. [Fishing](fishing.md#choosing-a-node). |
| `0x433e05` | `Fisher_Cast` | State 0x20 (entry 0x20 of `0x42fca1`): the fisher's cast; an odd turn draws against the lake detail of the water node beside him and lowers it on a catch, an even turn only waits; he turns back with a catch or after ten casts. | confirmed | game | Entry 0x20 of `0x42fca1`. [Fishing](fishing.md#casting). |
| `0x43d14d` | `Fisher_Start` | The start routine of job 11, entry 0xb of `0x43ca54`: with byte 11 `0xfe` it goes into the storage as every job's does, else the settler takes state `0x1f`; sets no request class. | confirmed | game | Entry 0xb of `0x43ca54`. [Food buildings](food-buildings.md#the-jobs). |
| `0x43d179` | `PigFarmer_Start` | The start routine of job 12, the pig farmer's, entry 0xc of `0x43ca54`: with byte 11 `0xfe` it goes into the storage as every job's does; else the node's settler word is cleared, and where byte 11 is not 0 the building's byte 9 is 1, the flag's class byte at `0x42` is `0x10` (class 4, grain), the one at `0x44` is 0, and its first rank at `0x43` is 0, and the settler takes state `0x25` with byte 11 0; where byte 11 is 0 the settler takes state `0x25` with byte 11 6 and its timer 0 ([the start](pig-farming.md#the-start-and-the-request-for-grain)). | confirmed | game | Entry 0xc of `0x43ca54`; the engine's `PigFarmerRules.Start`. [Food buildings](food-buildings.md#the-jobs). |
| `0x43d275` | `Butcher_Start` | The start routine of job 13, the butcher's, entry 0xd of `0x43ca54`: with byte 11 `0xfe` it goes into the storage as every job's does; else the node's settler word is cleared, and where byte 11 is not 0 the flag's class byte at `0x42` is 8 (class 3, pig), the one at `0x44` is 0, and its first rank at `0x43` is 0; the settler takes state `0x26` with byte 11 0 ([the start](butchering.md#the-start-and-the-request-for-pigs)). | confirmed | game | Entry 0xd of `0x43ca54`; the engine's `ButcherRules.Start`. [Food buildings](food-buildings.md#the-jobs). |
| `0x43d311` | `Farmer_Start` | The start routine of job 14, entry 0xe of `0x43ca54`: sets no request class and takes state `0x21`. | confirmed | game | Entry 0xe of `0x43ca54`. [Food buildings](food-buildings.md#the-jobs). |
| `0x43d33d` | `MillWorker_Start` | The start routine of job 15, the miller's, entry 0xf of `0x43ca54`: with byte 11 `0xfe` it goes into the storage as every job's does; else the node's settler word is cleared, and where byte 11 is not 0 the flag's class byte at `0x42` is `0x10` (class 4, grain), the one at `0x44` is 0, and its first rank at `0x43` is 0; the settler takes state `0x23` with byte 11 0 ([the start](milling.md#the-start-and-the-request-for-grain)). | confirmed | game | Entry 0xf of `0x43ca54`; the engine's `MillerRules.Start`. [Food buildings](food-buildings.md#the-jobs). |
| `0x43d3d9` | `BakerWorker_Start` | The start routine of job 16, the baker's, entry 0x10 of `0x43ca54`: with byte 11 `0xfe` it goes into the storage as every job's does; else the node's settler word is cleared, and where byte 11 is not 0 the flag's class byte at `0x42` is `0x20` (class 5, flour), the one at `0x44` is 0, and its first rank at `0x43` is 0; the settler takes state `0x24` with byte 11 at 0 ([Baking](baking.md#the-start-and-the-request-for-flour)). | confirmed | game | Entry 0x10 of `0x43ca54`; the engine's `BakerRules.Start`. |
| `0x43d475` | `BoatBuilder_Start` | The start routine of job 17, entry 0x11 of `0x43ca54`: frees the door's node, writes the flag's request for planks where byte 11 is not 0, and takes the state `0x29` ([The boat builder](boat-builder.md#the-workers-start)). | confirmed | game | Entry 0x11 of `0x43ca54`; the engine's `BoatBuilderRules.Start`. |
| `0x438232` | `Fisher_FreeWalkArrived` | The arrival of job 11 at the end of the free walk, entry 0xb of `0x437dfb`: at the node (byte 13 not `0x80`) it starts the cast or turns back; on the flag it puts a fish (good 1, the call of `Flag_PutGood` at `0x43837f`) where byte 14 is 1 and enters the building. Reached by the jump `0x437e53`. | confirmed | game | Entry 0xb of `0x437dfb`. [Fishing](fishing.md#the-arrival-at-the-node). |
| `0x438391` | `Farmer_FreeWalkArrived` | The arrival of job 14 at the end of the free walk, entry 0xe of `0x437dfb`: on the node takes the way back as the vector and waits to harvest a field it may harvest (frame `0x88`, timer `0x7bf`), else to sow a node with no object and no road (frame `0x87`, timer `0x5bf`), else turns back; on the flag puts grain (good 4, the call of `Flag_PutGood` at `0x43847d`) and enters the building. | confirmed | game | Entry 0xe of `0x437dfb`. [Farming](farming.md#sowing-and-harvesting). |
| `0x433b35` | `Farmer_SearchNode` | State `0x21`, the farmer's search: draws entries 7 to 38 of the spiral around the farm until a field he may harvest or a node he may sow comes up, adding `0x1f4` to the timer for each node refused. | confirmed | game | Entry `0x21` of `0x42fca1`. [Farming](farming.md#choosing-a-node). |
| `0x433a3a` | `Farmer_TendField` | State `0x22`, the farmer on his node: harvests the field one stage on and takes grain, or sows the first growing field, then walks back. | confirmed | game | Entry `0x22` of `0x42fca1`. [Farming](farming.md#sowing-and-harvesting). |
| `0x44002b` | `Farmer_FigureWord` | The farmer's figure handler, stub 14 of `0x43f744`: a figure byte from `0x80` gets `0x3d80` while byte 13 is 0 and `0x3e80` while it is not (with a sound request at the bytes `0x83`, `0x84`); below it `0x4000` on the way back with the grain and `0x3d00` otherwise. | confirmed | game | Stub 14 of `0x43f744`. [Farming](farming.md#drawing). |
| `0x429146` | `Field_Grow` | The handler of the codes `0x69` to `0x6d` and (at `0x429165`) `0x79` to `0x7d` in the table at `0x428eb8`: the object code goes up by one. | confirmed | game | Entries 22 to 26 and 38 to 42 of `0x428eb8`. [Farming](farming.md#the-fields-in-the-object-pass). |
| `0x429151` | `Field_Ripen` | The handler of the code `0x6e`: the object code becomes `0x79` (bit 7 kept). | confirmed | game | Entry 27 of `0x428eb8`. [Farming](farming.md#the-fields-in-the-object-pass). |
| `0x429170` | `Field_Decay` | The handler of the code `0x7e`: the object code becomes `0x6f` (bit 7 kept). | confirmed | game | Entry 43 of `0x428eb8`. [Farming](farming.md#the-fields-in-the-object-pass). |
| `0x429184` | `Field_Clear` | The handler of the code `0x6f`: the object is cleared (bit 7 kept). | confirmed | game | Entry 28 of `0x428eb8`. [Farming](farming.md#the-fields-in-the-object-pass). |
| `0x42918f` | `Sign_Clear` | The handler of the codes `0x70` to `0x78`: the object is cleared where the decay counter at `+0x28c` is 0. | confirmed | game | Entries 29 to 37 of `0x428eb8`. [Farming](farming.md#the-fields-in-the-object-pass). |
| `0x4333c1` | `PigFarmer_Work` | State `0x25`, the work of job 12: waiting (byte 11 0) it takes a grain out of the building's fill (high nibble of byte 8) and starts a work stretch (frame `0x8b`, timer `0x17f`); in the stretches 1 to 6 the work stretches (odd) hold the node and the pauses (even) release it, draw once against the table at `0x433684` for the building's byte 9 to let a pig grow, and add `0x800` to the timer; at 7 the farm gives a pig (always at 8 held, never below 4, else by a draw of 20 against the count held): byte 9 falls by one, byte 11 is 2 (pig, `0x433577`) and the settler goes on at `0x43e1d0`; else a draw decides between waiting and the next round ([state 0x25](pig-farming.md#state-0x25)). | confirmed | game | Entry `0x25` of `0x42fca1`; the engine's `PigFarmerRules.Work`. |
| `0x433684` | — | Data: eight 16-bit words, the draw below which a pig grows for each count of pigs held (0 to 7), at the end of `PigFarmer_Work`. | confirmed | game | Read by `PigFarmerTables` (`PigFarmRates.Growth`). |
| `0x43ff56` | `PigFarmer_FigureWord` | The pig farmer's figure handler (stub 12 of `0x43f744`): adds `0x3200` to the figure byte below `0x80`, `0x3400` in state 5 with byte 15 `0xd` (the step out with the pig), and `0x3280` from `0x80`, with no sound request ([drawing](pig-farming.md#drawing)). | confirmed | game | Stub 12 of `0x43f744`; `PigFarmerTables` reads the adds (`RuleTables.Get<FoodHutFigureAdds>(new PigFarmer())`). |
| `0x4330be` | `Weaponsmith_Work` | State `0x27`, the work of job 19: with byte 11 0, the building's status bit 3 clear, and no coal or no iron on site (the high nibbles of the building's bytes 8 and 9) it changes nothing; with both it takes one of each; with bit 3 set it takes nothing. It then sets bit 4 of the status, byte 11 to 1, the frame `0x8f`, the timer `0x23f`, and claims the node. Once the timer has run out byte 11 counts the strokes, adding `0x240` to the timer for each, and at 7 it clears bit 4, frees the node, flips bit 3, sets byte 11 to the good (25 where bit 3 was clear, 26 where it was set), and steps out through `0x43e1d0` ([Weaponsmithing](weaponsmithing.md#the-work-state-0x27)). | confirmed | game | The routine of state `0x27`; the engine's `WeaponsmithRules`. [Weaponsmithing](weaponsmithing.md). |
| `0x4332a8` | `Butcher_Work` | State `0x26`, the work of job 13: with byte 11 0 and no pig on site (the high nibble of the building's byte 8) it changes nothing; with one it takes it out of the fill, sets byte 11 to `0xff`, the frame `0x8c`, the timer `0x5ff`, and claims the node. Once the timer has run out it frees the node, sets byte 11 to 3 (meat, `0x4333a5`), and steps out through `0x43e1d0` ([state 0x26](butchering.md#state-0x26)). | confirmed | game | Entry `0x26` of `0x42fca1`; the engine's `ButcherRules`. [Food buildings](food-buildings.md#the-goods). |
| `0x43386b` | `MillWorker_Work` | State `0x23`, the work of job 15: with byte 11 0 and no grain on site (the high nibble of the building's byte 8) it changes nothing; with one it takes it out of the fill, sets bit 4 of the building's status, claims the node, and grinds (byte 11 1, frame `0x89`, timer `0x17f`). In the other stretches, when the timer has run out, byte 11 counts up: 2 and 4 let the node go and add `0x5dc` to the timer, 3 grinds again as 1 does, and at 5 bit 4 of the status is cleared, byte 11 is 5 (flour, `0x433a1e`), and the settler goes on at `0x43e1d0` ([state 0x23](milling.md#state-0x23)). | confirmed | game | Entry `0x23` of `0x42fca1`; the engine's `MillerRules.Work`. |
| `0x433694` | `BakerWorker_Work` | State `0x24`, the work of job 16: with byte 11 0 and no flour on site (the high nibble of the building's byte 8) it changes nothing; with one it takes it out of the fill, claims the node, and bakes (byte 11 1, frame `0x8a`, timer `0x2ff`). When the timer has run out, byte 11 becomes 2: the pause sets bit 4 of the building's status, lets the node go, and adds `0x5dc` to the timer; at 3 bit 4 is cleared, byte 11 is 6 (bread, `0x43384f`), and the settler goes on at `0x43e1d0` ([state 0x24](baking.md#state-0x24)). | confirmed | game | Entry `0x24` of `0x42fca1`; the engine's `BakerRules.Work`. |
| `0x44ed02` | `Gfx_DrawFarm` | The draw stub of the building type 0xc: object 154 (`0x9a`). The tables at `0x44fcfe` and `0x44fd16` hold the scaffold and finished objects of every type, among them the six food types. | confirmed | graphics | Entry 0xc of `0x44e3aa`. [Food buildings](food-buildings.md#drawing). |
| `0x42d55f` | `Building_HandleConstruction` | The handler a building under construction goes to: the entries `0x21` to `0x29` and a few more of `0x42cd1d` jump here instead of to the type's handler. Where the site's status bits 2, 6, and 7 are clear it sets the progress word to 1 and asks for the builder (job 3, tool `0x22`, at `0x42d5fc`; [the builder](construction.md#the-request-for-a-builder)), and it keeps the rank of the site's flag's requests for planks and stones from what the site holds on site and on the way ([Materials](construction-materials.md#the-building-passs-turn-of-a-site)). Its emergency branches: the builder skip for byte `+0x163` bit 6 (`0x42d5b7`), the digger's type test (`0x42d4e9`), the plank and stone rank 0 with the computer player's random take-down of the site (`0x42d6b9` to `0x42d73a`, `0x42d82d`) ([The emergency program](emergency-program.md)). | confirmed | game | Entries `0x21` and on of `0x42cd1d`; the emulator's `construct:` games show the ranks and the builder's walk. |
| `0x43ce20` | `Builder_Start` | The start routine of job 3 (entry 3 of `0x43ca54`, the jump at `0x43ca6c`), run where the builder has stepped through the door of a site: with byte 11 `0xfe` it goes into the storage as every job's does; else the builder takes state 9 with the frame `0x62` (`0x64` for the types 10, 17, 19, and 22 by the mask `0x4a0400`), the timer `0x7f`, the site's slot in the word at 12, and no material taken ([the builder](construction.md#the-builders-turn)). | confirmed | game | Entry 3 of `0x43ca54`; the engine's `BuilderRules.Start`. |
| `0x43ec82` | `Builder_Build` | State 9: when the timer has run out the builder takes the next material of the site in the order of `0x43f0ba` or makes a blow that adds a step of `0x43f0fa` to the progress word, draws once from the generator for the figure, and ends the building where the word carries ([the builder](construction.md#the-builders-turn)). | confirmed | game | Entry 9 of `0x42fca1` (the jump at `0x42fce9`); the emulator's `construct:` games show every turn. |
| `0x43ef20` | `Builder_FinishBuilding` | The end of the building, a site inside `0x43ec82`: the progress word and the worker bit and slot go, the construction mark goes, the flag's two request class bytes are 0, the player's weight counter grows, the player's counts by type move (**not ported**), and the builder takes state `0x4a` ([the builder](construction.md#the-builders-turn)). | confirmed | game | Entered by the carry at `0x43eeae`. Not a Ghidra function: a block of `0x43ec82`. |
| `0x43e008` | `Builder_LeaveSite` | State `0x4a`: when the node south-east of the builder holds no settler he takes state 7 and falls into `0x43e036`. | confirmed | game | Entry `0x4a` of `0x42fca1` (the jump at `0x42fef1`); entered by `0x43f0b5`. |
| `0x43f0ba` | `Builder_MaterialOrder` | Data: one 16-bit word for each building type: bit *n* set means the material of turn *n* is a stone, clear a plank. | confirmed | game | Read by `0x43ed4b`; `ProgramTablesImporter` reads it (`RuleTables.StoneAt`). |
| `0x41e615` | `Building_Weights` | Data: one byte for each building type 0 to 24, the weight a finished building adds to the player's weight counter `+0x116` and a removed one takes off (the state's word `+0xdc` points to it). | confirmed | game | Read by `0x43ef20` (`0x43f053`), `0x4617fd`, and the capture (`0x4305c8`); `ProgramTablesImporter` reads it (`BuildingEntry.Weight`). [The weight counter](computer-executor.md#the-weight-counter). |
| `0x43f0fa` | `Builder_BlowSteps` | Data: two 16-bit words for each building type, what a blow adds to the progress word before it reaches `0x8000` and from there on. | confirmed | game | Read by `0x43ee7d`; `ProgramTablesImporter` reads it (`RuleTables.BlowStep`). |
| `0x43faf4` | `Builder_FigureWord` | The builder's figure handler (stub 3 of `0x43f744`): adds `0x500` to the figure byte below `0x80` and `0x580` from `0x80`, with a sound request at some of the work figures ([the builder](construction.md#drawing-a-site)). | confirmed | game | Stub 3 of `0x43f744`; `BuilderTables` reads the adds (`RuleTables.Get<BuilderFigureAdds>(new Builder())`). |
| `0x44fa79` | `Gfx_DrawBuildingSite` | The common part of the draw routine for a building under construction: by the progress word at `+0xc` of its item it draws the object 144 (for 0, `0x44fa69`), or the piles of the goods on site, the object 145, and the type's scaffold grown by twice the word, or the whole scaffold and the finished building grown ([the builder](construction.md#drawing-a-site)). | confirmed | game | Reached from the stubs `0x44f92e` to `0x44fa5d` of the jump table at `0x44e4aa`, the stubs of the types with bit 7 set. Not a Ghidra function. |
| `0x42d328` | `Building_HandleLargeConstruction` | The handler the other entries under construction go to, the sawmill's among them: while the progress word is 0 it returns where a worker is inside or on the way, tests whether the node and its six neighbours lie at the site's height (where they do it sets the progress word to 1 and goes on at `0x42d55f`), and otherwise asks for the digger (`0x42d52a`: job 2, tool `0x20`) unless the request-failed bit is set. | confirmed | game | Entries `0x2a`, `0x2c` to `0x2e`, and `0x30` to `0x37` of `0x42cd1d`. [Materials](construction-materials.md#the-building-passs-turn-of-a-site), [the digger](digging.md#the-large-site-waits-for-the-ground). |
| `0x43cd9d` | `Digger_Start` | The start routine of job 2 (entry 2 of `0x43ca54`), run where the digger has stepped through the door of a site: with byte 11 `0xfe` it goes into the storage as every job's does; else he takes state 8 with the pass 15, the site's height, the node index 6, and the phase 1 ([the digger](digging.md#the-start-0x43cd9d)). | confirmed | game | Entry 2 of `0x43ca54`; the engine's `DiggerRules.Start`. |
| `0x43e45e` | `Digger_Work` | State 8: sixteen passes over the site's node and its six neighbours; in a pass each node that holds the pass's height is stepped onto, changed by one, and left again, and after the last pass the site's progress word is 1 and the digger goes home ([the digger](digging.md#state-8-0x43e45e)). | confirmed | game | Entry 8 of `0x42fca1`; the emulator's `construct:` games show every turn. Not a Ghidra function. |
| `0x43e4d6` | `Digger_NodeJumps` | Data-like code: three tables of 8 bytes for each node index 0 to 6 (`jmp rel32`), at `0x43e4d6`, `0x43e8c3`, and `0x43ebca`, each adding the offset of the node's neighbour to the digger's node: to look again at a busy node, to step back onto the site's node, and to compare the height. | confirmed | game | Read by `0x43e45e`. |
| `0x43ebac` | `Digger_StepFrames` | Data: two tables of 7 bytes, at `0x43ebac` and `0x43ebb3`, the frame base of the step back to the site's node and of the step onto a neighbour for each node index; the frame is the base plus the height difference. | confirmed | game | Read by `0x43e45e`. |
| `0x43ebba` | `Digger_PassHeights` | Data: 16 signed bytes, the delta of the pass's height to the site's height for each pass 0 to 15 (-1, +1, -2, +2, and so on to +8). | confirmed | game | Read by `0x43e45e`. |
| `0x43fa87` | `Digger_FigureWord` | The digger's figure handler (stub 2 of `0x43f744`): adds `0x300` to the figure byte below `0x80` and `0x380` from `0x80`, with a sound request at the frames `0x83` and `0x84` ([the digger](digging.md#the-diggers-figure)). | confirmed | game | Stub 2 of `0x43f744`; `DiggerTables` reads the adds (`RuleTables.Get<FigureAdds>(new Digger())`). |
| `0x43cf41` | `Sawmiller_Start` | The start routine of job 6 (entry 6 of `0x43ca54`), run where the sawmiller has stepped through the door: with byte 11 `0xfe` it goes into the storage as every job's does; else the node's settler word is cleared, and where byte 11 is not 0 the flag's class byte at `0x42` is 0, the one at `0x44` is `0x20` (class 5, the logs) and its rank at `0x45` is 0; the settler takes state `0x18` with byte 11 0 ([the start](sawmilling.md#the-start-and-the-request-for-logs)). | confirmed | game | Entry 6 of `0x43ca54`; the engine's `SawmillerRules.Start`. |
| `0x4359fe` | `Sawmiller_Saw` | State `0x18`: with byte 11 0 and no log on site (the high nibble of the building's byte 9) it changes nothing; with one it takes it out of the fill, claims the node, and saws: byte 11 `0xff`, frame `0x7c`, timer `0x93f`. With byte 11 negative, when the timer has run out the node is let go and the settler goes on at `0x43e1d0` with the plank (byte 11 8, byte 15 `0xd`) ([state 0x18](sawmilling.md#state-0x18)). | confirmed | game | Entry `0x18` of `0x42fca1`; the engine's `SawmillerRules.Work`. |
| `0x43e1d0` | `Settler_StepOutWithGood` | The entry of state `0xb` (the body is at `0x43e228`): counts the good in byte 11 as made in the player block, up to 255 (`0x43e20d`, [Statistics and the winner](statistics.md#the-goods-made)). Then it steps from the building's node onto the flag south-east of it, as `0x43e036` does. It does so where no settler stands on either node and the flag has a free place among its eight. Otherwise it takes frame `0x52` and timer 0. The step goes on in state 5 ([the step out](sawmilling.md#the-step-out-and-the-plank)). | confirmed | game | Entry `0xb` of `0x42fca1`. In the engine it is `HutWork.StepOutWithNewGood`. From `0x43e228`, it is `HutWork.StepOutWithGood`. |
| `0x43c6aa` | `Settler_PutDownGood` | State `0xd`: puts the good of byte 11 on the first empty one of the first seven places of the flag the settler stands on, or on the last place where those hold goods (no check of that one), with the settler's word 12 as the destination word (0 for every worker, the outstanding slot's destination for a storage's keeper), sets bit 7 of byte 4 of the flag item, clears byte 11, and goes on as state 6 (`0x43c7ca`) ([the put](sawmilling.md#the-step-out-and-the-plank)). | confirmed | game | Entry `0xd` of `0x42fca1`; the engine's `HutWork.PutDownGood`. |
| `0x43fc21` | `Sawmiller_FigureWord` | The sawmiller's figure handler (stub 6 of `0x43f744`): adds `0xc00` to the figure byte below `0x80`, `0x1700` in state 5 with byte 15 `0xd` (the step out with the plank), and `0x1580` from `0x80`, with a sound request at the saw's frames ([drawing](sawmilling.md#drawing)). | confirmed | game | Stub 6 of `0x43f744`; `SawmillerTables` reads the adds (`RuleTables.Get<SawmillerFigureAdds>(new Sawmiller())`). |
| `0x440112` | `BakerWorker_FigureWord` | The baker's figure handler (stub 16 of `0x43f744`): adds `0x4800` to the figure byte below `0x80`, `0x4a00` in state 5 with byte 15 `0xd` (the step out with the bread), and `0x4880` from `0x80`, with no sound request ([drawing](baking.md#drawing)). | confirmed | game | Stub 16 of `0x43f744`; `BakerTables` reads the adds (`RuleTables.Get<FoodHutFigureAdds>(new Baker())`). |
| `0x440151` | `BoatBuilder_FigureWord` | The boat builder's figure handler (stub 17 of `0x43f744`): adds `0x4e00` to the figure byte below `0x80`, `0x5000` in state 5 with byte 15 `0xd`, and `0x4e80` from `0x80`, with the sound `0x24` on the frames `0x84` and `0x85` ([drawing](boat-builder.md#drawing)). | confirmed | game | Stub 17 of `0x43f744`; `BoatBuilderTables` reads the adds. |
| `0x43ff90` | `Butcher_FigureWord` | The butcher's figure handler (stub 13 of `0x43f744`, at `0x43f7ac`): adds `0x3700` to the figure byte below `0x80`, `0x3a00` in state 5 with byte 15 `0xd` (the step out with the meat), and `0x3780` from `0x80`; it requests a sound at the bytes `0xb2`, `0xba`, `0xc2`, `0xca` (**not ported**) ([drawing](butchering.md#drawing)). | confirmed | game | Stub 13 of `0x43f744`; `ButcherTables` reads the adds (`RuleTables.Get<FoodHutFigureAdds>(new Butcher())`). |
| `0x4400d3` | `MillWorker_FigureWord` | The miller's figure handler (stub 15 of `0x43f744`): adds `0x4300` to the figure byte below `0x80`, `0x4500` in state 5 with byte 15 `0xd` (the step out with the flour), and `0x4380` from `0x80`, with no sound request ([drawing](milling.md#drawing)). | confirmed | game | Stub 15 of `0x43f744`; `MillerTables` reads the adds (`RuleTables.Get<FoodHutFigureAdds>(new Miller())`). |
| `0x42cd1d` | `Building_TypeJumpTable` | Data: the jump table `Table18_Pass` takes a building's handler from: 8 bytes for each value of the type byte's bits 2 to 7 (the type, plus `0x20` while the building is under construction), each a `jmp`. | confirmed | game | Read by `Table18_Pass` (`0x42cb2d`). |
| `0x42d307` | `Building_SizeTable` | Data: one byte for each building type 0 to 0x17, the room the type needs: 0 a mine, 1 small, 2 large (`0xff` for the types 0 and `0x18`). | confirmed | game | Read by `Building_Free` (`0x42cf9d`); `ProgramTablesImporter` reads it (`RuleTables.SizeOf`). [Build sites](build-sites.md#the-building-types). |
| `0x449f18` | `Building_NeedsTable` | Data: two bytes for each building type 0 to 0x17, the planks and the stones the type needs. | confirmed | game | Read by `Building_Place` (`0x449a63`); `ProgramTablesImporter` reads it (`RuleTables.NeedsOf`). [Build sites](build-sites.md#the-building-types). |
| `0x42fca1` | `Settler_StateJumpTable` | Data: the jump table of `Settler_Dispatch`: 8 bytes for each value of the settler's state byte, each a `jmp` to the state's routine. | confirmed | game | Read by `Settler_Dispatch` (`0x42fc81`). |
| `0x43ca54` | `Settler_JobStartTable` | Data: the jump table of the job's start routine that `Settler_PassDoor` runs, 8 bytes for each job. | confirmed | game | Read by `Settler_PassDoor` (`0x43c96b`). |
| `0x44e3aa` | `Building_DrawJumpTable` | Data: the jump table of the building draw routine `0x44e329`: 8 bytes for each value of byte 4 of the building's item with its low two bits cleared (the type shifted left 2, with bit 7 while under construction), each a `jmp` to a stub that stores the object number. | confirmed | game | Read by `0x44e329`; the stubs lie from `0x44e62b`. [Build sites](build-sites.md#the-building-types). |
| `0x44f91d` | `Gfx_DrawCastle` | The draw stub of the castle that stands (byte 4 `0x60`): object 178 drawn whole, with its shadow ([the castle under construction](construction.md#the-castle-under-construction)). | confirmed | graphics | Entry `0x60` of `0x44e3aa`; the emulator's `castle-site` run (`site-draws.txt`) after the castle stands. Not a Ghidra function. |
| `0x44fd2f` | `Gfx_DrawCastleGrowing` | The draw stub of the castle under construction (byte 4 `0xe0`): stores object 178 and the progress word (`+0xc`) as the fraction and jumps to `0x44fee2`; it never reaches `0x44fa79` ([the castle under construction](construction.md#the-castle-under-construction)). | confirmed | graphics | Entry `0xe0` of `0x44e3aa` (the jump at `0x44e56a`); the emulator's `castle-site` run (`site-draws.txt`). Not a Ghidra function. |
| `0x44fee2` | `Gfx_DrawGrowingWithShadow` | Draws an object's shadow whole (the object plus 1500, through `0x406210`) and then its sprite (the object plus 1250) through `Gfx_DrawSpriteGrowing` by the fraction stored before it ([the castle under construction](construction.md#the-castle-under-construction)). | confirmed | graphics | Jumped to from `0x44fd2f` and at `0x44fc70`; the emulator's `castle-site` run (`site-draws.txt`). |
| `0x44257a` | `Rng_StepSettler` | The draw the settlers' routines use: the same step as `Rng_Step`, the new first word left in item word `+0x14` of the EDI block. | confirmed | game | Called by `0x438b8c` and the other searches. |
| `0x428d10` | `Map_ObjectPass` | Every 20 clock units takes the next nodes of a cursor that moves 23 columns on (a row down where it wraps), as many as the map's size gives (`+0x21c`): a lake node with detail may move its detail (one draw); an object code from `0x53` goes through the table at `0x428eb8`, 8 bytes an entry: `0x53` vanishes when a draw's low two bits are 0, `0x5d` to `0x66` become `0x53`, the saplings `0x67` and `0x68` grow into trees ([Forestry](forestry.md#growth)), the codes from `0x69` grow or decay. | confirmed | game | Called by `0x4286d8`; draws through `Rng_Step`. [Woodcutting](woodcutting.md#the-object-pass). |
| `0x428a75` | `Player_MakeSettlers` | For a player in the game (byte 2 bit 6) whose castle bit is set (byte 2 bit 0): takes the clock units since `+0x11e` off the countdown `+0x120` and, for each period `+0x122` that has passed, makes a settler through `Settler_CreateInStorage`, a knight where one is owed (`+0x10c`, fed by 20000 added to `+0x126` per settler) and the storage holds goods 25 and 26. Also zeroes `+0x112`, `+0x116`, `+0x11a` near overflow and counts down `+0x1b0` and `+0x1b2` where byte 2 bit 7 is set, and `+0x170` where byte 2 bit 2 is set, then clears or sets bits 2, 4, and 5 by that count. Bit 7 marks computer players. Bits 2, 4, and 5 are a surge the executor starts (`0x46d0b6`): the count `+0x170` runs down and the bits change at `0x3ff` and 0 ([The emergency program](emergency-program.md)). Mission 6's second party has the castle bit and not bit 6, so the routine returns for it at its first test. | confirmed | game | Called by `0x4286d8` for each player block. [New settlers](new-settlers.md). |
| `0x42a74a` | — | Copies `Clock_ElapsedTotal` (the clock units since the last call) into `+0x28a` and resets it, then calls `0x42a7ac` for each player block. | confirmed | game | Called by `0x42965c` while the clock runs. [Computer executor](computer-executor.md#the-threshold-decay). |
| `0x42a7ac` | — | For a block with bits 7 and 6 of byte 2 set: takes the elapsed units (`+0x28a`) off `+0x1b8` (floor 0), raises `+0x1b8` from `+0x112` and the weight counter `+0x116` where `+0x116` is not 0 (a 16-bit division by its low word), and raises the 25 goal timers `+0x402` to `+0x432` by a share of the elapsed units, each saturating at `0xffff`. | confirmed | game | Called by `0x42a74a`. [Computer executor](computer-executor.md#the-threshold-decay). |
| `0x42965c` | `Storage_HandOutGoods` | Phase 32: calls `0x42b18d`, also while the clock is stopped; only while the clock runs it calls `0x42a3f1`, `0x42a74a`, and `0x42abac` (the settler caps, the threshold decay, and the check of the emergency program), draws once from the generator, and runs one of the three orders of hand-out steps (`0x42a313`, `0x42a35d`, `0x42a3a7`, picked by the draw): for each step and each player (3 down to 0) the player's storages whose stock holds the step's good race in one search over the roads, each handing one good to the flag whose request ranks highest for it, from the last listed storage down to the first, into the storage item's outstanding slots (`0x42a16a` to `0x42a24a`; a storage whose goods are emptied out puts its good of the highest evacuation order there with no destination in the listing itself, `0x429794` to `0x42992b`, [The switches](storehouse.md#the-switches); the end `0x42a250` to `0x42a2e1` hands the good to a served building's worker in state `0xc`, [The keeper](storehouse.md#the-keeper)) ([Materials for a building site](construction-materials.md#the-castles-hand-out), [Storehouse](storehouse.md#the-searches), [Timing](timing.md#rules-that-count-passes)). | confirmed | game | Entry 0 of the phase table at `0x4292ee`; the stock words of the storage fall in the emulator's `construct:` games. |
| `0x4293f6` | — | Phases 33 to 48, with `0x42944d`, `0x4294a4`, and `0x4294fb` for the player blocks at `+0x64` to `+0x70`: for a block with bits 7 and 6 of byte 2 set (a computer player, [Computer player](computer-player.md#the-player-setup)), draws once through `Rng_Step` and, where the word is below the block's `+0x1ae`, calls the executor entry `Ai_ExecutorEntry` and returns with `Sim_Phase` unchanged; otherwise it adds 1 to `Sim_Phase` and goes on with the next player's routine in the same pass, `0x4294fb` going back to `0x4293f6` until the phase reaches `Sim_PhaseCount`, where it becomes 0 ([Timing](timing.md#rules-that-count-passes)). | confirmed | game | Entries 1 to 16 of the phase table at `0x4292ee`; writes `Sim_Phase` at `0x429445`, `0x42949c`, `0x4294f3`, `0x42954a`, `0x429578`. |
| `0x429580` | `Ai_PhaseUpdate` | Phase-table entry: runs `Ai_UpdatePlayer` when the player block at `+0x64` has bits 7 and 6 of byte 2 set, a computer player ([Computer player](computer-player.md#the-player-setup)). | confirmed | game | Entry of the phase table at `0x42923c`. |
| `0x420ba0` | `Ai_SetCharacter` | Copies the six words of a computer player's character into its block: it turns the character (word `+8` of the EDI block) into the byte index `2 × (character - 1)` and stores the word at that index of each of six tables of 11 words, at `0x420c41`, `0x420c57`, `0x420c6d`, `0x420c83`, `0x420c99`, and `0x420caf`, at `+0x18e`, `+0x190`, `+0x192`, `+0x194`, `+0x196`, and `+0x198` of the player block ([Computer player](computer-player.md#the-character-words)). | confirmed | game | Called by `0x42055e` for a start byte of 1 to 11; `ProgramTablesImporter.CharacterWords` reads the tables, the emulator verb `character` runs it. |
| `0x420c41` | `Ai_CharacterTables` | Data: the six tables of the character words, 11 words each (22 bytes apart), one word for each character 1 to 11. | confirmed | game | Read by `Ai_SetCharacter`; `ProgramTablesImporter.CharacterWords`. |
| `0x46986d` | `Ai_ExecutorEntry` | The executor's entry, called by the routines of phases 33 to 48: it returns at once while the clock step (`+0x1fe`) is 0; otherwise it jumps through a table by the word `+0x1b4` of the calling player's block, the executor state: 0 to `0x474bf4`, 1 to `0x474bb8`, 2 to `0x46993a`, 3 returns. State 2 adds 1 to the count `+0x1b6`, runs the survey unless its low three bits are 0, and otherwise calls the task of slot `(count >> 3) & 15` of the table at `0x46997a`. | confirmed | game | Called by `0x4293f6`, `0x42944d`, `0x4294a4`, and `0x4294fb`. [Computer executor](computer-executor.md#the-executor). |
| `0x474bb8` | — | Executor state 1: runs the survey `0x474da3`, takes 1 off `+0x1b6`, and at 0 sets the state to 2, the count to `0xffff`, and `+0x1b8` to 0. | confirmed | game | Reached from `0x46986d`. [Computer executor](computer-executor.md#the-executor). |
| `0x474bf4` | `Ai_SiteCastle` | Executor state 0: runs the survey, waits by the game clock and a draw, and places the castle on the best site of the goal list 24 (`+0x8b4`). Once it has placed it (`Castle_Place`, `0x442704`), it sets the state to 1 and `+0x1b6` to 24 (`0x474d7e` to `0x474d9d`). | confirmed | game | Reached from `0x46986d`. [Computer executor](computer-executor.md#the-castles-siting). |
| `0x474265` | — | The census task: counts the player's buildings into the ratio words `+0x33c`, its waiting settlers into `+0x366`, and the stock of every storage item of the player into `+0x39c` (the loop from `0x474aca` walks the table up to its count `+0x266`). | confirmed | game | Slots 1, 5, 9, and 13 of the rotation at `0x46997a`. [Computer executor](computer-executor.md#the-census). |
| `0x46bab8` | — | The site-list pruning task: clears the mark of each entry of the seven site lists (`+0x464`, `+0x644`, `+0x704`, `+0x614`, `+0x674`, `+0x734`, `+0x914`) that no longer suits, through `0x46bb9a`, `0x46bd68`, and `0x46c19c`. | confirmed | game | Slot 8 of the rotation. [Computer executor](computer-executor.md#the-pruning-task). |
| `0x46bb9a` | — | Pruning rule of the lists `+0x464`, `+0x644`, and `+0x704` (72, 8, and 8 entries). | confirmed | game | Called by `0x46bab8`. |
| `0x46bd68` | — | Pruning rule of the lists `+0x614`, `+0x674`, and `+0x734` (8, 24, and 64 entries). | confirmed | game | Called by `0x46bab8`. |
| `0x46c19c` | — | Pruning rule of the enemy list `+0x914` (72 entries). | confirmed | game | Called by `0x46bab8`. |
| `0x46997a` | `Ai_TaskRotation` | Data: the rotation table, 16 slots of 8 bytes, each naming the task that executor state 2 calls on the eighth turn (`(count >> 3) & 15`). | confirmed | game | Read by `0x46986d`. [Computer executor](computer-executor.md#the-rotation). |
| `0x47378a` | — | Slot 0 of the rotation, the settings task: calls `0x46cf43`, then `0x473795`, and returns. | confirmed | game | Slot 0 of `0x46997a`. [Computer settings](computer-settings.md#the-task). |
| `0x46cf43` | — | The military half of the settings task: sets the attackers by a draw against `+0x196`, starts the surge countdowns (the write at `0x46d0b6`), asks `0x447770` for knights, sets the castle's defenders, finds the military level, and sets the occupation and kept minimum of the four lines. Entry inferred: it is the target of the call at `0x47378a`; it ends at `0x46d5fe`. | confirmed | game | Called by `0x47378a`. [Computer settings](computer-settings.md#the-military-half). |
| `0x473795` | — | The distribution half of the settings task: writes the nine tool weights and the 14 requests from the owned nodes, the front line's occupation, and the census stock. | confirmed | game | Called by `0x47378a`. [Computer settings](computer-settings.md#the-distribution-half). |
| `0x447770` | — | Makes up to a count of knights of level 0 from the player's waiting jobless settlers, one sword and one shield each; the panel's buttons for 1, 5, 20, and 100 knights (`0x4476ff` to `0x447722`) and `0x46cf43` call it. | confirmed | game | [Computer settings](computer-settings.md#the-recruiting-routine). |
| `0x46d5ff` | — | Data: 17 rows of four occupations by military level, from the front line back. | confirmed | game | [Computer settings](computer-settings.md#the-military-half). |
| `0x46d643` | — | Data: the knights of a guard hut, a watchtower, and a large castle at occupation 0 to 4. | confirmed | game | [Computer settings](computer-settings.md#the-military-half). |
| `0x46aaca` | — | The building review, slot 3 of the rotation: walks the computer player's finished buildings from the cursor `+0x19a` with a budget of 500 and calls the handler of each type through the table at `0x46ac33`. Ported (`BuildingReview`; [Computer building review](computer-building-review.md)). | confirmed | game | Slot 3 of `0x46997a`. |
| `0x46ac33` | — | Data: the review's jump table, one 8-byte `JMP` for each building type 0 to 24 (the handlers `0x46ad7c` fisher, `0x46ae21` woodcutter, `0x46aeb9` stonecutter, `0x46af50` to `0x46b0f7` the four mines, `0x46b184` forester, `0x46b231` storehouse (a row of its own below), `0x46b910` farm; the other types go to a `RET`, the boat builder's, type 3, at `0x46aeb8`). | confirmed | game | Read by `0x46aaca`. |
| `0x46b231` | `Review_Storehouse` | The storehouse's handler of the building review: finds the first occupied military building of the player in the spiral entries 7 to 264 round the storehouse, picks a row of the table `0x46b681` by its enemy distance, weighs the stock of goods 9 to 26, and sets the goods and settlers switches of the storage item and its flag, adding to the player's word `+0x1b2` where it empties out. Ported (`StorehouseReview`; [Computer building review](computer-building-review.md#the-handlers)). | confirmed | game | Called through `0x46ac33`. |
| `0x46b681` | — | Data: the thresholds of the storehouse's review, four rows of four words (goods emptied out from, goods refused from, settlers searched from, settlers accepted below), indexed by the enemy distance times 8 bytes. | confirmed | game | Read by `0x46b231`. |
| `0x46ba4b` | — | The review's take-down: turns the building's node offset into the column and the row and calls `Building_Remove` (`0x4617fd`). | confirmed | game | Called by the handlers of `0x46aaca`. |
| `0x469db4` | `Ai_RoadsAndFlagsTask` | Slots 7 and 15 of the rotation, the roads-and-flags task: takes up to eight entries of the captured list at `+0x1bc`, finds the nearest own flag within 16 rings of each, runs the road search from the entry (`0x46e00b`) or first puts a flag near the middle to a far one (`Flag_Place`, `0x4422c5`) and connects it (`0x46a599`); where no entry got that far it sweeps the map from `+0x1a0` for own flags and gives each to `0x46a599`, or runs the survey (`0x474da3`) where too few settlers wait ([Computer flag roads](computer-flag-roads.md)). | confirmed | game | Slots 7 and 15 of `0x46997a`; calls `0x44b6e6`, `0x4422c5`, `0x46e00b`, `0x46a599`. Emulator verb `roadtask`. |
| `0x430b9b` | — | A tail of the capture (`Knight_CaptureBuilding`) of a building of another player: where byte 2 bit 7 of the conqueror's block is set (a computer player) it takes the flag's position into the first free entry of the list at `+0x1bc` (a full list drops it) ([Computer flag roads](computer-flag-roads.md#the-captured-list)). | confirmed | game | Reached by the capture after `Territory_Update`. |
| `0x469a7a` | — | Slots 2, 6, 10, 11, and 14 of the rotation, the build task: reads `+0x1b8` (`0x469d3f`) and writes it (`0x46def0`, `0x46df00`). Runs the 25 need routines (`0x470b74` to `0x473504`, confirmed against emulator recordings), picks the largest need, and places its goal through `0x46d832` where the can-build check `0x46d652` allows it. The entry, the can-build check, and the placement are confirmed against emulator recordings. | confirmed | game | Slots of `0x46997a`. [Computer build task](computer-build.md). [Computer executor](computer-executor.md#the-threshold-decay). |
| `0x46d652` | `Ai_CanBuild` | The can-build check of the build task: the waiting settlers, the stock words, and the number of sites against a limit built from `+0x16`, `+0x3aa`, and `+0x3ae`; result 0 where a build is possible and -1 otherwise. Confirmed against `computer-canbuild.txt` (100 vectors). | confirmed | game | [Computer build task](computer-build.md). |
| `0x46d832` | `Ai_PlaceGoal` | The build task's placement: takes the best site of the goal's list that suits, runs the ring searches and the rescore `0x4709c6` (jump table `0x4709e4`), places the building (`0x449a63`), flag (`0x4422c5`), or geologist (`0x42bdab`), raises `+0x1b8` after a building, runs the road search `0x46e00b`, and takes the building or flag down where it builds no road. Confirmed against `computer-placement.txt` (112 runs); the follow-up `0x4655d4` of a building's and a geologist's flag is a stand-in (the engine skips it, and skips it and the road search where the command sink refuses a building or a flag, which the original does not: its caller tests no result of the calls at `0x46df0a` and `0x46db15`. Both keep the `+0x1b8` raise made at `0x46def0` before the building call over a failed call, which `Building_Place` makes at `0x449a9d` when `Table18_Allocate` (`0x45da8f`) refuses). | confirmed | game | [Computer build task](computer-build.md). |
| `0x46c262` | `Ai_AttackTask` | Slots 4 and 12 of the rotation, the attack task: forms the chance to attack from the strength ratio `+0x186`, the table `0x46c240` by the military level `+0x1aa`, the high-level knights, the threshold `+0x1ae`, and the character word `+0x192`, and draws against it (a ratio of `0x8000` or more skips the draw); weighs the nine attack goals by the best mark of each list, scales four by the stock words, counts the goals the character word `+0x194` allows four times, and picks one by a second draw; takes the best entry of the goal's list that is still an enemy military building near the player's land (a defect: where the node holds a building that is no finished military one, the check at `0x46ca00` to `0x46ca1f` jumps into the scan loop at `0x46c899` past its setup at `0x46c852`, so the scan goes on over the next goal's list for a greater mark, and where none is greater takes the map's first words as the entry, clearing the flag and height bytes of node (0,0); [the defect](computer-attack.md#the-target)); runs the ring searches `0x478f2b` and the scorer dispatch `0x4709c6` for it; counts the sendable knights with `0x444780`, forms the count from the target's knights, the morale `+0x184`, the word `+0x190`, and the player's average knight, and launches with `0x44ad82`. Where it attacks nothing it ends in the survey `0x474da3` or at its `RET` at `0x46cf30`. | confirmed | game | Slots 4 and 12 of `0x46997a`. [Computer attack](computer-attack.md). |
| `0x46c240` | — | Data: 17 words, the chance factor of each military level, which the attack task loads at `0x46c2b6`. | confirmed | game | [Computer attack](computer-attack.md#the-chance-to-attack). |
| `0x4709c6` | — | The scorer dispatch: jumps by the word `+0x27a` of the state, 8 bytes for each goal, to the scorer of that goal (`0x476af1` for goal 0, the attack scorers `0x47556e` to `0x4760b4` for goals 26 to 34). The attack task calls it for the target it found; the score it leaves is compared with an entry whose mark the task cleared, so the comparison never takes the branch that follows. | confirmed | game | Called by `0x46c262`. [Computer attack](computer-attack.md#the-target). |
| `0x46e00b` | `Ai_SearchRoad` | The computer player's road search from the node in the player's words `+0xfc` and `+0xfe`: fills a grid of 19 by 19 cells ring by ring through `Ai_JudgeNode`, finds the cheapest paths in up to 21 layers, lists the flags and sites it reached, and calls `Ai_CommitRoad` for the cheapest target under the threshold and the limit until none is left ([Computer roads](computer-roads.md)). | confirmed | game | Called by `Ai_SearchFlagRoad`; calls `Ai_JudgeNode` and `Ai_CommitRoad`. |
| `0x470032` | `Ai_JudgeNode` | Judges one grid cell of the road search for the player: a node of another player is left out; a flag becomes a target by the flag mode `+0x1a4`; other nodes get a cost or become a site target by bit 4 of player byte 3 and the evaluator ([Computer roads](computer-roads.md#the-judgment-of-a-node)). | confirmed | game | Called by `Ai_SearchRoad`; calls `BuildSite_Evaluate`. |
| `0x46f7cb` | `Ai_CommitRoad` | Checks the chosen path (no road on a node before the last, a site end judged by the evaluator), puts a flag on a site end, writes the road through `Ai_WriteRoad`, and updates the player's threshold and limit words ([Computer roads](computer-roads.md#the-commit)). | confirmed | game | Called by `Ai_SearchRoad`. |
| `0x46fe00` | `Ai_WriteRoad` | Writes the road's nodes and the flag items' road bits, direction bytes, length class, and far-flag pointers, one node at a time through `0x45086a` ([Computer roads](computer-roads.md#the-commit)). | confirmed | game | Called by `Ai_CommitRoad`. |
| `0x46fe6d` | `Ai_WalkRoad` | Walks a path of three-bit codes from a node and checks that no node before the last has road bits. | confirmed | game | Called by `Ai_CommitRoad`. |
| `0x46a599` | `Ai_SearchFlagRoad` | The flag search: stamps the flags a flag's land roads reach, sets the flag mode, threshold, and limit by whether the walk met a storage's flag by the end of its third layer or a later one, and runs `Ai_SearchRoad` from the flag ([Computer roads](computer-roads.md#the-flag-search)). | confirmed | game | Reads the request byte `+0x42` of the flag items; calls `Route_NextGeneration`. |
| `0x4655d4` | `Ai_AfterSiteFlag` | Leads each road that passes between two neighbors of a new flag through the flag (`0x465d55`), then takes down a road of the flag that leads back to it; its sign tells whether it found one ([Computer roads](computer-roads.md#the-follow-up-of-a-placed-flag)). | confirmed | game | Called by `Ai_CommitRoad` and `Ai_PlaceGoal`. |
| `0x465d55` | `Ai_TakeInRoad` | Replaces the road edge between the neighbors in two adjacent directions of a flag with the two edges through the flag, turns a carrier or settler on the replaced edge, and splits the road at the flag. | confirmed | game | Called by `Ai_AfterSiteFlag`. [Computer roads](computer-roads.md#the-follow-up-of-a-placed-flag). |
| `0x46f6f1`, `0x46f722` | `Ai_AvoidanceShapes` | Data: the cost shapes of the road search's avoidance, 49 bytes around a farm (7 rows of 7) and 169 bytes around a forester's hut (13 rows of 13). | confirmed | game | Read by `Ai_SearchRoad`; the History Edition source reads them into `RuleTables.RoadAvoidance`. [Computer roads](computer-roads.md#costs-and-layers). |
| `0x42a3f1` | `Player_UpdateSettlerCaps` | Counts the players in the game and sums their owned nodes (`+0x112`); where the settler table has at least as many free slots (`+0x48`) as players, shifts the sum into 16 bits and runs `Player_UpdateSettlerCap` for each player. Mission 6's second party is not in the game, so it is in neither the count nor the sum. | confirmed | game | Called by `0x42965c`. [New settlers](new-settlers.md#the-cap). |
| `0x42a567` | `Player_UpdateSettlerCap` | The player's cap of settlers: its share of the owned nodes times `+0x4a`, plus `+0x58`; sets bit 2 of player byte 3 where the sum of the player's 27 counts at `-0x3a` to `-6` is below the cap, else clears it. | confirmed | game | Called by `Player_UpdateSettlerCaps`. [New settlers](new-settlers.md#the-cap). |
| `0x42b18d` | `Player_StepMorale` | Calls `0x42b1ce` for each of the four player blocks. | confirmed | game | Called by `0x42965c`. [Gold and morale](military-gold.md#the-morale-step). |
| `0x42b1ce` | `Player_FormMorale` | Writes player `+0x188` (the gold total: sum of `+0x17c` and `+0x180`, capped), `+0x184` (the morale: the player's share of the game's gold, `+0x4c`, scaled by `+0x5a`, plus `0x400`, adjusted by `+0x15e`; `0x1000` where the total is 0), and `+0x186` (the strength ratio against the other players); clears `+0x178`, `+0x17c`, and `+0x180`. | confirmed | game | Called by `0x42b18d`. [Gold and morale](military-gold.md#the-morale-step). |
| `0x42ecc7` | `Building_HandleStorehouse` | The handler of the building type 0xa, the storehouse, entry 0xa of `0x42cd1d` (an entry of its own; only the table reaches it). The first turn takes a storage item (`Table120_Allocate`), writes its owner, flag slot, and building slot, sets the building's pointer at `+0xe` and bit 4 of byte 5, and posts the message 7; with a full table it does nothing. Later turns ask for a settler of job 0 (keeper) and, with the keeper inside and no emptying switch, of job 21. The first turn returns at `0x42ed8d` and runs no tail; only the turns with bit 4 set reach the tail `0x42edb9`. | confirmed | game | Entry 0xa of `0x42cd1d`. Emulated: `src/Adapters.Tests/Storage/storehouse-stands.txt`. Ported as `CastleRoster.HandleStorehouse`; the message 7 is not posted. [The first turn](storehouse.md#the-first-turn). |
| `0x43cbac` | `Carrier_Start` | The start routine of job 0, entry 0 of `0x43ca54` (jump at `0x43ca54`). Mode `0xfe` goes on at `Settler_EnterStorage`. Otherwise it clears the node's link, sets the request bytes `+0x42` and `+0x44` of the building's flag, and makes the settler job 4 in state `0xc` (the storehouse's keeper). | confirmed | game | Entry 0 of `0x43ca54`. Emulated: `storehouse-stands.txt`. Ported as `CarrierRules.Start`. [The keeper](storehouse.md#the-keeper). |
| `0x42e7e0` | `Building_HandleCastle` | The handler of the building type 0x18, the castle (knights and defence). Ported as far as it keeps the wanted defenders (`CastleRoster.HandleCastle`: it compares the player word `+0x18a` with the count standing at `+0x18c` and swaps, sends back, or posts a defender, [Military settings](military-settings.md#the-castles-handler)); its countdown at `+0x174` (the repeated request for a knight, a counter of its own, apart from the tail's `+0x160`) is not ported. The tail from `0x42edb9`, which the storehouse's handler ends in too, is ported whole (`CastleRoster.Tail`, [Storehouse](storehouse.md#the-first-turn)): the countdown `+0x160` that asks for a settler of job 21, the gold sum `+0x180`, and the clearing of the node's settler link. Entry inferred. At its common tail (from `0x42edb9`) it sets the scratch word `+0x30` of the item block to a map-table address on every turn, and on some turns to a slot address after that, never to the player block: the pig farm's handler reads its rank through that word ([Pig farming](pig-farming.md#the-rank-of-the-request-for-grain)). | confirmed | game | Entry 0x18 of `0x42cd1d` (jump at `0x42cddd`); follows a `ret`. Emulated: `src/Adapters.Tests/Military/castle-defenders.txt`. |
| `0x42ef4c` | `Building_HandleGuardHut` | The handler of the building type 0xb, the guard hut. It picks a byte of the ten-byte table at `0x42efc6` by the building's setting, plus 5 where a table-half bit is set. It stores 2 in a scratch word and goes on to the military tail at `0x42f0d5`. It asks for no worker. Not ported beyond the type's facts. | confirmed | game | Entry 0xb of `0x42cd1d`. [Military buildings](military-buildings.md#the-room-for-knights); the engine's `BuildingEntry.KnightRoom` reads the largest byte of the first five. |
| `0x42efd0` | `Building_HandleWatchtower` | The handler of the building type 0x15, the watchtower. It works as the guard hut's handler does, with the table at `0x42f04a` and the scratch word 4. | confirmed | game | Entry 0x15 of `0x42cd1d`. [Military buildings](military-buildings.md#the-room-for-knights). |
| `0x42f054` | `Building_HandleLargeCastle` | The handler of the building type 0x16, the large castle. It works as the guard hut's handler does, with the table at `0x42f0cb` and the scratch word 8. | confirmed | game | Entry 0x16 of `0x42cd1d`. [Military buildings](military-buildings.md#the-room-for-knights). |
| `0x42dab6` | `Building_HandleGraniteMine` | The handler of the building type 0x5, the granite mine: asks for a settler of job 9, the pickaxe (stock word `0x2e`), no second tool when bits 2, 6, and 7 of its status are clear; with the worker inside it also keeps the rank of its flag's requests from the player word at `+0x140` shifted right by the goods it holds ([Distribution settings](distribution.md#the-words); the engine's `MinerRules`). | confirmed | game | Entry 0x5 of `0x42cd1d`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x42db94` | `Building_HandleCoalMine` | The handler of the building type 0x6, the coal mine: asks for a settler as `0x42dab6` does when bits 2, 6, and 7 of its status are clear; with the worker inside it also keeps the rank of its flag's requests from the player word at `+0x142` shifted right by the goods it holds ([Distribution settings](distribution.md#the-words); the engine's `MinerRules`). | confirmed | game | Entry 0x6 of `0x42cd1d`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x42dc72` | `Building_HandleIronMine` | The handler of the building type 0x7, the iron mine: asks for a settler as `0x42dab6` does when bits 2, 6, and 7 of its status are clear; with the worker inside it also keeps the rank of its flag's requests from the player word at `+0x144` shifted right by the goods it holds ([Distribution settings](distribution.md#the-words); the engine's `MinerRules`). | confirmed | game | Entry 0x7 of `0x42cd1d`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x42dd50` | `Building_HandleGoldMine` | The handler of the building type 0x8, the gold mine: asks for a settler as `0x42dab6` does when bits 2, 6, and 7 of its status are clear; with the worker inside it also keeps the rank of its flag's requests from the player word at `+0x146` shifted right by the goods it holds ([Distribution settings](distribution.md#the-words); the engine's `MinerRules`). | confirmed | game | Entry 0x8 of `0x42cd1d`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x42de2e` | `Building_HandleIronSmelter` | The handler of the building type 0x12, the iron smelter: asks for a settler of job 10 with no tool when bits 2, 6, and 7 of its status are clear; with the worker inside, or on the turn of its request (the bit test at `0x42de94`), it also keeps the ranks of its flag's two requests: the coal's (first word, `+0x43`) from the player word at `+0x152`, read at `0x42dee1`, shifted right by the goods in fill byte 8, and the iron ore's (second word, `+0x45`) from `0xff` shifted right by the goods in fill byte 9 ([Smelting](smelting.md#the-handler), [Distribution settings](distribution.md#the-words)). | confirmed | game | Entry 0x12 of `0x42cd1d`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x42df73` | `Building_HandleGoldSmelter` | The handler of the building type 0x17, the gold smelter: asks for a settler of job 10 with no tool when bits 2, 6, and 7 of its status are clear; with the worker inside, or on the turn of its request (the bit test at `0x42dfd9`), it also keeps the ranks of its flag's two requests: the coal's (first word) from the player word at `+0x154`, read at `0x42e026`, shifted right by the goods in fill byte 8, and the gold ore's (second word) from `0xff` shifted right by the goods in fill byte 9 ([Smelting](smelting.md#the-handler), [Distribution settings](distribution.md#the-words)). | confirmed | game | Entry 0x17 of `0x42cd1d`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x42e522` | `Building_HandleToolmaker` | The handler of the building type 0x13, the toolmaker: asks for a settler of job 18 with the hammer (`0x22`) and the saw (`0x2c`) when bits 2, 6, and 7 of its status are clear; with the worker inside, or after a request that found none (the exhausted flag search wraps the generation word at `[edi]` from 0 to `0xffff` at `0x42c720` and fails through `0x42c75d`, so the bit-6 test at `0x42e588` holds; set at `0x42c01d`), it also keeps the rank of its flag's requests from the player word at `+0x14c` (planks, first word, fill byte 8, read at `0x42e5ec`) and `+0x14e` (iron, second word, fill byte 9, read at `0x42e65d`) shifted right by the goods it holds, the plank rank 0 for a player whose block byte `+0x163` has bit 1 set (`0x42e59d`; [Toolmaking](toolmaking.md#the-two-requests), [The emergency program](emergency-program.md)). Not ported: the limit exit at `0x42c71e`, which leaves the remaining count in `[edi]`, and the bit-6 read after a successful request. | confirmed | game | Entry 0x13 of `0x42cd1d`; the engine's `ToolmakerRules.Turn`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x432c01` | `BoatBuilder_Work` | State `0x29`, the work of job 17: with byte 11 0 and a plank on site (the high nibble of the building's byte 8) it takes it, sets byte 9 to 0 and byte 11 to 1, and claims the node. Each time the timer has run out, byte 11 and byte 9 rise and `0x580` is added. At byte 11 of 9, with no settler on the flag's node, byte 9 goes to 0 and the settler steps out with the good 9 and no destination ([The boat builder](boat-builder.md#the-work)). | confirmed | game | Entry `0x29` of `0x42fca1`; the engine's `BoatBuilderRules`. |
| `0x432e04` | `Toolmaker_Work` | State `0x28`, the work of job 18: with byte 11 0 and no plank or no iron on site (the high nibbles of the building's bytes 8 and 9) it changes nothing; with both it takes one of each, sets byte 11 to 1, the frame `0x90`, the timer `0x5ff`, and claims the node. When the timer has run out, byte 11 rises and, below 4, `0x600` is added to the timer; at 4 the node is let go, one draw of `Rng_StepSettler` picks the tool by the nine weights at `-0x80` to `-0x70` of the player block, byte 11 becomes the tool's good, byte 15 `0xd`, the player's count of the good rises, and the settler steps out with it (state `0xb`) ([Toolmaking](toolmaking.md#the-work-state-0x28)). | confirmed | game | Entry `0x28` of `0x42fca1`; the engine's `ToolmakerRules.Work`. |
| `0x43d511` | `Toolmaker_Start` | The start routine of job 18, entry 0x12 of `0x43ca54`: with byte 11 `0xfe` it goes into the storage; else the node is let go, where byte 11 is not 0 the flag's class bytes become 2 (planks, first word) and 4 (iron, second word) with rank 0, and the settler takes state `0x28` with byte 11 0 (`0x43d5ec`). | confirmed | game | Entry 0x12 of `0x43ca54`; the engine's `ToolmakerRules.Start`. [Toolmaking](toolmaking.md#the-workers-start). |
| `0x42e68c` | `Building_HandleWeaponsmith` | The handler of the building type 0x14, the weaponsmith: asks for a settler of job 19 with the hammer (`0x22`) and the pliers (`0x30`) when bits 2, 6, and 7 of its status are clear; with the worker inside, or on the turn of a request that found none or made the worker, it also keeps the rank of its flag's requests from the player word at `+0x156` (coal, first word) and `+0x150` (iron, second word) shifted right by the goods it holds ([Distribution settings](distribution.md#the-words), [Weaponsmithing](weaponsmithing.md#the-two-requests)). | confirmed | game | Entry 0x14 of `0x42cd1d`. [Mining buildings](mining-buildings.md#the-workers-and-their-tools). |
| `0x43dae0` | `Miner_Start` | The start routine of job 9, the miner's, entry 9 of `0x43ca54`: with byte 11 `0xfe` it goes into the storage as every job's does; else it lets its node go, takes the digging byte of the mine's type, at the first entry writes the flag's request bytes, and takes state `0x1d`. For the granite mine it sets bit 5 of the player's byte `+0x163` (`0x43db97`, [The emergency program](emergency-program.md)). The empty-mine take-down of a computer player is in the miner's stretch 9 (`0x43463a`, at `0x4346ef`; [Mining](mining.md)). | confirmed | game | Entry 9 of `0x43ca54`. [Mining buildings](mining-buildings.md#the-jobs-start), [Mining](mining.md#the-deposit-each-mine-digs). |
| `0x43d035` | `SmelterWorker_Start` | The start routine of job 10, entry 0xa of `0x43ca54`: with byte 11 `0xfe` it goes into the storage; else the node is let go, byte 13 becomes 0 for the type `0x12` and `0xff` for the other, where byte 11 is not 0 the flag's class bytes become 4 (coal) and 2 (iron ore) or 1 (gold ore) with ranks 0, and the settler takes state `0x1e` with byte 11 0 ([Smelting](smelting.md#the-workers-start)). | confirmed | game | Entry 0xa of `0x43ca54`. The engine's `SmelterWorkerRules.Start`. |
| `0x434133` | `SmelterWorker_Work` | State `0x1e`, the work of job 10: with byte 11 0 and no coal or no ore on site (the high nibbles of the building's bytes 8 and 9) it changes nothing; with both it takes one of each, sets bit 4 of the building's status, byte 11 `0xff`, the frame `0x82` (`0x81` for the gold smelter), the count in byte 12 to `0x14`, the timer `0x17f`, and claims the node. When the timer has run out, each stretch lowers the count (the node is let go at 0) and adds `0x180` to the timer; at a count of 0 bit 4 is cleared, byte 11 is 12 (iron) or 15 (gold), and the settler goes on at `0x43e1d0` ([state 0x1e](smelting.md#the-work-state-0x1e)). | confirmed | game | Entry `0x1e` of `0x42fca1`; the engine's `SmelterWorkerRules.Work`. |
| `0x43d5fd` | `Weaponsmith_Start` | The start routine of job 19, entry 0x13 of `0x43ca54`: with byte 11 `0xfe` it goes into the storage; else the node is let go, where byte 11 is not 0 the flag's class bytes become 4 (coal, first word) and 4 (iron, second word) with ranks 0 (`0x43d6ba` to `0x43d6d5`), and the settler takes state `0x27` with byte 11 0 ([Weaponsmithing](weaponsmithing.md#the-workers-start)). | confirmed | game | Entry 0x13 of `0x43ca54`. [Weaponsmithing](weaponsmithing.md#the-workers-start). |
| `0x43cc3f` | `Geologist_Start` | The start routine of job 20, entry 0x14 of `0x43ca54`: with byte 11 `0xfe` it goes into the storage; else it takes state `0x2a`. | confirmed | game | Entry 0x14 of `0x43ca54`. [Mining buildings](mining-buildings.md#the-jobs-start). |
| `0x447d21` | `Geologist_Click` | The player's click in the geologist mode: reads the flag item of the node under the cursor and calls `0x42bdab`; asks for sound 2 on success and 4 on a refusal. | confirmed | game | Reached by a jump of the click table at `0x446c04`. [Geologist](geologist.md#sending). |
| `0x42bdab` | `Geologist_Request` | Loads job 20, the hammer's tool word `0x22`, and no second tool, then enters the worker request at `0x42be14`. | confirmed | game | [Geologist](geologist.md#sending). |
| `0x42be14` | `Building_RequestWorkerAtFlag` | The second entry of the worker request: the flag item is in the registers already, so the lookup of a building's flag is skipped. | confirmed | game | [Geologist](geologist.md#sending). |
| `0x432a3d` | `Geologist_SearchGround` | State `0x2a`: up to eight draws of spiral entries 1 to 64 for a node with no object and a mountain triangle; two signs or eight misses send him home. | confirmed | game | Entry `0x2a` of `0x42fca1`. [Geologist](geologist.md#search). |
| `0x4328a9` | `Geologist_TestGround` | State `0x2b`: reads the node's deposit byte, puts the sign `0x6e` plus twice the type (plus one below an amount of 12) or `0x78`, and reports a find through `0x431c31`. | confirmed | game | Entry `0x2b` of `0x42fca1`. [Geologist](geologist.md#the-test). |
| `0x43848f` | `Geologist_FreeWalkArrived` | The arrival of the geologist's free walk: the test at the node out, the search again or the walk home at the flag back. | confirmed | game | Reached through `0x437ddd`. [Geologist](geologist.md#return). |
| `0x43fdf5` | `Miner_FigureWord` | The miner's figure handler (stub 9 of `0x43f744`): adds `0x1800` to the figure byte below `0x80` and `0x2a80` from `0x80`. | confirmed | game | Stub 9 of `0x43f744`; `ProgramTablesImporter` reads the adds. [Mining buildings](mining-buildings.md#the-jobs-start). |
| `0x43fe85` | `SmelterWorker_FigureWord` | The smelter worker's figure handler (stub 10 of `0x43f744`): adds `0x1900` to the figure byte below `0x80` and `0x2980` from `0x80`. | confirmed | game | Stub 10 of `0x43f744`; `ProgramTablesImporter` reads the adds. [Mining buildings](mining-buildings.md#the-jobs-start). |
| `0x4401e1` | `Toolmaker_FigureWord` | The toolmaker's figure handler (stub 18 of `0x43f744`): adds `0x5800` to the figure byte below `0x80` and `0x5880` from `0x80`. | confirmed | game | Stub 18 of `0x43f744`; `ProgramTablesImporter` reads the adds. [Mining buildings](mining-buildings.md#the-jobs-start). |
| `0x44034c` | `Weaponsmith_FigureWord` | The weaponsmith's figure handler (stub 19 of `0x43f744`): adds `0x5200` to the figure byte below `0x80` and `0x5280` from `0x80`. | confirmed | game | Stub 19 of `0x43f744`; `ProgramTablesImporter` reads the adds. [Mining buildings](mining-buildings.md#the-jobs-start). |
| `0x4403f5` | `Geologist_FigureWord` | The geologist's figure handler (stub 20 of `0x43f744`): adds `0x3900` to the figure byte below `0x80` and `0x4c80` from `0x80`. | confirmed | game | Stub 20 of `0x43f744`; `ProgramTablesImporter` reads the adds. [Mining buildings](mining-buildings.md#the-jobs-start). |
| `0x43dc83` | `Miner_DiggingTable` | Data: four bytes, the digging byte `Miner_Start` (`0x43dae0`) writes for the mine's type 5 to 8: 4, 3, 2, and 1, the type of the deposit the miner digs. With `Miner_YieldTable` it shows that the types 5 to 8 are the granite, coal, iron, and gold mines. | confirmed | game | Read by `Miner_Start`. [Mining](mining.md#the-deposit-each-mine-digs). |
| `0x434941` | `Miner_YieldTable` | Data: five bytes, the good a dig brings out for each deposit type 0 to 4: none, then the goods 14, 11, 13, and 10 (gold ore, iron ore, coal, stone). | confirmed | game | Read by `Miner_Work` (`0x43487f`). [Mining](mining.md#the-deposit-each-mine-digs). |
| `0x43430d` | `Miner_Work` | State `0x1d`, the work of job 9: byte 11 holds the stretch of a cycle (wait with a draw, food check one cycle in eight, the pit head, a rest, three tries at the first 32 spiral entries, coming up, the load, the step out through `0x43e1d0`); the mine's word at 12 is the history of its cycles and `0x8000` posts the empty message. | confirmed | game | Entry `0x1d` of `0x42fca1`. [Mining](mining.md#the-cycle). |
| `0x43910a` | `Settler_WaitInStorageJob10` | The branch of `0x438eeb` for job 10, the smelter worker: returns at once, so the worker enters no list of the castle's waiting settlers (the other jobs go on at `0x4390f3`). | confirmed | game | Entry of job 10 of the jump inside `0x438eeb`. [Mining buildings](mining-buildings.md#the-castles-settlers). |
| `0x42efc6` | `Building_MilitaryRoomTables` | Data: ten bytes for each of the types 0xb, 0x15, and 0x16. Each half of five bytes holds the settings 0 to 4, one half for each state of a table-half bit of the building. The largest byte of the first five is 3, 6, and 12, the manual's knights of a hut, a watch tower, and a castle. | inferred | game | Read by the three handlers; `ProgramTablesImporter` reads the fifth byte of each (`BuildingEntry.KnightRoom`). [Military buildings](military-buildings.md#the-room-for-knights). |
| `0x42f04a` | `Building_MilitaryRoomTables` | Data: ten bytes for each of the types 0xb, 0x15, and 0x16. Each half of five bytes holds the settings 0 to 4, one half for each state of a table-half bit of the building. The largest byte of the first five is 3, 6, and 12, the manual's knights of a hut, a watch tower, and a castle. | inferred | game | Read by the three handlers; `ProgramTablesImporter` reads the fifth byte of each (`BuildingEntry.KnightRoom`). [Military buildings](military-buildings.md#the-room-for-knights). |
| `0x42f0cb` | `Building_MilitaryRoomTables` | Data: ten bytes for each of the types 0xb, 0x15, and 0x16. Each half of five bytes holds the settings 0 to 4, one half for each state of a table-half bit of the building. The largest byte of the first five is 3, 6, and 12, the manual's knights of a hut, a watch tower, and a castle. | inferred | game | Read by the three handlers; `ProgramTablesImporter` reads the fifth byte of each (`BuildingEntry.KnightRoom`). [Military buildings](military-buildings.md#the-room-for-knights). |
| `0x45f402` | `Building_SetEnemyDistance` | Called at the end of a military building's construction (`0x43efa4` to `0x43efe7`, types 0xb, 0x15, 0x16). It scans three groups of 60, 12, and 18 nodes around the building. For the first group with a node of another owner it writes 3, 2, or 1 into the two low bits of the building's status byte, and 0 where no group has one. Ported: `Territory.ScanEnemyDistance`. | confirmed | game | Called by `0x43ef20`, `0x442630`, and `0x442704` (the castle placement). [Military buildings](military-buildings.md#the-end-of-the-construction). |
| `0x43013b` | `Knight_ArriveAtFlag` | State 0x34, a knight on the flag of a military building. The building lies north-west of the flag. A building of another player is conquered: messages post, the owner changes, and `Territory_Update` runs at `0x430b61`. An own building of the types 0xb, 0x15, and 0x16 takes the knight as a reinforcement where its two counts are below the room 3, 6, or 12. The counts are the low and the high nibble of byte 8. The knight steps in, takes state 4, and the count of the low nibble rises. An own castle and a full building send the knight home (state 0x19), and so does a node that holds no military building or one marked for take-down, whoever owns it (`0x43044e`). Another player's castle with defenders in its list leads to state 0x2c; with no defender the capture of the castle is the branch at `0x430469` ([The capture](military-fight.md#the-capture)). The attack and reinforcement walk (state 0x35) leads here, not the walk of a requested knight. A building of another player with an empty list is captured at `0x430469` ([The capture](military-fight.md#the-capture)). Ported: `FightBehavior.AtFlag`. | confirmed | game | Entry 0x34 of `0x42fca1` (jump at `0x42fe41`); the dump holds no function, the Ghidra project holds `0x43013b` to `0x430c5a`. [Military buildings](military-buildings.md#the-attack-arrival). |
| `0x42f0d5` | `Building_HandleMilitary` | The tail the three military handlers jump to. The building wants the number of knights the room table gives for its setting. The setting is the high nibble of the player byte `-4 + distance` (the enemy distance is the index of the load at `0x42ef83`, `0x42f007`, or `0x42f08b` in the handlers), plus 5 where player byte 2 bit 4 is set. The bytes `0x10, 0x21, 0x32, 0x43` come from `0x42055e`. Where the knights on the way plus those inside are fewer, the tail calls `Building_RequestWorker` with the job -1 unless bit 2 of the status byte is set. It sets bit 2 where the call found none. Where more stand inside than it wants, it sends the lowest-level knight out (state 7). With bit 6 of the status byte it sums the gold the building holds and sets the rank of its flag's request for gold ([Gold and morale](military-gold.md#the-request-for-gold)). | confirmed | game | Jump target of `0x42ef4c`, `0x42efd0`, and `0x42f054`. [Military buildings](military-buildings.md#the-request-for-a-knight). |
| `0x43de75` | `Knight_LeaveToAttack` | State `0x41`: the step from the building's door onto its flag, as state 7 is, into state 5 and then the state the launch stored. A settler of another player on the flag turns the knight back inside. | confirmed | game | Set by `Attack_Launch`. [The attack](military-attack.md#leaving-and-walking). |
| `0x43d6e9` | `Knight_Start` | The start routine of the jobs 22 to 26 at a building's door (entries of `0x43ca54`, jump at `0x43cb04`). With byte 11 `0xfe` the knight goes into the storage. A burning building sends it home (state 0x19). Else it joins the building's list of settlers (word 10). A building whose byte 8 is `0xff` (the first castle) gets it as state `0x4b` with the timer 6000 and raises the player's `+0x18c` by 1 (`0x43d788` to `0x43d7c9`). A military building takes it as state `0x46` (type byte `0x2c`), `0x47` (`0x54`), or `0x48` (every other type, compare chain at `0x43d7e8`) with the timer 6000, and adds 15 to byte 8 (one less on the way, one more inside). Where bit 4 of byte 5 was clear, the routine sets it, posts a message, sets the flag's request bytes `0x42`, `0x44`, `0x45` to 0, 8, 0, and calls `Territory_Update`. | confirmed | game | Entries of `0x43ca54` for the jobs 22 to 26. [Military buildings](military-buildings.md#the-knights-arrival). |
| `0x43949a`, `0x4394cd`, `0x439500`, `0x439533` | `Knight_InsideTurn` | The states `0x46`, `0x47`, `0x48` (a knight inside a guard hut, a watchtower, a large castle) and `0x4b` (inside the first castle). Each reads the job's level and picks a limit from the dwords at `0x439569` (4000, 2000, 1000, 500, 250, 125, 62, 31, 0). Each picks a routine from the jumps at `0x43958d`. The routines draw for promotion as the idle knights do (`0x439635` read, the others by their shape). | confirmed | game | Entries `0x46`, `0x47`, `0x48`, `0x4b` of `0x42fca1`. [Military buildings](military-buildings.md#the-knights-inside). |
| `0x434946` | `Settler_ClaimNode` | State 0x1c: takes the node it stands on when no other settler stands there (frame `0x52`, no timer, mode 0) and goes on as state 0x19; else waits. Entry inferred. | confirmed | game | Entry 0x1c of `0x42fca1`. [Settlers](settlers.md#walking-home). |
| `0x435e5d` | `Knight_FreeWalk` | State 0x35, the free walk of a knight. The search of state `0x19` sends the jobs 22 to 26 here (`0x435821`). The routine takes the clock since its last turn off the timer. It tests the six neighbours for a knight of another player in state `0x35`, where a fight begins (states `0x36` and `0x37`, [The fight](military-fight.md#two-ways-a-fight-begins)). It then jumps into the body of `Settler_FreeWalk` at `0x436c70`. | confirmed | game | Entry 0x35 of `0x42fca1` (jump at `0x42fe49`); the dump holds no function. [Removal](removal.md#taking-a-military-building-down). |
| `0x43196a` | `Knight_AttackerAtFlag` | State `0x2c`, the attacker waiting at a building's flag. It tests the building again; with an empty list the attacker returns to state `0x34`. Else it clears bit 0 of building byte 12 (posting a message), takes state `0x2d`, lowers the building's byte 8 by `0xf` (the first castle: player `+0x18c` by 1), and unlinks the last knight of the building's list as the defender (state `0x2e`). | confirmed | game | Entry `0x2c` of `0x42fca1`. [The fight](military-fight.md#how-a-defender-comes-out). |
| `0x431ce2` | `Knight_AttackerWaits` | State `0x2d`: waits for the defender to stand in state `0x2f` (running the defender's turn meanwhile), then sets the attacker to `0x30` and the defender to `0x31`. The code at `0x431d84` inside it is the resolution: the morale-weighted draw of the winner, the loser's weight leaving the strength (`0x431fcd`) and its count (`0x431fe7`), and the draw of a blow sequence from `0x43217f`. | confirmed | game | Entry `0x2d` of `0x42fca1`. [The fight](military-fight.md#the-resolution-who-wins). |
| `0x432003` | `Knight_DefenderToFlag` | State `0x2e`: the defender steps onto the flag (through state 5) and takes state `0x2f`. | confirmed | game | Entry `0x2e` of `0x42fca1`. [The fight](military-fight.md#how-a-defender-comes-out). |
| `0x43216a` | `Knight_DefenderStands` | State `0x2f`: the defender stands on the flag (frame `0x54`) and waits. | confirmed | game | Entry `0x2f` of `0x42fca1`. [The fight](military-fight.md#how-a-defender-comes-out). |
| `0x43217f`, `0x432745`, `0x43274a` | `Fight_BlowTables` | Data: eight blow sequences of 16 entries (values 0 to 4, an end mark), the number of choices for each blow value, and the pose bytes of the blows. | inferred | game | Read by `0x4321ff`. [The fight](military-fight.md#the-blows). |
| `0x4321ff` | `Knight_FightBlows` | States `0x30` and `0x3c`: one blow of the chosen sequence per turn, two generator draws each, the pose frames from the tables, `0x48 + (r & 0x18)` added to the timer. At the sequence's end at a flag (`0x4322c2`) a winning attacker takes state `0x32` and lowers the building's byte 8 by 1, except at the first castle (`0x432388`). | confirmed | game | Entries `0x30` and `0x3c` of `0x42fca1`. [The fight](military-fight.md#the-blows). |
| `0x43279a` | — | The no-op bodies of states `0x31` and `0x3d` (and `0x3b` at `0x43683a`). | confirmed | game | Entries `0x31`, `0x3d`, `0x3b`. |
| `0x43279b` | `Knight_AttackerWon` | State `0x32`: the winning attacker frees the defender's slot, clears the link, and returns to state `0x2c`. | confirmed | game | Entry `0x32` of `0x42fca1`. [The fight](military-fight.md#at-the-end-at-a-flag). |
| `0x432857` | `Knight_Dies` | State `0x33`: the dying figure clears its node word and frees its slot. | confirmed | game | Entry `0x33` of `0x42fca1`. [The fight](military-fight.md#at-the-end-at-a-flag). |
| `0x4362ba`, `0x4362fc`, `0x43635a` | `Knight_FieldFightStart` | States `0x36`, `0x37`, `0x38`: the walker waits, the neighbor waits and turns to `0x38`, which sets N to `0x39` and W to `0x3a` and moves W onto N's node by the table of the six directions at `0x436409`. | confirmed | game | Entries `0x36` to `0x38` of `0x42fca1`. [The fight](military-fight.md#at-the-end-in-the-field). |
| `0x4366a2` | `Knight_FieldFightStep` | The tail of the six direction bodies: W's step frame and time (table `0x43f248`). | inferred | game | Jumped to from `0x4364b9` to `0x436679`. [The fight](military-fight.md#at-the-end-in-the-field). |
| `0x436748`, `0x4367ed` | `Knight_FieldFightWait` | States `0x39` and `0x3a`: N waits for W in `0x3b`, then N takes `0x3c` and W `0x3d` and the resolution runs; W's timer ends in `0x3b`. | confirmed | game | Entries `0x39`, `0x3a` of `0x42fca1`. [The fight](military-fight.md#at-the-end-in-the-field). |
| `0x43683b`, `0x43693d`, `0x436a1a` | `Knight_FieldFightEnd` | States `0x3e` (N won), `0x3f` (W won), `0x40` (afterwards): the winner frees the loser's slot after its timer, restores or clears the vector bytes, and takes `0x40` or `0x35`; state `0x40` walks home or on. | confirmed | game | Entries `0x3e` to `0x40` of `0x42fca1`. [The fight](military-fight.md#at-the-end-in-the-field). |
| `0x43028d` | `Knight_ReinforceOwnBuilding` | The branch of `Knight_ArriveAtFlag` for a building of the attacker's own player: a castle sends it home; a hut, tower, or large castle whose knights inside plus on the way reach the room 3, 6, or 12 sends it home; else byte 8 rises by 1 and the knight steps in (frame `0x28` plus the height difference, state 4, mode `0xff`). Ported: `FightBehavior.AtFlag`. | confirmed | game | Reached from `0x43013b`. [The capture](military-fight.md#the-capture). |
| `0x430469` | `Knight_CaptureBuilding` | The branch of `Knight_ArriveAtFlag` for a building of another player with an empty list: two messages (`0x4304c8`, `0x4304f6`); a castle sets the attacker's timer to 0, raises the conqueror's `+0x15e`, and is taken down by `Building_Remove`; any other building has its goods released, the owner and type counts moved, the ring of two taken down (`0x430719`), its seven nodes given to the conqueror with the roads on five of them taken down (`0x430c5b`), the flag's roads taken down (`0x430985`), its owner bits and byte 8 written, the attacker sent in (state 4, mode `0xff`), and `Territory_Update` run. Ported: `FightBehavior.Capture`, `FightBehavior.CaptureCastle`, `Removal.HandOver`, `Territory.HandOver`. | confirmed | game | Reached from `0x43013b`. [The capture](military-fight.md#the-capture). |
| `0x43858f` | `Knight_ArriveAtFlagWalk` | The arrival of the knights' jobs 22 to 26 at the end of the free walk (entry of `0x437dfb`): where byte 13 is `0x80` the knight takes the generic arrival (`0x4385ab`, home); else it takes state `0x34` with the timer 0. Ported: `HutWork.ArriveByDefault`. | confirmed | game | Reached from `0x437ddd`. [The capture](military-fight.md#the-capture). |
| `0x430c5b` | `Node_TakeDownForConquest` | Takes down the roads and the flag on a node a conquered building's new owner takes (the five nodes other than the flag and the building). Ported: `Removal.HandOver`. | confirmed | game | Called at `0x43077c`, `0x4307a4`, `0x4307eb`, `0x430813`, `0x43083f`. [The capture](military-fight.md#the-capture). |
| `0x461b22` | — | The loop of the castle and storehouse branch of `Building_Remove` over the settlers on the building's node in state 1 or `0xf`: the first twelve go to state `0x1c`, further ones are freed (`0x461c12` calls `Table16_Free`), a freed knight's weight leaving the strength dword (`0x461bdf`) and the job count falling. Not the knight list of a hut. | confirmed | game | Near `0x4617fd`. Emulated: `capture-castle`, `down-store-few`, `down-store-many`. [The take-down](storehouse.md#the-take-down). |
| `0x4349a0` | `Boatman_RowToShore` | State 0x1b: on a node without the lake mark takes state 0x19; else a free walk along the vector over the water, with no arrival. Entry inferred. | confirmed | game | Entry 0x1b of `0x42fca1`. [The boatman](carriers.md#a-road-that-goes). |
| `0x4350f8` | `Boatman_SeekShore` | State 0x1a: the nearest flag of the player with a land road in the spiral entries 1 to 258, else a drawn node with no object, becomes the vector of state 0x1b. Entry inferred. | confirmed | game | Entry 0x1a of `0x42fca1`. [The boatman](carriers.md#a-road-that-goes). |
| `0x4353ef` | `Settler_SearchFlag` | State 0x19: when the timer has run out, searches the spiral table (entries 1 to 258) for the nearest flag of the settler's player with a land road and sets the vector to it; with none, a random offset. Entry inferred. | confirmed | game | Entry 0x19 of `0x42fca1`. [Settlers](settlers.md#walking-home). |
| `0x4385ab` | `Settler_ArriveHome` | The generic arrival at the end of a free walk: on a flag of its player with a land road the settler starts the walk to a storage (state 2, mode `0xfe`); elsewhere searches again (state 0x19). Entry inferred. | confirmed | game | Jumps from `Settler_ArrivalByJob` and the jobs' branches; follows a `ret`. [Settlers](settlers.md#walking-home). |
| `0x43cc5f` | `Settler_EnterStorageJob21` | The mode `0xfe` entry of job 21 into a storage; also counts the settler in word `0x40` of the storage item. Ported (`WalkHomeBehavior.EnterStorage`, `CastleRoster.RequestJobless`). Entry inferred. | inferred | game | Job 21 entry of `0x43ca54` (jump at `0x43cafc`); follows a `ret`. |
| `0x43ceea` | `Settler_EnterStorageJob4` | The mode `0xfe` entry of job 4 into a storage, the keeper's way back in: clears the node's settler word, state `0xc`, timer `0x3f`; writes nothing in the storage item ([The keeper](storehouse.md#the-keeper)). | confirmed | game | Job 4 entry of `0x43ca54` (jump at `0x43ca74`); the engine's `WalkHomeBehavior.EnterStorage`. |
| `0x4457e6` | `Player_SetDefaults4` | Writes the nine tool weights into player `-0x80` to `-0x70`, one word each with a one-byte displacement ([Distribution settings](distribution.md#the-words)). | confirmed | game | Only caller is `0x42055e`; `ProgramTablesImporter.DistributionDefaults` reads the words. |
| `0x447699` | `Panel_LowerDefenders` | The click that lowers the castle's wanted defenders (player word `+0x18a`) by 1, refused at 1, and asks for the panel redraw ([Military settings](military-settings.md#the-settings)). | confirmed | game | Reached through the panel's button table. |
| `0x4476cc` | `Panel_RaiseDefenders` | The click that raises the castle's wanted defenders by 1, refused at 99, and asks for the panel redraw. | confirmed | game | Reached through the panel's button table. |
| `0x4478e2` | `Panel_SetWeakAttackers` | The click that clears the attackers bit (bit 1 of player byte 2): weak attackers. | confirmed | game | Reached through the panel's button table. |
| `0x44791c` | `Panel_SetStrongAttackers` | The click that sets the attackers bit (bit 1 of player byte 2): strong attackers. | confirmed | game | Reached through the panel's button table. |
| `0x448c72` | `Panel_LowerOccupation` | The click that lowers the occupation (high nibble) of the line in the click's word by 1, refused where it equals the kept minimum. | confirmed | game | Reached through the panel's button table. |
| `0x448cc7` | `Panel_RaiseOccupation` | The click that raises the occupation of a line by 1, refused at 4. | confirmed | game | Reached through the panel's button table. |
| `0x448d10` | `Panel_LowerKept` | The click that lowers the kept minimum (low nibble) of a line by 1, refused at 0. | confirmed | game | Reached through the panel's button table. |
| `0x448d55` | `Panel_RaiseKept` | The click that raises the kept minimum of a line by 1, refused where it equals the occupation. | confirmed | game | Reached through the panel's button table. |
| `0x454c8d` | `Panel_DrawMineFood` | Draws the distribution panel of the food to the four mines: the title, then one bar for each of the player words `+0x140` to `+0x146` through `0x455861`. The panels of `+0x148` to `+0x150` (body at `0x454dcc`), of `+0x152` to `+0x15a` (`0x454ee9`), and of the nine tool weights (`0x4551d5`) have the same form. The panels draw and write nothing; the click handlers (`0x448abe` to `0x448b65` for the tools, `0x448daa` to `0x448f55` for the words) store the clicked bar's position times `0x51e` ([Distribution settings](distribution.md#what-the-panels-write)). | confirmed | game | Table `0x454d51` of its zones; the draws of the engine's Settings list stand in. |
| `0x455861` | `Panel_DrawSettingBar` | Draws one bar of a distribution panel: the player word divided by `0x51e` is the number of cells, 0 to 50. | confirmed | game | Called from the four panels' bodies. |
| `0x42e429` | `Building_HandleBoatBuilder` | The handler of the building type 3 (entry 3 of `0x42cd1d`): asks for a settler of job 17 with the hammer (`0x22`) when bits 2, 6, and 7 of its status are clear, and sets the rank of its flag's first request word from the high byte of the player word at `+0x14a`, shifted right by the goods the fill byte 8 counts ([The boat builder](boat-builder.md#the-request-for-the-worker)). The name is inferred. | confirmed | game | Entry 3 of `0x42cd1d`; the engine's request (`ProgramTablesImporter.WorkerRequestAddresses`) and `BoatBuilderRules.Turn`. |
| `0x462d6d` | `Good_Kinds` | Data: 32 bytes, for each good the byte of the destination building's fill a lost good counts against (0 byte 8, 1 byte 9). | confirmed | game | Read at `0x462cc2` (`Good_ReleaseRequest`); ported as the entry's counter (`GoodEntry.Counter`, built in `ProgramTablesImporter.Catalog`). |
| `0x464117` | `Good_DestinationClasses` | Data: two bytes for each good, a class and the offset of a request word; class `0xff` sends the good to storage at once. | confirmed | game | Read at `0x46440e` and `0x4644ab` in `Table70_Pass`. [Goods](goods.md). |
| `0x475244` | `Ai_EvaluateAction` | The evaluator that eight of the nine scorers of `Ai_RunActions` run first: it starts the running product at `0xffffffff` and multiplies it by five factors from the counters ([Computer survey](computer-survey.md#the-attack-scorers)): three complements of the building counts of the military types 11, 21, 22, and 24 in the arrays 2, 1, and 0 (the more military buildings near the target, the lower), then a factor that rises with the storage count (type 10) over the four arrays, and one that rises with the player's own nodes in all rings. | confirmed | game | Called by eight of the nine scorers of `0x4754b0`; `0x475950` skips it. Emulator-checked through the scorers. |
| `0x4754b0` | `Ai_RunActions` | Runs all nine scorers `0x47556e`, `0x4756ed`, `0x475950`, `0x475a7e`, `0x475c95`, `0x475e14`, `0x475ef6`, `0x475fd5`, `0x4760b4` in a row, with no selection. Each scores an enemy military building as an attack target from the ring counts around it; a score above 0 is recorded through `Ai_RecordGoal` as goal `0x1a` to `0x22`, in that order. The scorers write no game state. A scorer records only a score that is not 0: its last instruction tests the score word. | confirmed | game | Only caller is `Ai_UpdatePlayer`. |
| `0x47556e` | `Ai_ScoreAttackWeapons` | Goal `0x1a`: scores an attack target by the weapons industry around it: coal mines, iron mines, iron smelters, and weaponsmiths. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x4756ed` | `Ai_ScoreAttackIndustry` | Goal `0x1b`: scores an attack target by the wider industry around it: the weapons industry's coal mines, iron mines, and iron smelters, plus toolmakers, woodcutters, foresters, and sawmills. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x475950` | `Ai_ScoreAttackGold` | Goal `0x1c`: scores an attack target by the gold industry around it: coal mines, gold mines, and gold smelters. It skips `Ai_EvaluateAction` and scales the score `0x4756ed` left. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`. |
| `0x475a7e` | `Ai_ScoreAttackFood` | Goal `0x1d`: scores an attack target by the food industry around it: fishers, farms, butchers, pig farms, mills, and bakers. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x475c95` | `Ai_ScoreAttackMaterials` | Goal `0x1e`: scores an attack target by the building materials around it: woodcutters, stonecutters, foresters, and granite mines. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x475e14` | `Ai_ScoreAttackGoldDeposit` | Goal `0x1f`: scores an attack target by the gold deposits around it: the geologist's gold signs plus gold mines. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x475ef6` | `Ai_ScoreAttackIronDeposit` | Goal `0x20`: scores an attack target by the iron deposits around it: the geologist's iron signs plus iron mines. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x475fd5` | `Ai_ScoreAttackCoalDeposit` | Goal `0x21`: scores an attack target by the coal deposits around it: the geologist's coal signs plus coal mines. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x4760b4` | `Ai_ScoreAttackStoneDeposit` | Goal `0x22`: scores an attack target by the stone deposits around it: the geologist's granite signs plus granite mines, and the stone heaps in ring 2. The arithmetic is confirmed, the meaning likely. | inferred | game | Only caller is `Ai_RunActions`; calls `Ai_EvaluateAction`. |
| `0x47619e` | `Ai_ChooseGoal` | Points the registers `+0x20` to `+0x2c` at the four counter arrays at player `+0x1dc`, `+0x234`, `+0x28c`, and `+0x2e4`. Then for each of the goals 0 to 25 whose bit the goal mask in register `+8` holds, in order, it calls the goal's condition and records the score the condition leaves in the low word of register `+0x1c` through `Ai_RecordGoal` where the condition's flags say so (a non-zero word, and for the goals 5 to 8 a non-zero product) ([The goal conditions](computer-survey.md#the-goal-conditions)). | confirmed | game | Only caller is `Ai_UpdatePlayer`. Emulator verb `choose`. |
| `0x476529` | `Ai_RecordGoal` | Records a score for the goal in `eax` and the node at `+0xfc` and `+0xfe` of the player's block in the goal's list at `+0x434` (eight entries of six bytes): an entry that holds the node takes the score; otherwise the score replaces the last entry with the least score, unless it is lower ([Computer survey](computer-survey.md#the-goal-lists)). | confirmed | game | Called by `Ai_ChooseGoal` and `Ai_RunActions`. Emulator-checked through the scorers. |
| `0x47661b` | `Ai_GoalFactorsOne` | Six factors that eleven goal conditions share, multiplied onto the running product: the owner counters weighed as a whole (clamped to 3999 at `0x47664e` and to 19999 at `0x4766a8`), the military buildings, and two more. It also shifts the register `+0x14` left by 2; `Ai_RunSearches` reads that register's word (`0x479025`), so the shift matters only to a caller that leaves a non-zero high byte there ([The goal conditions](computer-survey.md#the-goal-conditions)). | confirmed | game | Called by the conditions of the goals 9, 10, 12 to 14, 16 to 20, and 23. Emulator verb `choose`. |
| `0x476862` | `Ai_GoalFactorsTwo` | Five factors that five goal conditions share, multiplied onto the running product: complements of owner counters of the second and third arrays, and two weighted counters. | confirmed | game | Called by the conditions of the goals 1 to 4 and 15. Emulator verb `choose`. |
| `0x4769ed` | `Ai_GoalFactorsThree` | Three factors that five goal conditions share, multiplied onto the running product: complements of two owner counters of the second array and a factor over the military buildings. | confirmed | game | Called by the conditions of the goals 5 to 8 and 25. Emulator verb `choose`. |
| `0x476af1` | `Ai_GoalCondition00` | Goal 0, the flag: the score `0x9c40` where no other node is near and the road counter is 0, `0x88b8` where the road counter is `0xffff`, the counter at `0xa` (nodes with the water mark) is at least 12, and the word at player `+0x368` or at `+0x3ac` is not 0; otherwise nothing. | confirmed | game | Only caller is `Ai_ChooseGoal`. Emulator verb `choose`. |
| `0x476b6b` | `Ai_GoalCondition01` | Goal 1: `Ai_GoalFactorsTwo`, then factors over the counters at `0xa` and `0xc`; nothing where the near count at `0xa` is below `0x50`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x476862`. |
| `0x476caf` | `Ai_GoalCondition02` | Goal 2: `Ai_GoalFactorsTwo`, then factors over the counters at `0xe`, `0x1c`, `0x1e`, `0x2c`, `0x3a`, `0x3c`, and `0x4a`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x476862`. |
| `0x476eb4` | `Ai_GoalCondition03` | Goal 3: `Ai_GoalFactorsTwo`, then two factors over `0x1e`, `0x3a`, and `0x2c`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x476862`. |
| `0x476f68` | `Ai_GoalCondition04` | Goal 4: `Ai_GoalFactorsTwo`, then factors over `0x1e`, `0x3a`, `0x40`, and `0x12`; the product is 0 where a building of the type 4 lies near (offset `0x12`, third array's 3 rings). | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x476862`. |
| `0x477073` | `Ai_GoalCondition05` | Goal 5: `Ai_GoalFactorsThree`, then factors over `0x48` and `0x14`. Ends on the whole product's flags. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x4769ed`. |
| `0x477114` | `Ai_GoalCondition06` | Goal 6: `Ai_GoalFactorsThree`, then factors over `0x46` and `0x16`. Ends on the whole product's flags. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x4769ed`. |
| `0x4771b5` | `Ai_GoalCondition07` | Goal 7: `Ai_GoalFactorsThree`, then factors over `0x44` and `0x18`. Ends on the whole product's flags. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x4769ed`. |
| `0x477256` | `Ai_GoalCondition08` | Goal 8: `Ai_GoalFactorsThree`, then factors over `0x42` and `0x1a`. Ends on the whole product's flags. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x4769ed`. |
| `0x4772f7` | `Ai_GoalCondition09` | Goal 9: `Ai_GoalFactorsOne`, then factors over `0x1c`, `0xe`, `0x2c`, `0x4a`, and `0x3c`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x4774f1` | `Ai_GoalCondition10` | Goal 10: `Ai_GoalFactorsOne`, then factors over `0x1e` and `0x3a`; the product is 0 where other players' nodes lie near; then owner factors of the second and first arrays. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x477656` | `Ai_GoalCondition11` | Goal 11: factors over the owner counters 2 and 4 and the counter `0x20` (the building type 11, a military one); the product is 0 where one lies in the near rings. | confirmed | game | Only caller is `Ai_ChooseGoal`. |
| `0x4777f3` | `Ai_GoalCondition12` | Goal 12: `Ai_GoalFactorsOne`, then factors over `0x4a`, `0x3e`, and the counters `0x22` to `0x2a`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x4779c2` | `Ai_GoalCondition13` | Goal 13: `Ai_GoalFactorsOne`, then factors over `0x26`, `0x22`, and `0x24` of the second array. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x477ab8` | `Ai_GoalCondition14` | Goal 14: `Ai_GoalFactorsOne`, then factors over `0x22` and `0x24` of the second array. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x477b61` | `Ai_GoalCondition15` | Goal 15: `Ai_GoalFactorsTwo`, then factors over `0x1e`, `0x3a`, `0x22`, `0x2a`, and `0x28`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x476862`. |
| `0x477cac` | `Ai_GoalCondition16` | Goal 16: `Ai_GoalFactorsOne`, then factors over `0x28`, `0x22`, and `0x2a` of the second array. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x477da2` | `Ai_GoalCondition17` | Goal 17: `Ai_GoalFactorsOne`, then factors over `0xe`, `0x1c`, and `0x2c` of the second array. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x477e98` | `Ai_GoalCondition18` | Goal 18: `Ai_GoalFactorsOne`, then factors over `0x18`, `0x16`, `0x2e`, `0x30`, and `0x32`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x478021` | `Ai_GoalCondition19` | Goal 19: `Ai_GoalFactorsOne`, then factors over `0x2c`, `0x2e`, and `0x30`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x478118` | `Ai_GoalCondition20` | Goal 20: `Ai_GoalFactorsOne`, then factors over `0x16`, `0x2e`, and `0x32`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x47820f` | `Ai_GoalCondition21` | Goal 21: owner and military factors, then a clamp of a sum of the counters `0xc` to `0x3a` of the second array to 511 (the clamp to 3999 at `0x478294` is the owner counters'). | confirmed | game | Only caller is `Ai_ChooseGoal`. |
| `0x47849d` | `Ai_GoalCondition22` | Goal 22: as goal 21 with other limits and shifts. | confirmed | game | Only caller is `Ai_ChooseGoal`. |
| `0x47872c` | `Ai_GoalCondition23` | Goal 23: `Ai_GoalFactorsOne`, then factors over `0x1a`, `0x16`, and `0x38`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x47661b`. |
| `0x478823` | `Ai_GoalCondition25` | Goal 25, the geologist: `Ai_GoalFactorsThree`, then factors over `0x14` to `0x1a` of the fourth array and `0x42` to `0x48` and `0x56` of the third and fourth. The clamp at `0x478916` replaces a sum from `0xff` with `0x18`, not with `0xfe`. | confirmed | game | Only caller is `Ai_ChooseGoal`; calls `0x4769ed`. |
| `0x47895d` | `Ai_GoalCondition24` | Goal 24, the castle: 15 factors over the owner counters, the terrain counters 6 and 8, `0xa`, `0x3c`, `0x3e`, `0x40`, and `0x4c` to `0x52`, then by the start stock level at player `+0x162` (below 8, 8 to 14, 15 and more) three, two, or no more. | confirmed | game | Only caller is `Ai_ChooseGoal`. |
| `0x478f2b` | `Ai_RunSearches` | Clears the first counter array at player `+0x1dc`, then runs the ring searches of the site class at player `+0x101` (0 none, 1 flag, 2 mine, 3 small, 4 large, 5 castle, written by `BuildSite_Evaluate`), each followed by a copy of the sum into one of the other three arrays. [The ring searches](computer-survey.md#the-ring-searches). | confirmed | game | Only caller is `Ai_UpdatePlayer`. Emulator verb `search`. |
| `0x479213` | `Ai_ObjectCounters` | Data: 128 bytes, one per map object code, each the byte offset of the counter a ring search adds the ring weight to (0 counts nothing, bit 7 sends the search to the node's building type). Counter offsets, not weights. | confirmed | game | Loaded at `0x479053`, `0x4790ac`, `0x479105`, `0x47914f`, `0x479196`, `0x4791ec`. |
| `0x479293` | `Ai_RingScanFull` | A ring search that counts owners, objects by the table, terrain, and deposits (the castle class's). Calls itself once for each ring. | confirmed | game | Called by `Ai_RunSearches`. |
| `0x479403` | `Ai_RingScanBuilt` | A ring search that counts owners, objects, buildings by type, roads, and terrain 0x55 (the small and large classes' first two stages). | confirmed | game | Called by `Ai_RunSearches`. |
| `0x47958c` | `Ai_RingScanBuiltPlain` | `Ai_RingScanBuilt` without the terrain 0x55 count. | confirmed | game | Called by `Ai_RunSearches`. |
| `0x4796f1` | `Ai_RingScanOwners` | A ring search that counts owners only. | confirmed | game | Called by `Ai_RunSearches`. |
| `0x47978c` | `Ai_RingScanFinished` | A ring search that counts owners, objects, and the types of finished buildings, with no roads (the class with no site). | confirmed | game | Called by `Ai_RunSearches` at `0x479066`. |
| `0x4798e0` | `Ai_RingScanFlag` | The flag class's search: a terrain test of the node and two neighbors that stands in for the rings, else three rings of owners, water marks, and roads. | confirmed | game | Called by `Ai_RunSearches`. |
| `0x479a9a` | `Ai_CopyCountersTo3` | Copies the first counter array (22 dwords) over the fourth array, `+0x108` further. Not a search. | confirmed | game | Called by `Ai_RunSearches` at `0x47906b`. |
| `0x479abc` | `Ai_CopyCountersTo2` | Copies the first counter array over the third array, `+0xb0` further. | confirmed | game | Called by `Ai_RunSearches`. |
| `0x479ade` | `Ai_CopyCountersTo1` | Copies the first counter array over the second array, `+0x58` further. | confirmed | game | Called by `Ai_RunSearches`. |

| Address | Name | Role | Status | Layer |
| --- | --- | --- | --- | --- |
| `0x42a313` | `Storage_HandOutOrder1` | Data: the first of three orders of hand-out steps read by `Storage_HandOutGoods` (`0x42965c`): steps of three words (a request word's offset, a class, a stock word's offset or -1), ended by a negative word; the order for any draw but 0 and 1. | confirmed | game | `ProgramTablesImporter` reads it (`RuleTables.Distribution`). [Materials](construction-materials.md#the-castles-hand-out). |
| `0x42a35d` | `Storage_HandOutOrder2` | Data: the order the draw 0 picks. | confirmed | game | As `0x42a313`. |
| `0x42a3a7` | `Storage_HandOutOrder3` | Data: the order the draw 1 picks. | confirmed | game | As `0x42a313`. |
| `0x437dfb` | `Settler_ArrivalByJob` | Data: the 8-byte jumps by job to each job's end of the free walk. | confirmed | game |
| `0x43c92b` | `Building_DoorSpeeds` | Data: one byte for each building type, the door speed (xor `0x1f` scales a step time). | confirmed | game |
| `0x43f248` | `Settler_StepTimes` | Data: 16-bit words, the time of a step for each step shape. | confirmed | game |

Sites:

- `0x428e1c`: the lake detail of a node: one draw; `0x428e21` gates only the growth on the detail less 10 as a signed byte; the move to a lake neighbour at `0x428e3f` runs for every detail (in `Map_ObjectPass`).
- `0x42bbea`: the request clears the job bits of a jobless settler (`& 0x83`) to make it a carrier; no tool taken (in the Ghidra function `0x42b4bc`, `Road_RequestBoatman`).
- `0x42fc88`: the jump by the state byte into the table at `0x42fca1` (in `Settler_Dispatch`).
- `0x4354b8`: forms the owner bits of the settler's player; `0x43560c`: the random choice where no flag is near; `0x435821`: a knight takes state 0x35 in place of the free walk (in `Settler_SearchFlag`, `0x4353ef`).
- `0x436e96`: the step from the memory row; `0x437072`: the choice from the vector's heading class; `0x4375ee`: the try of the other five directions (in `Settler_FreeWalk`).
- `0x437f8f`: the woodcutter at the end of its walk compares the node's object code with 8 and `0x18` (a tree); `0x438011`: puts the log (good 7) on the flag through `Flag_PutGood` (in `Settler_FreeWalkArrived`).
- `0x438c11`: compares the drawn node's object code with 8 and `0x18` (in `Woodcutter_SearchTree`).
- `0x43910b`, `0x4391eb`, `0x4392cb`, `0x4393ab`: the knights of the jobs 22 to 25 draw for promotion (limits 4000, 2000, 1000, 500), reached through the jumps by job at `0x43904b` (in `Settler_WaitInStorage`).
- `0x439985`: the step against a chain of blocked settlers; `0x43a24e`: a settler bound for a storage that finds no road on takes state 0x19 (in `Settler_Walk`).
- `0x43a6c1`: two settlers that block each other pass; `0x43a791`: a blocked step marks the heading and waits `0x7f` (in `Settler_StepEast`).
- `0x43aea4`: a carrier with byte 15 negative on a flag is sent to a storage, before the delivery and the exchange ([Carriers](carriers.md#the-carriers-walk)); `0x43b410`: the end of the exchange of goods at a flag that starts at `0x43af07` (in `Settler_WalkRoad`).
- `0x43c9cf`: a settler entering a building whose link is 0 takes state 0x19 (in `Settler_PassDoor`).
- `0x46427c`, `0x464364` to `0x46444c`, `0x464539`, and `0x464aa8` lie in the goods part of a flag's turn. They hold these parts, which `Table70_Pass` runs:
  - the thermometer of goods per direction, kept at `+0x218` to `+0x21b` and built at every turn, and the count of the flag's goods at `+0x24e`, set only on a turn that routes them ([Goods](goods.md#the-turn-of-a-flags-goods));
  - the destination of a good with none;
  - the direction chosen from the low bits of a work register that the turn carries from place to place, when some road holds a carrier and no storage was reached (`0x464561` to `0x46459a`, [Goods](goods.md#the-road-of-a-good-that-reaches-no-storage));
  - the start of the direction search.
- `0x4650b9`: the end of the loop over a flag's places, the last instruction of the goods turn (in `Flag_VisitRoads`).
- `0x47664e`: clamps a value to 3999 (`0xf9f`), which the code scales as a multiplier, not an archive entry (in `0x47661b`). The same clamp is at `0x478294` (in `0x47820f`).

### Random generator and map start

Note: [Map start](map-start.md).

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x466ade` | `Rng_Step` | Advances the random generator by one step. | confirmed | game | Reads `Rng_State`. |
| `0x41ee3b` | `FreeGame_NewSeed` | Draws three values as the free-game seed, then falls through into `Game_Start`. Its only entry is the jump at `0x41e701` at program start. | confirmed | game | Calls `Rng_Step`. |
| `0x4692d4` | `FreeGame_RandomizeOpponents` | Seeds the generator from the masked free-game seed and draws the settings of the computer players and the persons. Then one or two more draws empty seat 3, or the seats 2 and 3 ([Map start](map-start.md#the-opponents-from-the-seed)). | confirmed | game | Called by `FreeGame_NewSeed` and `FreeGame_OpenScreen`. |
| `0x4692aa` | `FreeGame_OpenScreen` | Action 12: opens the free-game page and calls `FreeGame_RandomizeOpponents`; draws no new seed. Entry inferred. | inferred | game | Slot `0x4681a8`. |
| `0x4690aa` | `StartScreen_SetBar` | Action 14: points at the human player's start stock level (`+0x37a`) and sets it from the height of the click on the bar, 40 at the top to 0 at the bottom, through the bar code at `0x46919a` that the other bar actions share ([Castle](castle.md#the-start-stock)). Entry inferred; not a function in the dump. | confirmed | game | Slot `0x4681b8` of the table at `0x468148`. |

Sites:

- `0x4425a1`, `0x47a374`: the generator step, inline. `0x47a374` runs in `Sound_Play` on the timer
  thread.
- `0x467831`: the seed is shown as four 12-bit groups.
- `0x467ee1`: edited groups are written back into the seed.
- `0x468b3d`: a free game masks the seed words into the map seed.
- `0x4688f4`: a mission takes the map seed from its record.
- `0x41eeb9`: the game start calls `MapGen_Generate`.
- `0x466b93`: the return of `Rng_Step`; the harness runs one step to it.

### Map generation

Notes: [Map start](map-start.md), [Map form](map-form.md).

`Game_Start` calls `Map_SetGeometry`, then `MapGen_InitParams`, then `MapGen_Generate`. Passes marked
with an asterisk draw from the random generator. `MapGen_StepProgress` runs between the passes and draws
nothing. The call order of `MapGen_Generate`:

1. Copy `Map_Seed` into `Rng_State`, then `Rng_Step` twice.
2. `MapGen_ResetProgress`, `MapGen_ClearMap`, `MapGen_SeedHeights`\*, `MapGen_SubdivideHeights`\*,
   `MapGen_LimitSlopes`, `MapGen_FillLakes`\*, `MapGen_LowerToWaterLevel`, `MapGen_ClassifyTerrain`,
   `MapGen_KeepMainLand`, `MapGen_ScaleHeights`.
3. `MapGen_PlaceTerrainAndObjects`\*, in this order: `MapGen_GradeWaterDepth`, `MapGen_SetShoreTerrain`,
   `MapGen_PlacePatches`\*, `MapGen_BlendPatchEdges`, `MapGen_MarkPeaks`, the 15 object scatter passes
   `0x424175` to `0x4246f4`\*, `MapGen_PlaceDeposits3`\*, `MapGen_PlaceDeposits2`\*,
   `MapGen_PlaceDeposits1`\*, `MapGen_PlaceDeposits4`\*, `MapGen_ResolveObjectOverlap`.
4. `MapGen_MarkWaterAdjacent`, `MapGen_CountResource1`, `Minimap_Build`; then set `Game_Flags` bit 5.

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x42195c` | `Map_SetGeometry` | Derives the map masks, row stride, tile count, and neighbor steps from `Map_Width` and `Map_Height`; a tile is two 4-byte records, the second 4 times the columns after the first. It also sets the settler table's free count C (`+0x48`), B = C / 8 (`+0x58`), and K = C − B × p (`+0x4a`), p the players whose start byte is not 0; mission 6's second party has a start byte of 0 and is not in p. | confirmed | game | Called by `Game_Start`. |
| `0x421530` | `MapGen_InitParams` | Sets the water level (20) and the lake radius (14) and clears other generator fields. It ends by taking the first slot of the flag, building, and settler tables for a dummy ([Item tables](item-tables.md#the-slot-limits), [Goods](goods.md)). | inferred | game | Called by `Game_Start`. Only the first two stores (water level, lake radius) are ported and emulated. |
| `0x4216e9` | `MapGen_Generate` | Seeds the generator from `Map_Seed` and runs the generation passes. | confirmed | game | Called by `Game_Start` at `0x41eeb9`. |
| `0x4218ca` | `MapGen_ResetProgress` | Zeroes the progress counter. | confirmed | game | Called by `MapGen_Generate`. |
| `0x4218d8` | `MapGen_StepProgress` | Draws segments of the progress bar. | inferred | game | Called between the passes. |
| `0x421cdc` | `Game_SetMoraleShare` | Sets the state word `+0x5a`: `0x2800` for each player in the game, counted from four bytes of the state (`+0x1d6`, `+0x1da`, `+0x1de`, `+0x1e2`), the players' start bytes. Mission 6's second party has a start byte of 0, so it is not counted and a game of player 0 and that party has `0x2800`. | confirmed | game | [Gold and morale](military-gold.md#the-morale-step). |
| `0x421d3a` | `MapGen_ClearMap` | Zeroes the map buffer. | confirmed | game | Pass. |
| `0x421d71` | `MapGen_SeedHeights` | Sets one random height on every 16th column and row. | confirmed | game | Pass; calls `Rng_Step`. |
| `0x421e75` | `MapGen_SubdivideHeights` | Fills the heights by midpoint subdivision from step 16 down to 1. | confirmed | game | Pass; calls `Rng_Step`. |
| `0x4220ec` | `MapGen_DisplaceMidpoint` | Sets one midpoint height from the mean of two heights and a random offset. | confirmed | game | Called by `MapGen_SubdivideHeights`. |
| `0x42215a` | `MapGen_LimitSlopes` | Repeats until no neighbor differs by more than 32 in height. | confirmed | game | Pass. |
| `0x42223b`, `0x4222ad` | `MapGen_LimitSlopeStepA`, `MapGen_LimitSlopeStepB` | One neighbor correction; the two routines are identical copies. | confirmed | game | Called by `MapGen_LimitSlopes`. |
| `0x422a0e` | `MapGen_FillLakes` | Floods each level up to the water level, then turns the lake marks into water and shore. | confirmed | game | Pass; calls `Rng_Step`. |
| `0x422b72` | `MapGen_FloodLevel` | Runs `MapGen_GrowLake` on each tile at the current level. | confirmed | game | Called by `MapGen_FillLakes`. |
| `0x422bf3` | `MapGen_GrowLake` | Marks a lake around a low tile and grows it ring by ring up to the lake radius. | confirmed | game | Called by `MapGen_FloodLevel`. |
| `0x423041` | `MapGen_GrowLakeTile` | Adds one tile to a growing lake. | confirmed | game | Called by `MapGen_GrowLake`. |
| `0x42231f` | `MapGen_LowerToWaterLevel` | Lowers every height so that water is 0 and the shore is 1. | confirmed | game | Pass. |
| `0x422857` | `MapGen_ClassifyTerrain` | Sets the terrain of each triangle from the sum of its corner heights. | confirmed | game | Pass. |
| `0x42297f` | `MapGen_TerrainFromHeightSum` | Maps a height sum to a terrain code. | confirmed | game | Called by `MapGen_ClassifyTerrain`. |
| `0x4223de` | `MapGen_KeepMainLand` | Keeps the first land mass that covers a quarter of the map and floods the rest. | confirmed | game | Pass. |
| `0x42280a` | `MapGen_ClearByte3` | Zeroes byte 3 of all tiles. | confirmed | game | Called by `MapGen_KeepMainLand`. |
| `0x42237d` | `MapGen_ScaleHeights` | Scales the heights from 0 to 250 down to 0 to 32. | confirmed | game | Pass. |
| `0x42336d` | `MapGen_PlaceTerrainAndObjects` | Runs the terrain detail, object, and deposit passes in a fixed order. | confirmed | game | Pass. |
| `0x4234bd` | `MapGen_GradeWaterDepth` | Grades water terrain by distance to the shore. | confirmed | game | Called by `MapGen_PlaceTerrainAndObjects`. |
| `0x423536` | `MapGen_SetShoreTerrain` | Sets the shore terrain. | confirmed | game | Called by `MapGen_PlaceTerrainAndObjects`. |
| `0x42355f` | `MapGen_ReplaceTerrainNear` | Replaces one terrain code by another where a third is next to it. | confirmed | game | Called by the terrain passes. |
| `0x423789` | `MapGen_HasTerrainNearUpper` | Tests the neighborhood of an upper triangle for a terrain code. | confirmed | game | Called by `MapGen_ReplaceTerrainNear`. |
| `0x4238b2` | `MapGen_HasTerrainNearLower` | The same for a lower triangle. | inferred | game | Called by `MapGen_ReplaceTerrainNear`. |
| `0x4239db` | `MapGen_PlacePatches` | Places terrain patches at random positions. | confirmed | game | Calls `MapGen_RandomPos`. |
| `0x423aa3` | `MapGen_RandomPos` | Draws a random map position. | confirmed | game | Calls `Rng_Step`. |
| `0x423b30` | `MapGen_SpiralPos` | Returns the position at an index of `Map_SpiralTable` around a center. | confirmed | game | Called by the patch and deposit passes. |
| `0x423c10`, `0x423cc7` | `MapGen_CanPatchLower`, `MapGen_CanPatchUpper` | Test whether a triangle can take a patch. | confirmed | game | Called by `MapGen_PlacePatches`. |
| `0x423d74` | `MapGen_BlendPatchEdges` | Blends the edges of the patches. | confirmed | game | Calls `MapGen_ReplaceTerrainNear`. |
| `0x423e6a` | `MapGen_ResetTypes7To9` | Sets terrain codes 7 to 9 back to 5. | confirmed | game | Called by `MapGen_BlendPatchEdges`. |
| `0x423fec` | `MapGen_MarkPeaks` | Marks local height maxima with an object. | confirmed | game | Called by `MapGen_PlaceTerrainAndObjects`. |
| `0x424755` | `MapGen_ScatterObjects` | Places clusters of objects on fitting terrain with the parameters a scatter pass set. | confirmed | game | Calls `Rng_Step`. |
| `0x423f07` | `MapGen_RandomSpiralPos` | Draws a random position near a cluster center. | confirmed | game | Calls `Rng_Step`. |
| `0x424802` | `MapGen_FitsTerrain` | Tests whether all triangles around a tile lie in a terrain range. | confirmed | game | Called by the scatter and deposit passes. |
| `0x424a9e` | `MapGen_PlaceDeposits` | Places resource deposits in rings of decreasing amount. | confirmed | game | Calls `Rng_Step`. |
| `0x424be5` | `MapGen_FillDepositRing` | Writes one ring of a deposit into the resource layer. | confirmed | game | Called by `MapGen_PlaceDeposits`. |
| `0x424976` | `MapGen_PlaceDeposits1` | Places resource type 1. | confirmed | game | Calls `MapGen_PlaceDeposits`. |
| `0x4249bc` | `MapGen_PlaceDeposits2` | Places resource type 2. | confirmed | game | Calls `MapGen_PlaceDeposits`. |
| `0x424a03` | `MapGen_PlaceDeposits3` | Places resource type 3. | confirmed | game | Calls `MapGen_PlaceDeposits`. |
| `0x424a58` | `MapGen_PlaceDeposits4` | Places resource type 4. | confirmed | game | Calls `MapGen_PlaceDeposits`. |
| `0x424c57` | `MapGen_ResolveObjectOverlap` | Keeps large objects only where their neighbors are free. | inferred | game | Called by `MapGen_PlaceTerrainAndObjects`. |
| `0x4232ef` | `MapGen_MarkWaterAdjacent` | Marks tiles next to water. | confirmed | game | Pass. |
| `0x421841` | `MapGen_CountResource1` | Sums the amounts of resource type 1. | confirmed | game | Pass. |
| `0x421d28` | `Map_ScanWindowTable` | Data: 16-bit words, by map size value, the window of the retry scan (16, 30, 55, 90, 150, 220, 350, 500 buildings for the sizes 1 to 8; no size reads the word 0). | confirmed | game | `Map_SetGeometry` copies the entry into `+0x52`; read by `Sim_ClearRetryBits`; read from the executable by `ProgramTablesImporter` (`RuleTables.ScanWindow`). |

The 15 object scatter passes `0x424175`, `0x4241e3`, `0x424247`, `0x4242ab`, `0x42430f`, `0x424373`,
`0x4243d7`, `0x42443b`, `0x42449f`, `0x424503`, `0x424567`, `0x4245cb`, `0x42462f`, `0x424693`, and
`0x4246f4` each set the parameters of `MapGen_ScatterObjects` and call it. They have no rows.

Sites:

- `0x424ad8`: `MapGen_PlaceDeposits` tests the resource layer one byte past the tile it writes.
- `0x421546`: the end of the first two stores (water level, lake radius); the emulator harness stops here (in `MapGen_InitParams`).
- `0x421749`, `0x421761`, `0x421774`, `0x421779`, `0x42178c`, `0x42179f`, `0x4217b2`, `0x4217c5`, `0x4217d8`, `0x4217eb`, `0x421803`, `0x421808`: the instructions after the seeding and after the calls of the passes `MapGen_ClearMap` to `MapGen_ScaleHeights`, `MapGen_MarkWaterAdjacent`, and `MapGen_CountResource1`, where the emulator harness and the Windows check read the state; `0x421808` ends the last pass. `0x421757`, `0x42176a`, `0x421782`, `0x421795`, `0x4217a8`, `0x4217bb`, `0x4217ce`, `0x4217e1`, `0x4217f4`: the calls of `MapGen_StepProgress` (in `MapGen_Generate`).
- `0x423372`, `0x423385`, `0x423398`, `0x4233ab`, `0x4233be`, `0x4233d1`, `0x4233d6`, `0x4233e9`, `0x4233ee`, `0x423401`, `0x423406`, `0x423419`, `0x42341e`, `0x423423`, `0x423428`, `0x42343b`, `0x423440`, `0x423445`, `0x42344a`, `0x42344f`, `0x423462`, `0x423475`, `0x423488`, `0x42349b`: the instructions after each pass call, `MapGen_GradeWaterDepth` through the 15 scatter passes to `MapGen_PlaceDeposits4`, where the emulator harness records a step. `0x42337b`, `0x42338e`, `0x4233a1`, `0x4233b4`, `0x4233c7`, `0x4233df`, `0x4233f7`, `0x42340f`, `0x423431`, `0x423458`, `0x42346b`, `0x42347e`, `0x423491`: the calls of `MapGen_StepProgress` (in `MapGen_PlaceTerrainAndObjects`).
- `0x4234a4`, `0x4234b7`: the last two calls of `MapGen_StepProgress`, each after a pass; `0x4234ae`: the instruction after the call of `0x424c57`, the last recorded step end of the emulator (in `MapGen_PlaceTerrainAndObjects`).

### Castle and build sites

How the program judges a node for a flag, a building, or the first castle, and what placing the castle writes.
The rules are in [Build sites](build-sites.md) and [Castle](castle.md).

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x41f1f4` | `Castle_PlaceAtStart` | For one player: when the start position is not negative, copies it to the player block, centers the view, judges the node, and calls `Castle_Place`. Skips every player of a free game. | confirmed | game | Called by `Game_PlacePlayers` once for each player; start positions at state `+0x1e6` to `+0x1ed`. |
| `0x41f2d2` | `Mission_PlaceMilitary` | Places a finished military building of the game state's type (`+0x27a`: 11 the guard hut, 21 the watchtower, 22 the large castle) on the player block's node (`+0xfc`, `+0xfe`): judges the node, places the building through `Building_Place` with the object code 2 for the guard hut and 3 for the others, sets its occupied bit and clears its site bit, then creates one knight of job 22 (the player's bits in byte 0) inside it for each place of its room (3, 6, or 12) in the state `0x46`, `0x47`, or `0x48` with the timer 6000, each pointing to the one before it, raises the player's knight counts (`-0xe`, `+0x11a`) for each, and runs `Territory_Update`. | confirmed | game | Called by `Game_PlacePlayers` four times. Emulated by the verb `mission:`. [Military buildings](military-buildings.md#a-second-partys-buildings). |
| `0x41f6a5` | `Map_BuildNeighborOffsets` | Turns the spiral table into the masked node offsets at state `+0xc4`, 295 of them. | confirmed | game | Called by `Game_Start` and `Game_ResumeLoaded`. |
| `0x442630` | `Castle_PlaceFromClick` | The click action for the castle: judges the node under the cursor and places the castle where the node state is 7 and the site is 5, else asks for the error sound. | confirmed | game | Called by `0x440d23` for build action 5. |
| `0x442704` | `Castle_Place` | Takes the first slots of the storage, building, and flag tables, writes the castle, its flag, the heights, and the start stock, sets bit 0 of the player's byte 2 (the castle bit) and bit 3 of its byte 3, and calls `Castle_CreateSettlers`. Where one of the tables is full it frees the slots it took and writes nothing. | confirmed | game | Called by `Castle_PlaceAtStart`. |
| `0x442f0c` | `Castle_CreateSettlers` | Sets bit 2 of player byte 3, then creates the castle's 20 first settlers one by one through `Settler_CreateInStorage`, gives each its job, and takes their tools and the three knights' weapons from the storage item. At `0x442fd4` the first settler's slot goes to the owner's `+0x16e` and to the castle building's word at 10. It also goes into the settler word of the castle's node. | inferred | game | Called by `Castle_Place`. [New settlers](new-settlers.md#knights). |
| `0x44333d` | `Settler_CreateInStorage` | Where player byte 3 bit 2 is set and the settler table has a free slot, creates a settler of job 21 in state 1 in the first storage of the player (slot order) whose byte 1 bit 2 (the bar on new settlers) is clear and whose word `+0x40` is 0, else in the one with the fewest settlers without a job (`+0x40`); in a knight try (player `+0x10e` not 0) first only among storages that hold goods 25 and 26, then among all. Returns the sign flag set where it made none. | confirmed | game | Called by `Castle_CreateSettlers` and `Player_MakeSettlers`. Emulated: `src/Adapters.Tests/Settlers/storehouse-supply.txt`. Ported as `SettlerSupply.Pick`. [New settlers](new-settlers.md#making-one-settler). |
| `0x442244` | `Flag_PlaceFromButton` | The flag button: judges the node under the cursor and, where the site is not 0 and the node state is 4, 6, or 7, goes on to `Flag_Place`, else to the error report (`0x44c768`). It first clears view byte 0 bit 7, so the build markers are judged again. | confirmed | game | Called by `0x440d23`. |
| `0x4422c5` | `Flag_Place` | Takes the first free slot of the flag table, writes the flag bit and the flag object on the node, moves the node's deposit to its neighbors, and stores the slot as the node's link. Where the node state at `+0x100` is 4 (the node holds road bits) it then calls `Road_SplitAtFlag` on the node. | confirmed | game | Called by `Flag_PlaceFromButton` (`0x4422c3`) and twice by `Road_ClickStep` (`0x44426c`, `0x444491`). See [Roads](roads.md#a-flag-on-a-road). |
| `0x45d7ad` | `Table70_Allocate` | Takes the first free slot of the flag table, clears the item, and leaves the slot number in the registers; reports a full table. | confirmed | game | Called by `Flag_Place`, `Castle_Place`, `0x421530`, and `0x449a63`. |
| `0x45da8f` | `Table18_Allocate` | Takes the first free slot of the building table ([Item tables](item-tables.md)). | confirmed | game | Called by `0x421530`, `Castle_Place`, and `0x449a63`. |
| `0x45dd1c` | `Table120_Allocate` | Takes the first free slot of the storage table ([Item tables](item-tables.md)). | confirmed | game | Called by `Castle_Place`. |
| `0x45e121` | `Table16_Allocate` | Takes the first free slot of the settler table ([Item tables](item-tables.md)). | confirmed | game | Called by `0x421530`, `Settler_CreateInStorage`, and `0x41f2d2`. |
| `0x449f58` | `Flag_MoveDeposit` | Moves the resource deposit of a node that is about to hold a flag to the nodes around it. | confirmed | game | Called by `Flag_Place` and `0x449a63`. |
| `0x449a63` | `Building_Place` | Places a building on the judged node (`+0xfc`, `+0xfe` of the player block): takes a building slot, and a flag slot unless the node state at `+0x100` is 5. It writes the building's object and marks on the node. Where the node state is not 5 it writes a flag on the south-east node as `Flag_Place` does: the object code 1, the flag bit `0x80`, the deposit moved through `Flag_MoveDeposit`, and the new slot as the link. Where the node state is 5 it takes the flag that stands there. | confirmed | game | Two callers, none a player's click: `0x41f2f6` (the start-of-mission placement `0x41f2d2`, which hands it a building of type 2 or 3 with no node-state check) and `0x42d274` (in `Building_Free`, only where the node state is 5, 6, or 7). Where the node state is 6 it ends with a call of `Road_SplitAtFlag` on the south-east node (`0x449f12`). The click that places a building is not recovered. See [Castle and build sites](build-sites.md#placing-a-building). |
| `0x44a0aa` | `Deposit_MergeInto` | Adds a deposit to the byte of one node: into an empty byte, or into one of the same type up to 31, carrying the rest on. | confirmed | game | Called by `Flag_MoveDeposit`. |
| `0x44db26` | `Render_DrawFlag` | Draws a flag (object code 1): the flag sprite, then the road stubs and goods that wait at it. | inferred | game | Called by `Render_DrawRowTiles` for object code 1. |
| `0x4617fd` | `Building_Remove` | Takes a building down. It marks the building (it burns, `0x42cb2d`) and clears the marks of the building on its node and its flag. It clears the class bytes of its flag's request words (`+0x42`, `+0x44`), sends its worker home, and releases what waits for it (`0x4312ed`). It takes its flag down where no road leaves it. The castle and the storage have a branch of their own: where the item stands it counts the goods in its outstanding slots lost (`0x462c8d`), takes its words at `+0x20` and `+0x22` off the total of resource 1, frees the item (`Table120_Free`, `0x45e012`), and runs the loop `0x461b22` over the settlers inside ([the take-down](storehouse.md#the-take-down)). A military building (types `0xb`, `0x15`, `0x16`) calls `Territory_Update` where the word at 10 is not 0, and the castle always. The storage branch leaves bit 4 of byte 5 set. Where bit 6 of byte 5 is set the castle's worker branch clears bit 3 of the owner's byte 3, lowers the owner's `+0x15e`, writes `0x1fff` to the word at 10, and sends the settler the owner's `+0x16e` names home (state `0x19` or `0x1c`; 0 names none). It sends the knights in its list home (state `0x19` or `0x1c`) where bit 6 of the status byte is set. A building site has none of this: it clears its fills and its planks needed and takes the clock into the word at 14. Not a placement. | confirmed | game | Called by `0x45ed5f` and `0x4615cf`. See [Removal](removal.md#taking-a-building-site-down) and [the military branch](removal.md#taking-a-military-building-down). |
| `0x4615cf` | `Click_Remove` | The remove click: runs the check `0x44b6e6` on the node, takes a flag down through `0x462153` where the check says class 2, a building through `0x4617fd` where it says class 3, and asks for the error sound otherwise. | confirmed | game | Called by the click handler `0x440d23`. See [Removal](removal.md). |
| `0x462d88` | `Click_RemoveRoad` | The click that takes a road down: the check must say class 4 (a node of a road that is no flag), then `0x462e1d` runs; else the error sound. | confirmed | game | Called by the click handler `0x440d23`. See [Removal](removal.md). |
| `0x462153` | `Flag_TakeDown` | Takes a flag down: a flag with roads joins those of its first and last direction into one between the flags at their far ends, a single road with itself ([Removal](removal.md#a-road-of-one-step-at-a-lost-flag)). The flag then goes as one with no road does (settlers walking to it go home, its goods are counted lost, its slot is freed). | confirmed | game | Called by `0x45ed5f`, `0x4615cf`, and `0x4617fd`. |
| `0x462c8d` | `Good_CountLost` | Counts a lost good back: the goods 14 and 15 against the total of resource 1, and a good with a kind against the byte of the fill of the building at its destination flag. | confirmed | game | Called by `0x462153`, `0x4617fd`, `0x46385b`, and `0x466719`. |
| `0x462bbc`, `0x462bf8`, `0x462ad5` | `Flag_ClearPlayerRequests`, `Player_ClearRequestWords`, `Building_ClearPlayerRequests` | Clear, in the player blocks, the request words that name the flag or building being taken down. `0x462ad5` also clears the first-site word of the emergency program that names the building's slot, ported ([The emergency program](emergency-program.md)); the request words are not ported (the engine keeps no request words in the player block). | confirmed | game | Called by `0x462153` and `0x4617fd`. |
| `0x4312ed` | `Flag_ReleaseGoods` | Releases what waits for the building at a flag: settlers on their way to it go home, a carrier's good for it loses its destination, goods on any flag headed for it lose destination and direction, and the outstanding slots of the storage items that name the flag are emptied (`0x431882` to `0x431924`). | confirmed | game | Called by `0x4617fd`. [The goods a storage has handed out](removal.md#the-goods-a-storage-has-handed-out). |
| `0x42cf9d` | `Building_Free` | The end of a burning building: clears the marks of its node, its object and link, and frees its slot. | inferred | game | Called by `0x42cb2d`. Judges the node again with `BuildSite_Evaluate` and calls `Building_Place` at `0x42d274` where the node state is 5, 6, or 7 and the site fits a type taken from the table at `0x42d307`. |
| `0x45d974`, `0x45dc0d`, `0x45e273`, `0x45e012` | `Table70_Free`, `Table18_Free`, `Table16_Free`, `Table120_Free` | Free a slot of the flag, building, settler, and storage tables: clear the slot's bit in the table's bitmap and, at the end of the table, let the count fall past the free slots. | confirmed | game | Called by the teardown routines. |
| `0x43007b` | `Settler_StateDismissed` | State `0x44`: a carrier sent home from where it waited takes its node when no settler stands on it, clears byte 1 of record B of the node, and goes on as state `0x19`, a boatman as state `0x1a`. | confirmed | game | State table entry. |
| `0x4300f1` | `Settler_StateRejoined` | State `0x45`: a carrier that waited at the end of a road that was joined takes state `0x43` with the highest road direction of its node as its heading, and runs it. | confirmed | game | State table entry. |
| `0x43bc52` | `Carrier_WaitAtEnd` | The end of a carrier's road: with a road that holds two carriers the carrier counts its turns and after four leaves the road; with a good waiting at the far end it does nothing; else it takes state `0x42`. Taking it, it writes the player (low two bits of the settler's byte 0) with bit 7 set (`0x43bcf0`) to byte 1 of record B of its node and clears the node's settler word. | confirmed | game | Called by the step routines of `0x43ad78` (`0x43b788` and siblings). |
| `0x44b6e6` | `BuildSite_Evaluate` | Judges the node in the player block (`+0xfc`, `+0xfe`) and leaves the node state, the site, and the height at `+0x100` to `+0x102`. | confirmed | game | Called by the click handlers, `Castle_PlaceAtStart`, `Building_Free`, the computer player, and `BuildHelp_DrawRowMarkers`, its only caller on the drawing side. |
| `0x44ba52` | `BuildSite_EvaluateFromSouthEast` | The judgment from the south-east node on, for a node with no road bits and no object: also entered from `0x44b63a`. It clears bit 1 of byte 3 of the player block where no node of the first ring holds a flag (`0x44bb91`), and sets or clears bit 0 where a node of the second ring holds a building of type 11, 21, 22, or 24 (`0x44bf01` to `0x44bfc9`). | inferred | game | Called by `BuildSite_Evaluate` and `0x44b63a`. |
| `0x44bd72` | `BuildSite_EvaluateBuilding` | The judgment for a node that holds a building, with its own copy of the conditions; its third-ring term (`0x44c151` to `0x44c204`) widens the range of the heights by the target height of a large site that waits for its digger ([the digger](digging.md#a-site-that-waits-in-the-build-site-evaluator)). | inferred | game | Called by `BuildSite_Evaluate` and `BuildSite_EvaluateFromSouthEast`. |
| `0x44be72` | `BuildSite_SortTriangle` | Sorts one terrain code into plain land, mountain, or other kind. | confirmed | game | Called by `BuildSite_EvaluateBuilding`. |
| `0x45e375` | `Territory_Update` | Gives the nodes around a changed node their owners. It runs five passes over the scratch grid: the influence of every castle and occupied military building, the owner assignment with the per-player owned-node counts, the take-down (`0x45ed5f`), and the enemy-distance rescan. | confirmed | game | Called by the start-of-mission placement (`0x41f2d2`), `Castle_Place` (`0x442704`), and `Building_Remove` (`0x4617fd`); the removal calls it for a military building only where the word at 10 of the item, the settler inside, is not 0. [Territory](territory.md). |
| `0x442e8a` | `Castle_StartStockRows` | Data: five rows of 26 start stock numbers, for the levels 0, 10, 20, 30, and 40. | confirmed | game | Read by `Castle_Place` through `+0x162` of the player block. |
| `0x41e640` | `Map_ObjectClassTable` | Data: 128 bytes, the class (size) of each object code; code 1 is class 3 (flag), codes 2 to 4 are classes 4 to 6 (buildings, castle), generated trees and stones classes 1 and 2. | confirmed | game | Stored into `+0xc8` by `0x41dbea`; read from the executable by `ProgramTablesImporter` (`RuleTables.ClassOf`). |
| `0x45e44b` | `Territory_ClearScratch` | Clears the scratch grid (4 planes of 17 by 17 bytes, game state `+0xbc`). | confirmed | game | Only caller is `Territory_Update`. [Territory](territory.md#the-update). |
| `0x45e4ca` | `Territory_Influence` | Scans the window of 33 by 33 nodes around the changed node for castles (types 0x18) and military buildings (0xb, 0x15, 0x16). It adds each one's weights over its radius mask into the plane of its player. A site, a burning building, and an unoccupied military building add none. | confirmed | game | Only caller is `Territory_Update`. [Territory](territory.md#the-influence-scan). |
| `0x45eb4c` | `Territory_Assign` | Over the 17 by 17 nodes around the changed node, gives each node to the player of the highest weight (the lowest number on a tie, nobody on 0). It keeps each player's count of owned nodes (`+0x112`): it adds 1 where a node takes an owner and takes 1 where it loses one. It calls `0x45ed5f` for a node that changes from one owner. | confirmed | game | Only caller is `Territory_Update`. [Territory](territory.md#the-owner-assignment), [New settlers](new-settlers.md#the-cap). |
| `0x45ed5f` | `Territory_TakeDown` | Takes down what a player had on a node that lost its owner: the building on the node and on its neighbors (`Building_Remove`), and the roads and the flag round it (`Road_TakeDown`, `Flag_TakeDown`). The order is the node, then its six neighbours east, south-east, south, west, north-west, north, then the flag. | confirmed | game | Called by `Territory_Assign`. [Territory](territory.md#the-owner-assignment), [Removal](removal.md#the-take-down-of-a-lost-node). |
| `0x45e881`, `0x45e88b`, `0x45e895` | `Territory_WeightRows` | Data: ten bytes for each of the castle (and the large castle), the watchtower, and the guard hut: the weight at each value of the radius mask, 0 to 9, where 0xff holds the node outright. | confirmed | game | Loaded by `Territory_Influence` at `0x45e625`, `0x45e648`, and `0x45e66b`; read by `ProgramTablesImporter` (`TerritoryClaim`). [Territory](territory.md#the-influence-scan). |
| `0x45e89f` | `Territory_RadiusMask` | Data: 289 bytes, a mask of 17 by 17 nodes: 9 less the distance from the middle out to 8 steps, 0 beyond. | confirmed | game | Loaded by `Territory_Influence` at `0x45e6cd`; checked by `ProgramTablesImporter`. [Territory](territory.md#the-influence-scan). |
| `0x45f154` | `Territory_EnemyDistance` | Over the 51 rows of the hexagon within 25 steps of the changed node, runs the `Building_SetEnemyDistance` scan for each castle and military building. Ported: `Territory.Update` ends with it. | confirmed | game | Only caller is `Territory_Update`. [Territory](territory.md#the-enemy-distance-rescan). |
| `0x45f565` | `Building_EnemyScanOffsets` | Data: the words of the three scan groups of `Building_SetEnemyDistance`, 60, 12, and 18 words, each closed by a word of -1. A word divided by 4 is an entry of the spiral table (`0x6745d8`, the seeds from entry 259 on). **Emulated:** the importer reads them as `EnemyScan`. | confirmed | game | Read by `Building_SetEnemyDistance`. [Military buildings](military-buildings.md#the-end-of-the-construction). |
| `0x44ec2f` | `Building_DrawGuardHut` | With a knight inside draws the building (object 171), then the flag's mark: the object 182 plus 4 times the enemy distance plus the clock's phase, at the node's column times 8 less 14, raised by 2 pixels for each knight. Stub of the jump table `0x44e3aa`. | confirmed | game | Calls `0x44da4d`, `0x44de9a`. [Military buildings](military-buildings.md#the-drawing). |
| `0x44f5dd` | `Building_DrawWatchtower` | As `Building_DrawGuardHut` for object 158: the mark at the column times 8 plus 13 and the row less 18, raised by 1 pixel for each knight. | confirmed | game | Calls `0x44da4d`, `0x44de9a`. [Military buildings](military-buildings.md#the-drawing). |
| `0x44f6b0` | `Building_DrawLargeCastle` | As `Building_DrawGuardHut` for object 152: the building twice, then the mark at the column times 8 less 12 and the row less 21, raised by 1 pixel for each 2 knights. | confirmed | game | Calls `0x44da4d`, `0x44de9a`. [Military buildings](military-buildings.md#the-drawing). |
| `0x674a30` | `BuildSite_NeighborTiles` | Data: a list of tile pointers around a node; the build-site checks read the object byte of each; game state `+0x98e`. | inferred | game | Read by `BuildSite_EvaluateFromSouthEast`, `Road_UpdateCursor`, `BuildSite_Evaluate`, `0x44bd72`. |

Sites:

- `Building_Draw` (`0x44e329`) draws a building by byte 4 of its item through the jump table at `0x44e3aa`. The castle that stands
  (`0x60`) reaches `Gfx_DrawCastle` (`0x44f91d`) and the castle under construction (`0xe0`) reaches
  `Gfx_DrawCastleGrowing` (`0x44fd2f`); both draw object 178, entry 1428 ([the castle under construction](construction.md#the-castle-under-construction)).
- `0x45f402` sets the two low status bits of a finished military building from the owners around it ([Military buildings](military-buildings.md#the-end-of-the-construction)); ported as `Building.EnemyDistance`.
- `0x44e62b` to `0x44fd2f`: the building stubs that the jump table at `0x44e3aa` in `0x44e329` reaches; each stores an object number and jumps or calls into `Gfx_DrawObjectSprite` or `Gfx_DrawSpriteBase320`. `0x44e62b` stores object 0xa7 (entry 1417), `0x44e63b` object 0xa8 (entry 1418); `0x44e636` and on to `0x44f928` are the jumps into `Gfx_DrawObjectSprite` for objects 152 to 171 and 174; `0x44e653` tests object byte 9 before `0x44e6c5` draws byte 9 plus 174 plus 320; `0x44e720`, `0x44e86d`, `0x44e9ba`, `0x44eb07` and `0x44e781`, `0x44e8ce`, `0x44ea1b`, `0x44eb68` draw 152 and 153 plus 320; `0x44ecfc`, `0x44f6aa`, `0x44f79a`, `0x44f82d` draw entries 502 to 517; `0x44ee56`, `0x44eeda`, `0x44ef5e`, `0x44efd8`, `0x44f05c`, `0x44f0e0`, `0x44f160`, `0x44f1e3` draw the first byte of a pair of the table `0x44f225` plus 320 (data after the jump at `0x44f220`, code again at `0x44f325`); `0x44f42e` and `0x44f528`, `0x44f5c8`, `0x44f908` are tail jumps for 474 to 481 and 448 to 455; `0x44f3a8` forms 188 plus 0 to 3 and jumps at `0x44f3ae`; `0x44ec2a` jumps with 192; `0x44f933` to `0x44fa5d` store an index of 1 to 23 for the table that `0x44fc87` reads before the call at `0x44fcac`; `0x44fa74` jumps for object 144; `0x44faf3`, `0x44fba7` draw 330 and 328. Source: [Graphics archives](graphics-archives.md#entries-no-routine-reads), [Graphics images](graphics-images.md).
- `0x461b77`: a settler inside the building is sent home: its state byte (`+0xa`) is set to `0x1c` and nothing else (in `Building_Remove`).

### Roads

How the player draws a road between two flags, what the commit writes, and how a road is drawn. The rules are in
[Roads](roads.md).

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x440c24` | `View_HandleClick` | The click handler of a game view: routes a click on the map or on a panel; in road mode the click on a node runs the step at `0x443f62`. | inferred | game | Called by `0x440b01`. |
| `0x440d23` | `View_RunButtonAction` | Runs the action of the button a click hit: the road button (action `0x18`) starts road mode, the flag and castle buttons place theirs. With bit 3 of the view's flag byte at `+1` set (the second pointer button held) the road, flag, and building buttons (actions 1 to 4, 8, `0x11`, `0x12`, `0x17`, and `0x18`) only run `0x4417db`, which toggles bit 6 of byte 0 (the build-site overlay, [Build sites](build-sites.md#the-build-site-overlay)) where bit 1 is set and road mode (bit 7) is off, and place nothing; the building buttons without the bit open the building panels and place nothing. | inferred | game | Called by `0x440c24`. |
| `0x443f62` | `Road_ClickStep` | The click on a node in road mode, inside `0x440c24`: works out the direction from the end of the road to the node, checks it against the mask of allowed directions, takes a step back, extends the road, or ends it at a flag. With bit 3 of the view's flag byte at `+1` set, a click on a node that the check `0x44b6e6` gives a site (and where bit 1 of the player block's byte at `+3` is clear: unrecovered) puts a flag there (`Flag_Place`) and ends the road at it; without the bit a click on a node with road bits is refused. | confirmed | game | Entered by jumps inside `0x440c24`; returns at `0x44477f`. See [Roads](roads.md#a-flag-on-a-road). |
| `0x44b6ce` | `Road_UpdateCursor` | In road mode, leaves at `+0xd0` of the view the mask of the directions in which the road's end may go on, and the sprite words of entries 1 to 6 of the road cursor's list (`+0xaa` to `+0xc8`): 44 for a refused direction, 45 for the way back once the length at `+0xce` is not 0, else 39 plus the neighbor's height less the end's (`0x44c6ff`). It refuses a direction whose node holds an object of class 2 or 4 of the class table. A tree (class 1) does not refuse it. | confirmed | game | Called by `0x440b01`. See [Roads](roads.md#the-road-markers). |
| `0x444e68` | `Road_Commit` | Walks the drawn road from the flag it ends at back to the one it started at, checks the owner of every node and that the triangles beside the road are all land or all water, and joins the two flags' items. | confirmed | game | Called at `0x444534` by the step. |
| `0x4454e7` | `Road_LengthClass` | Turns a road's length into a class 0 to 7 (steps up at 4, 6, 7, 10, 13, 18, and 24) that the commit stores for each end. | confirmed | game | Called by `Road_Commit`. |
| `0x442002` | `Road_Cancel` | Leaves road mode and takes the road drawn so far off the map, from the road's end back, one bit pair for each step counted at `+0xce`. | confirmed | game | Called by `0x440d23`, `0x444534`. |
| `0x462e1d` | `Road_TakeDown` | Takes a road down from a node of it: the two lowest road bits of the node, each followed by `0x463204` to a flag. Where the second bit is 4 and bit 5 is also set, it takes 5. On a flag these are two roads, and the flag's own item keeps both. Nothing goes where `0x444b29` fails. | confirmed | game | Called by `0x45ed5f` and `0x462d88`. See [Removal](removal.md). |
| `0x463204` | `Road_TakeDownWalk` | Walks from a node along one direction to the flag at the road's end, clearing the road's bits; settlers on the road go home (`0x46385b`), waiting carriers are dismissed (`0x463ef9`), and the flag at the end loses the road. | confirmed | game | Called by `0x462e1d`. |
| `0x46385b` | `Settler_DismissFromRoad` | Sends a settler on a road home (state `0x19`, a boatman not on his way `0x1a`): one on its way to a building or a road frees what it was to take, one that carries a good counts it lost. | confirmed | game | Called by `0x463204`. |
| `0x463a40` | `Road_GatherSettlers` | Walks a road from a flag to the flag at its end, counts its steps, and takes the settlers on it into a list (a waiting carrier takes state `0x45`). It leaves its result in a block of 8 bytes plus the list (`Road_GatherResultA`, `Road_GatherResultB`): the steps, the settlers listed, the slot of the end flag, the direction by which the road leaves that flag. | confirmed | game | Called by `0x462153` and, once for each of the two roads under a new flag, by `Road_SplitAtFlag`. |
| `0x4662e2` | `Road_SplitAtFlag` | Splits the road under a node that just took a flag into two roads: walks both ways to the end flags, keeps the carrier on its way to the end it targets, and links each half through `Road_LinkHalf`. Asks for no carrier. | confirmed | game | Called by `Flag_Place` (`0x44239e`) and `Building_Place` (`0x449f12`). See [Roads](roads.md#a-flag-on-a-road). |
| `0x466719` | `Road_LinkHalf` | Joins the new flag to one end flag of a split road: the road bit, the land bit, the length class, the pointers and the far direction at both ends, the carrier count and mark, with the settlers beyond the class's capacity sent away. | confirmed | game | Called twice by `Road_SplitAtFlag`; calls `Road_LengthClass` and `Good_CountLost`. |
| `0x674adc`, `0x674b04` | `Road_GatherResultA`, `Road_GatherResultB` | Data: the two result blocks of `Road_GatherSettlers` that `Road_SplitAtFlag` fills, one for the lower and one for the higher direction of the node's road. | confirmed | game | Read by `Road_SplitAtFlag` and `Road_LinkHalf`; in `Flag_TakeDown` the same two blocks hold the two roads it joins. |
| `0x463ef9` | `Carrier_DismissWaiting` | Sends the carriers that wait on a node (states `0x42`, `0x43`, `0x45`) home as state `0x44`. | confirmed | game | Called by `0x463204` and `0x463a40`. |
| `0x464008` | `Carrier_TakeWaiting` | A piece of the flag pass that finds a carrier waiting on a node and gives it state `0x45`. | inferred | game | Called by `0x463a40`. |
| `0x444b29` | `Road_WalkEnds` | Finds the two directions of a node's road and runs `0x444c61` on each: a walk of the road to its ends, which the cursor update calls for a road under the cursor when a start-up option is set. It fails where the node has one road direction, or where the lowest or the highest one leads to no flag. | inferred | game | Called by `Road_UpdateCursor` and `Road_TakeDown`. |
| `0x427c09` | `Render_DrawRoadsAndBorders` | Walks the view's window of nodes from west to east, 16 pixels a step, one pass a step in the order `0x427d16`, `0x427e3a`, `0x427d3e`, `0x427f1f`, until the window's columns run out; the passes draw the roads and, where no road lies and the owners differ, the border posts. See [Roads](roads.md#how-a-border-is-drawn). | confirmed | game | Called at `0x427133`. |
| `0x428008` | `Render_DrawRoadEast` | Draws the strip of the road that leaves a node east: the mask 234 plus the height difference, the road texture from the slope and the terrain. | confirmed | game | Called by `0x427d3e` (also reached from `0x427d16`). |
| `0x428105` | `Render_DrawRoadSouthEast` | The same for the road leaving south-east: the mask 243 plus the height difference. | confirmed | game | Called by `0x427e3a` and `0x427f1f`. |
| `0x4281cc` | `Render_DrawRoadSouth` | The same for the road leaving south: the mask 252 plus the height difference. | confirmed | game | Called by `0x427e3a` and `0x427f1f`. |
| `0x427d16` | — | The east pass of the odd rows of the window, from row 1 down in steps of two rows, at the column 16 pixels west of the even rows' nodes: the same loop as `0x427d3e`, with the road strip or the border post of each east edge. | confirmed | game | Called by `Render_DrawRoadsAndBorders`. |
| `0x427d3e` | — | The east pass of the even rows of one column of the window, from row 2 down in steps of two rows: per node, `Render_DrawRoadEast` where the east road bit is set, else `Render_DrawBorderEast` where the owner bits of the node and its east neighbor differ. | confirmed | game | Called by `Render_DrawRoadsAndBorders`. |
| `0x427e3a` | — | A zigzag pass down one column: per step the south-east and the south edge in turn, starting with south-east, each with its road strip where the road bit is set, else its border post where the owner bits differ. | confirmed | game | Called by `Render_DrawRoadsAndBorders`. |
| `0x427f1f` | — | The same zigzag pass, starting with south. | confirmed | game | Called by `Render_DrawRoadsAndBorders`. |
| `0x428389` | `Render_DrawBorderEast` | Draws the border post on the east edge of a node: the image 610 to 612 by the border's slope sum, raised by 3 or 6 by the ground, or 619 in water, placed at the edge's mean height. | confirmed | game | Called by `0x427d3e` (also reached from `0x427d16`). See [Roads](roads.md#how-a-border-is-drawn). |
| `0x42846d` | `Render_DrawBorderSouthEast` | The same for the south-east edge. | confirmed | game | Called by `0x427e3a` and `0x427f1f`. |
| `0x428528` | `Render_DrawBorderSouth` | The same for the south edge. | confirmed | game | Called by `0x427e3a` and `0x427f1f`. |
| `0x444d24` | — | A step of the road walk: moves to the next node and returns 0 at an object code 1, else finds the road bits (`& 0x3f`) to go on. | inferred | game | Called by `0x444c74`; calls `0x444c61`. |
| `0x462acd` | `Road_CarrierCapacities` | Data: 8 bytes, the number of carriers a road of each length class (`0x4454e7`) holds at most. | confirmed | game | Read at `0x46252a` (`Flag_TakeDown`), `0x465189` (`Flag_VisitRoads`), `0x466928`; ported as `RoadCapacities`. |

Sites:

- `0x427dc7`, `0x427eb3`, `0x427f98`: calls of `Render_DrawRoadEast`, `Render_DrawRoadSouthEast`, and `Render_DrawRoadSouth` (in `0x427d3e`, `0x427e3a`, and `0x427f1f`); each zigzag pass also calls the other of the two diagonal routines.
- `0x44426c`, `0x444491`: the calls of `Flag_Place` in `Road_ClickStep` (a click on a road node, a click on an empty node, each with bit 3 of the view's flag byte set); `0x444261`: the call of `Road_WalkEnds` before the first, which refuses the placement where the node's road leads to no flag (the road being drawn).
- `0x444079`, `0x44439b`, `0x444544`, `0x4445b6`, `0x444608`, `0x444657`, `0x4446cb`, `0x4446f6`, `0x444716`, `0x444743`: the sound requests (`Sound_Request`); `0x4445a8`: the call of `View_PlaceCursorList` (in `Road_ClickStep`).
- `0x46358c`: the walk reaches the flag at the road's end and turns the direction round (direction minus 3, modulo 6) for the flag's side; code after the computed jump at `0x463308` that Ghidra left outside the function (in `Road_TakeDownWalk`).

### Save and load

The save game format is in "Save format".

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x450609` | `Save_ConfirmSlot` | Panel action 80: saves the game to the selected slot, or in load mode jumps to `Load_LoadSlot`. Entry inferred. | confirmed | game | Slot `0x44690c` of the table at `0x44668c`. |
| `0x45f755` | `Save_WriteArchiveIndex` | Creates `ARCHIV.DS` in the `[SP]` folder and writes the archive index into it. | confirmed | game | String `[SP]/ARCHIV.DS`. |
| `0x45fa13` | `Save_WriteGame` | Builds record 1 in the save buffer and writes it. | confirmed | game | Save fields at `0x45fbf8` and `0x45fc29`. |
| `0x4600a8` | `Save_WriteMap` | Writes record 2, the map. | inferred | game | Called from `Save_ConfirmSlot` at `0x4507b4`. |
| `0x46010d` | `Save_WriteTable16` | Writes record 3, `Table16`. | confirmed | game | Called at `0x4507bb`. |
| `0x4601f4` | `Save_WriteTable70` | Writes record 4, `Table70`. | confirmed | game | Called at `0x4507c2`. |
| `0x4602db` | `Save_WriteTable18` | Writes record 5, `Table18`. | confirmed | game | Called at `0x4507c9`. |
| `0x4603c2` | `Save_WriteTable120` | Writes record 6, `Table120`. | confirmed | game | Called at `0x4507d0`. |
| `0x46049a` | `Save_WriteRecord` | Writes the save buffer to the open file; the EDI block gives the length. | confirmed | game | Calls `File_Write`. |
| `0x45f7ab` | `Load_LoadSlot` | Opens the save game file of the selected slot, reads the six records, and marks the game as loaded. Entry inferred. | confirmed | game | Jump at `0x450631`. |
| `0x4604ed` | `Load_ReadGame` | Reads record 1 and copies its fields back into the game state. | confirmed | game | Load fields at `0x4606bc` and `0x4606ee`. |
| `0x460bba` | `Load_ReadMap` | Reads record 2. | inferred | game | Called by `Load_LoadSlot`. |
| `0x460c28` | `Load_ReadTable16` | Clears the bitmap of `Table16`, reads record 3, and turns its offsets back into pointers. | confirmed | game | Called by `Load_LoadSlot`. |
| `0x460d5a` | `Load_ReadTable70` | The same for record 4. | confirmed | game | Called by `Load_LoadSlot`. |
| `0x460e8c` | `Load_ReadTable18` | The same for record 5. | confirmed | game | Called by `Load_LoadSlot`. |
| `0x460fbe` | `Load_ReadTable120` | The same for record 6. | confirmed | game | Called by `Load_LoadSlot`. |
| `0x4610e3` | `Load_ReadRecord` | Reads from the open file into the save buffer. | inferred | game | Calls `File_Read`. |
| `0x4614c3` | `Table_ToOffsets16` | Turns the link in each `Table16` item into an offset. | confirmed | game | Called by `Save_WriteTable16`. |
| `0x461548` | `Table_ToPointers16` | Turns the offsets in `Table16` items back into pointers. | confirmed | game | Called by `Save_WriteTable16`, `Load_ReadTable16`. |
| `0x461157` | `Table_ToOffsets70` | Turns the six links in each `Table70` item into offsets. | confirmed | game | Called by `Save_WriteTable70`. |
| `0x461231` | `Table_ToPointers70` | The reverse of `Table_ToOffsets70`. | confirmed | game | Called by `Save_WriteTable70`, `Load_ReadTable70`. |
| `0x46130b` | `Table_ToOffsets18` | Turns the link in each `Table18` item into an offset. | confirmed | game | Called by `Save_WriteTable18`. |
| `0x4613e7` | `Table_ToPointers18` | The reverse of `Table_ToOffsets18`. | confirmed | game | Called by `Save_WriteTable18`, `Load_ReadTable18`. |
| `0x461136` | `Mem_CopyBytes` | Copies a count of bytes between two pointers in the EDI block. | confirmed | game | Called by every save and load routine. |
| `0x407750` | `File_Create` | Opens a file for writing. | inferred | platform | Imports `CreateFileW`; called by the save code. |
| `0x4076d0` | `File_Open` | Opens a file for reading. | inferred | platform | Imports `CreateFileW`; called by `Load_LoadSlot`. |
| `0x407800` | `File_Write` | Writes to the open file. | confirmed | platform | Imports `WriteFile`. |
| `0x407870` | `File_Read` | Reads from the open file. | confirmed | platform | Imports `ReadFile`. |
| `0x4077e0` | `File_Close` | Closes the open file. | confirmed | platform | Imports `CloseHandle`. |

Sites:

- `0x45fbf8`: save writes the game clock. `0x45fc29`: save writes the generator state.
- `0x4606bc`: load reads the game clock. `0x4606ee`: load reads the generator state.
- `0x45074c`: `Save_ConfirmSlot` calls `Save_WriteArchiveIndex`. `0x450769`: it builds the save file
  name. `0x45078d`: it calls `File_Create`. `0x4507ad` to `0x4507d0`: it calls the six save routines in
  order.
- `0x450631`: in load mode, `Save_ConfirmSlot` jumps to `Load_LoadSlot`.

### Files and configuration

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x401090` | — | References the `[SP]` folder prefix. | unknown | platform | String `[SP]`. |

| Address | Name | Role | Status | Layer |
| --- | --- | --- | --- | --- |
| `0x67d614` | `Loca_FileTable` | Table of the language files in `loca/`: an archive and a text file for each of English, German, and French. | inferred | platform |

Sites:

- `0x4015ac`: references the string `game.ini`.
- `0x40fc40`: references the registry key `Control Panel\Mouse`.

### Text files

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x412570` | `Text_LoadLanguage` | Reads the language's text file through `Text_ReadFile`, looks up 224 fixed keys with `Text_Lookup`, and appends a byte of value 255 after each found text. | confirmed | platform | Called by `Platform_RunGame`; strings such as `MENUTEXT1`. |
| `0x410e30` | `Text_ReadFile` | Puts the application-folder prefix before the file name and calls `Text_ParseFile`; answers whether the file opened. | confirmed | platform | String `[AP]/`; called by `Text_LoadLanguage`. |
| `0x410f40` | `Text_ParseFile` | Reads a file line by line and stores each `KEY="VALUE"` line in the key map; skips the other lines. | confirmed | platform | Callers `Text_ReadFile` and `0x416d70`; imports `_wfopen_s`, `fgetc`, `strchr`. |
| `0x4111a0` | `Text_Lookup` | Finds a value text by key in the key map; answers none when the key is absent. | confirmed | platform | Called by `Text_LoadLanguage` and `Platform_RunGame` (key `LANGUAGE`). |

Note: [Text files](text-files.md).

### Game code band

Note: [Game code](game-code.md).

| Address | Name | Role | Status | Layer | Anchor |
| --- | --- | --- | --- | --- | --- |
| `0x47b19c` | `Gfx_BlitTextured` | Draws a mask to the surface, clipped, copying each covered pixel from a raw-image texture that repeats down only (it never wraps within a row), with no blending. | confirmed | game | Called at `0x405b67`, in `Gfx_FillTextured`. Lies inside the band and takes its arguments in registers, not in the EDI block, like `Gfx_BlitSpriteOverColor8`. See [Graphics images](graphics-images.md). |
| `0x47b4f9` | `Gfx_BlitSpriteOverColor8` | Draws a transparent sprite stream, clipped, writing a pixel only where the surface pixel has the palette index 8. Last routine of the game code band. | confirmed | game | Called by `Gfx_SpriteOverColor8`; band comparison; takes its arguments in registers, not in the EDI block, like `Gfx_BlitTextured`. See [Graphics images](graphics-images.md). |

## Structures and data

### Game state block

Offsets into the game state block. Fields of a topic's own scratch area (for example `MapGen_` fields
from `+0x21e` to `+0x237`) are in the dump, not here.

| Offset | Name | Size | Role | Status |
| --- | --- | --- | --- | --- |
| `+0x0` to `+0x20`, `+0x60` | `Map_NeighborSteps` | 4 each (`+0x60`: 2) | The position wrap mask and the steps to the six neighbors and one column left. | confirmed |
| `+0x24` | `Map_Tiles` | 4 | Pointer to the map. | confirmed |
| `+0x28` | `Map_RowStride` | 4 | Bytes per map row: width × 8. | confirmed |
| `+0x2c` | `Map_TileCount` | 4 | Width × height. | confirmed |
| `+0x30` to `+0x42` except `+0x36` | `Map_Shape` | 2 or 4 each | Width bit length, width and height masks, column and row masks, half width and half height. | confirmed |
| `+0x36` | `Map_ResourceLayerOffset` | 4 | Offset from a tile to its byte in the resource layer: width × 4. | confirmed |
| `+0x44`, `+0x46` | `MapGen_WaterLevel`, `MapGen_LakeRadius` | 2 each | 20 and 14. | confirmed |
| `+0x4c` | `Map_Resource1Total` | 4 | Sum of the amounts of resource type 1. | confirmed |
| `+0x5a` | `Game_MoraleShare` | 2 | The share each player's gold is scaled by in the morale (`0x2800` for each player in the game), set once by `0x421cdc`; `Player_FormMorale` reads it. | confirmed |
| `+0x5e` | `Game_Winner` | 2 | The number of the player who won, or -1 ([Statistics and the winner](statistics.md#the-winner)). | confirmed |
| `+0x64`, `+0x68`, `+0x6c`, `+0x70` | `Player_Blocks` | 4 each | Pointers to the four player blocks of 8628 bytes. The save copies each from 128 bytes before the pointer. | confirmed |
| `+0x74` | `Save_Buffer` | 4 | Pointer to the save buffer. | confirmed |
| `+0x78`, `+0x7c` | `View_Records` | 4 each | Pointers to the two view records, one per player screen; bit 0 of byte 0 marks a view inactive. | confirmed |
| `+0x80` | `Map_SpiralTable` | 4 | Pointer to the position offsets around a center, ordered in rings of 1, 6, 12, and on. | confirmed |
| `+0x8c` | `Minimap_Buffer` | 4 | One byte per tile. | inferred |
| `+0x98`, `+0x9c`, `+0xa0`, `+0xf0` | `Table70_Base`, `Table18_Base`, `Table16_Base`, `Table120_Base` | 4 each | Pointers to the item tables. | confirmed |
| `+0xa4`, `+0xa8`, `+0xac`, `+0xf4` | `Table70_Bitmap`, `Table18_Bitmap`, `Table16_Bitmap`, `Table120_Bitmap` | 4 each | Pointers to their slot bitmaps. | confirmed |
| `+0xd8` | `Archive_Index` | 4 | Pointer to the 160-byte archive index: 16 bytes per slot. | confirmed |
| `+0xe8` | `Sound_Table` | 4 | Pointer to the sound variant table. | inferred |
| `+0xec` | `Mission_Table` | 4 | Pointer to `Mission_Records` (`0x674b2c`), set by `0x41dbea`; `Game_SetStartParams` reads a mission's record through it. | confirmed |
| `+0x12c` to `+0x137` | `Sound_Channels` | 12 | Four channel timers and the four playing codes. | inferred |
| `+0x17e`, `+0x182` | `Game_NoticeCountdowns` | 4 each | Set to 180000 and 360000 at each start; when one goes negative, a message is posted. | confirmed |
| `+0x186` | `Game_Countdown` | 2 | Set to 6000 at each start and counted down by the elapsed units. | confirmed |
| `+0x188` | `MapGen_Progress` | 2 | Progress bar counter. | confirmed |
| `+0x1c2`, `+0x1c4` | `Map_Width`, `Map_Height` | 2 each | Map columns and rows: 32 each at the map size 1. Each further size doubles one of them, the columns and the rows in turn. | confirmed |
| `+0x1c8` | `Game_Flags` | 1 | Bit 3: a game runs. Bit 4: start screens. Bit 5: set when the map is ready, at game end, and after a load. Bit 2: archive in save mode (inferred). Bit 6: a game was loaded. | confirmed for bits 3 and 4 |
| `+0x1c9` | `Game_Request` | 1 | Request bits that `Main_Loop` reads and clears: 0 quit, 1 new game, 2 back to the start screens, 3 resume a loaded game. | confirmed |
| `+0x1d6` to `+0x1ed` | `Game_StartParams` | 24 | Per-player start parameters. Byte 0 of a player's (`+0x1d6 + 4 × player`) is its start byte: `0x42055e` marks the player in the game where it is not 0, and `0x421cdc` and `0x42195c` count those players. `Game_SetStartParams` fills them from a mission's record; training mission 6's gives player 1 a start byte of 0, so its second party is not in the game. | confirmed |
| `+0x1ee`, `+0x1f0`, `+0x1f2` | `Map_Seed` | 2 each | The map seed, with the masks applied. | confirmed |
| `+0x1f7` | `Timer_WaitFlag` | 1 | `Main_Loop` waits until it is 0; `Timer_Handler` clears it. | confirmed |
| `+0x1f8` | `Save_Slot` | 2 | The selected save slot; negative when none is selected. | confirmed |
| `+0x1fa` | `Clock_SavedStep` | 4 | The clock step that pause saved. | confirmed |
| `+0x1fe` | `Clock_Step` | 4 | The clock step: 2.0 or 0. | confirmed |
| `+0x202` | `Clock_Game` | 4 | The game clock: fixed point, 16 fraction bits. | confirmed |
| `+0x206` | `Clock_PrevUnits` | 2 | Whole units of the game clock at the previous pass; `Main_ComputeElapsed` sets it to those of the current pass, which later readers in the pass see. | confirmed |
| `+0x208` | `Timer_CallCount` | 2 | Counts the timer calls. | confirmed |
| `+0x20a` | `Frame_LastCallCount` | 2 | `Timer_CallCount` at the previous frame. | confirmed |
| `+0x20e`, `+0x210` | `Stats_SharesMark`, `Stats_GoodsMark` | 2 each | The clock marks of the last share check (1500 units) and the last goods turn (6000 units). | confirmed |
| `+0x212`, `+0x214`, `+0x216` | `Rng_State` | 2 each | The random generator's three state words. | confirmed |
| `+0x21c` | `MapGen_PatchCount` | 2 | Base count of patches, clusters, and deposits. | confirmed |
| `+0x240` | `Archive_Result` | 2 | Result code of the last save or load. | confirmed |
| `+0x258` to `+0x266` | `Table70_Count` (`+0x25e`), `Table18_Count` (`+0x260`), `Table16_Count` (`+0x262`), `Table120_Count` (`+0x266`), and slot limits | 2 each | Slots in use and slot limits of the item tables. The limits lie at `+0x258` (`Table70`, 16391), `+0x25a` (`Table18`), `+0x25c` (`Table16`), and `+0x264` (`Table120`): [Item tables](item-tables.md#the-slot-limits). | confirmed |
| `+0x26c`, `+0x286` | `Sim_Phase`, `Sim_PhaseCount` | 2 each | The phase counter and its wrap value: 33, or 49 when a player's start parameter is from 1 to 11 (`0x42055e`). `Sim_StepPhase` and `0x4293f6` advance the counter, by 1 or more in a pass ([Timing](timing.md#rules-that-count-passes)). | confirmed |
| `+0x284` | `Clock_Elapsed` | 2 | Elapsed whole units of this pass. | confirmed |
| `+0x288` | `Clock_ElapsedTotal` | 2 | Running total of the elapsed units. | confirmed |
| `+0x28a` | — | 2 | The copy of `Clock_ElapsedTotal`: `0x42a74a` copies the total into it (`0x42a757`) before it resets the total; `Game_ResetCounters` zeroes it (`0x425a08`). `0x42a7ac`, which `0x42a74a` then calls for each player block, reads it at `0x42a7d8` and `0x42a872`. | confirmed |
| `+0x30c` | `Memory_SizeClass` | 1 | Low 4 bits: the size class of the game buffer; it caps the free-game map size. 8 in the History Edition ([Map form](map-form.md#map-sizes)). | confirmed |
| `+0x320` to `+0x32e` | `Stats_RingIndex` | 2 each | The indices of the four share rings (`+0x320` to `+0x326`), the counters of the last three (`+0x328` to `+0x32c`), and the index of the goods rings (`+0x32e`). | confirmed |
| `+0x352` | `Game_Mode` | 2 | 0 and 1 take a start record, 2 is the free game (default). The meanings of 0, 1, 3, and 4 are inferred. | confirmed for the values |
| `+0x356`, `+0x358` | `Mission_Number`, `Mission_Highest` | 2 each | The current and the highest reached mission. | inferred |
| `+0x362` | `FreeGame_SizeClass` | 2 | Free-game map size value, 1 to 8: at most 3 at start-up, then changed by the size buttons `0x4696a1` and `0x4696cb` ([Map form](map-form.md#map-sizes)). | confirmed |
| `+0x364`, `+0x366`, `+0x368` | `FreeGame_Seed` | 2 each | The free-game seed. | confirmed |
| `+0x36a` to `+0x37d` | `FreeGame_PlayerSettings` | 20 | The free-game player settings: a byte for each of the seats 0 to 3 of the characters (`+0x36a`, 0 is an empty seat), the intelligences (`+0x36e`), the start stock levels (`+0x372`), and the settler rates (`+0x376`). Then follow the persons' stock levels (`+0x37a`) and rates (`+0x37c`) of the players 0 and 1 ([Map start](map-start.md#the-opponents-from-the-seed)). | confirmed |
| `+0x37e` | `Game_ModeFlags` | 1 | Bit 1: the opponents come from the world number (set by `FreeGame_RandomizeOpponents`; the meaning is inferred). Bit 2: second view active (inferred). Bit 5: the panel shows player icons. Bit 6: the second view works on player 1. | confirmed for bits 5 and 6 |
| `+0x380`, `+0x381` | `Stats_Marks`, `Game_ResultToTell` | 1 each | The players above three quarters of the land (bits 0 to 3) and of the strength (bits 4 to 7) at the last share check. The second byte is the sign that a declared winner is to be told. | confirmed |

### Player blocks

`Player_Blocks` points to four blocks of 8628 bytes, one per player. The word at `+0` is the player's number and the four bytes at `-4` are the military occupation settings (the mission 6 branch of `0x41eeeb` writes `0x40404040` for player 0 and `0x44444444` for the mission's second party; the player setup `0x42055e` writes the start values of every other game). Known fields: byte `+2` (bit 0 the castle bit, set by `Castle_Place` and, without a castle, by the mission start for its second party; bit 6
in the game and bit 7 (with bit 6, a computer player), both set by the player setup `0x42055e`; the computer opponent's words are the character words at `+0x18e` to `+0x198`, the threshold at `+0x1ae`, and the executor state at `+0x1b4` ([Computer player](computer-player.md)); bit 3 set by `Msg_Post`), the message slots at `+0x1df4`, and
the timed messages at `+0x1f34`. The bytes `-0x54` to `-0x3b` (good g at `-0x55 + g`) hold the transport priorities that
`Player_SetTransportPriorities` writes; the carrier's exchange (`0x43b054`, in `Settler_WalkRoad`) and the direction step of
`Table70_Pass` (`0x46501a`) read them by the good's low 5 bits ([Goods](goods.md#transport-priorities)). The words at `-0x3a`
and `-0x36`, which those reads reach for the goods 27 and 31, are counters that `Castle_CreateSettlers` adds to (inferred:
counts of settlers). The 27 words from `-0x3a` to `-6` are the counts that `Player_UpdateSettlerCap` sums (inferred: the
player's settlers by kind; a new settler counts in `-0x10`, a knight in `-0xe`). Byte 3 bit 2 lets
`Settler_CreateInStorage` make settlers. The settler timer and the knights owed are at `+0x10c` to `+0x126`, the owned
nodes at `+0x112`, the knights' strength at `+0x11a` (2 to the power of the level for each knight) and their counts by level at `-0xe` to `-6` ([Gold and morale](military-gold.md#the-knights-counts-and-their-weight), [New settlers](new-settlers.md)). The 14 request words at `+0x140` to `+0x15a` and the nine tool weights at `-0x80` to `-0x70` are the player's distribution settings ([Distribution settings](distribution.md)). The bytes `-0x6e` to `-0x55` count the goods made since the last goods turn,
the share rings start at `+0xac4`, and the goods rings at `+0x11c4` ([Statistics and the winner](statistics.md)).

### View records

`View_Records` points to two records, one per player screen. Each holds the screen surface, the panel
state (requested and current page at `+0x1b8` and `+0x1ba`, window at `+0x70`, panel type at `+0x72`),
and a four-slot sound request list at `+0x16`.

Byte 0 of a view record holds these bits ([Build sites](build-sites.md#the-build-site-overlay)):

- Bit 0: the view draws no overlay and no base redraw (`Render_DrawViewLayers`, `Render_RedrawViewBase` return at once). Inferred: the view is off.
- Bit 6: the build-site overlay is on. `View_Setup` starts it off. `View_RunButtonAction` toggles it with sound 8 on the second-button gesture over a road, flag, or building button. `View_HandleClick` holds the same toggle on a path not traced. Opening a panel clears it (`View_HandleClick`, `View_RunButtonAction`, `Castle_PlaceFromClick`).
- Bit 7: the build-marker buffer is valid. `BuildHelp_DrawMarkers` sets it, and `Render_RedrawViewBase` and `Flag_PlaceFromButton` clear it.

Bit 2 of byte 1 asks for the road cursor to be updated: `0x440b01` clears it and runs `Road_UpdateCursor` and `View_PlaceCursorList`. The list at `+0xa4` is the road cursor: seven entries of a sprite word, a column, and a row ([Roads](roads.md#the-road-markers)).

The pointer at `+0xda` names the build-marker buffer: one byte per node of the view's window, the marker that `BuildHelp_DrawRowMarkers` stored. The pointer at `+0x82` names the view's player block.

### Item tables

The game state holds four tables of fixed-size items. `0x41dbea` lays them out in the game buffer.
Each table has a slot bitmap with one bit per slot, a count of slots in use, and a capacity. Each phase from 0 to 31 processes one slice of a table
([Item tables](item-tables.md#how-a-pass-walks-a-table)). What the items are is not confirmed, so
the names state only the item size.

| Table | Item size | Base | Bitmap | Count | Save record |
| --- | --- | --- | --- | --- | --- |
| `Table16` | 16 | `+0xa0` | `+0xac` | `+0x262` | 3 |
| `Table70` | 70 | `+0x98` | `+0xa4` | `+0x25e` | 4 |
| `Table18` | 18 | `+0x9c` | `+0xa8` | `+0x260` | 5 |
| `Table120` | 120 | `+0xf0` | `+0xf4` | `+0x266` | 6 |

Items link to other items by pointer: a `Table16` item to a `Table70` item, a `Table70` item to six
`Table70` items and one `Table70` or `Table18` item, and a `Table18` item to a `Table120` or `Table70`
item.

### Map tiles

The map has 8 bytes per tile. A row holds width × 4 bytes of tile records, then width × 4 bytes in which
every fourth byte is the tile's byte of the resource layer. A tile record has 4 bytes: flags, height,
terrain (one 4-bit code for each of the tile's two triangles), and object. A resource byte holds the
type in its top 3 bits and the amount in its low 5 bits.

### Save format

**Status:** confirmed by the save and load routines, except where marked.

A save game is the file `SAVEn.DS` in the `[SP]` folder, where `n` is the digit of `Save_Slot`. The save
code takes the name from the string `[SP]/SAVE-.DS` at `0x674886` and puts the digit in place of the `-`.
The file holds six records, written and read in a fixed order without a length prefix. Each record's size
follows from fields of record 1.

| Record | Writer | Content | Size in bytes |
| --- | --- | --- | --- |
| 1 | `Save_WriteGame` | Header and the four player blocks. | 34762 |
| 2 | `Save_WriteMap` | The map. | `Map_TileCount` × 8 |
| 3 | `Save_WriteTable16` | Bitmap, then `Table16` items. | 0 if n = 0, else 4 × ceil(n / 32) + 16 × n, n = `Table16_Count` |
| 4 | `Save_WriteTable70` | Bitmap, then `Table70` items. | The same with 70 and `Table70_Count` |
| 5 | `Save_WriteTable18` | Bitmap, then `Table18` items. | The same with 18 and `Table18_Count` |
| 6 | `Save_WriteTable120` | Bitmap, then `Table120` items. | The same with 120 and `Table120_Count` |

The count is the length of the slot range in use, not the number of live items. Links between items are
saved as offsets.

Record 1:

| Save offset | Size | Content |
| --- | --- | --- |
| `0x0` | 250 | Header: single fields copied from the game state block. |
| `0xfa` | 8628 | Player block 1. |
| `0x22ae` | 8628 | Player block 2. |
| `0x4462` | 8628 | Player block 3. |
| `0x6616` | 8628 | Player block 4. |

Header fields with a known role:

| Save offset | Size | State offset | Name |
| --- | --- | --- | --- |
| `0x0` to `0x1e`, `0xce` | 4 each (`0x10`: 2) | `+0x0` to `+0x20`, `+0x10`, `+0x60` | `Map_NeighborSteps` |
| `0x22`, `0x26` | 4 each | `+0x28`, `+0x2c` | `Map_RowStride`, `Map_TileCount` |
| `0x2a` to `0x3c` | 2 or 4 each | `+0x30` to `+0x42` | `Map_Shape`, `Map_ResourceLayerOffset` |
| `0x3e`, `0x40` | 2 each | `+0x1c2`, `+0x1c4` | `Map_Width`, `Map_Height` |
| `0x4c` | 4 | `+0x202` | `Clock_Game` |
| `0x54`, `0x56`, `0x58` | 2 each | `+0x212`, `+0x214`, `+0x216` | `Rng_State` |
| `0x5a`, `0x5c`, `0x5e`, `0xae` | 2 each | `+0x25e`, `+0x260`, `+0x262`, `+0x266` | The table counts |
| `0x78` | 2 | `+0x21c` | `MapGen_PatchCount` |

The other header fields copy single fields of the game state block. Their roles are unknown.

## By address

Built from the topic tables by `tools/GhidraDump/program_index.py`; do not edit by hand.
`ApplyIndexNames.java` reads this table.

<!-- by-address:start -->
| Address | Name | Status | Topic |
| --- | --- | --- | --- |
| `0x401090` | — | unknown | Files and configuration |
| `0x405590` | `Gfx_BlitSprite` | confirmed | Graphics images |
| `0x405730` | `Gfx_BlitRaw` | confirmed | Graphics images |
| `0x405880` | `Gfx_BlitSpriteOneColor` | confirmed | Graphics images |
| `0x405b40` | `Gfx_FillTextured` | confirmed | Graphics images |
| `0x405b80` | `Gfx_BlitShadow` | confirmed | Graphics images |
| `0x405d00` | `Gfx_SpriteOverColor8` | confirmed | Graphics images |
| `0x405d70` | `Archive_ReadFile` | confirmed | Graphics archives |
| `0x405e00` | `Archive_Load` | confirmed | Graphics archives |
| `0x405f60` | `Archive_Free` | confirmed | Graphics archives |
| `0x405fe0` | `Speed_SetFactor` | confirmed | Timing |
| `0x4060b0` | `Gfx_DrawSprite` | confirmed | Views, panels, and drawing |
| `0x406120` | `Gfx_DrawTexturedFill` | confirmed | Graphics images |
| `0x4061a0` | `Gfx_DrawShadow` | confirmed | Graphics images |
| `0x4062e0` | `Gfx_DrawSpriteTransparent` | confirmed | Graphics images |
| `0x406350` | `Gfx_DrawSpriteGrowing` | inferred | Graphics images |
| `0x406420` | `Gfx_DrawSpriteOverColor8` | confirmed | Graphics images |
| `0x406490` | `Gfx_DrawSpriteOneColor` | confirmed | Graphics images |
| `0x406500` | `Gfx_CopyRect` | confirmed | Views, panels, and drawing |
| `0x406590` | `Gfx_DrawSpriteNoOffset` | confirmed | Graphics images |
| `0x406610` | `Gfx_DrawSettler` | confirmed | Graphics images |
| `0x406880` | `Frame_Present` | inferred | Main loop |
| `0x406980` | `Key_ReadCode` | confirmed | Input |
| `0x4069f0` | `Input_ReadPointerA` | confirmed | Input |
| `0x406a30` | `Input_ReadPointerB` | confirmed | Input |
| `0x406b20` | `Input_ReadButtons` | confirmed | Input |
| `0x406c60` | `Frame_Handshake` | confirmed | Main loop |
| `0x406c90` | `Timer_ThreadMain` | confirmed | Timing |
| `0x406fa0` | `Music_SetVolumeFromEdi` | inferred | Music |
| `0x406fb0` | `Sound_LoadFile` | confirmed | Sound |
| `0x407130` | `Sound_Start` | inferred | Sound |
| `0x4071c0` | `Palette_Load` | confirmed | Graphics images |
| `0x407250` | `Palette_LoadGameFlagged` | confirmed | Graphics images |
| `0x407290` | `Archive_FillAliases` | confirmed | Graphics archives |
| `0x4073d0` | `Archive_FindEntry` | confirmed | Graphics archives |
| `0x407400` | `Palette_LoadGame` | confirmed | Graphics images |
| `0x407410` | `Palette_LoadTitle` | confirmed | Graphics images |
| `0x407480` | `Platform_RunGame` | confirmed | Program start and game flow |
| `0x4076d0` | `File_Open` | inferred | Save and load |
| `0x407750` | `File_Create` | inferred | Save and load |
| `0x4077e0` | `File_Close` | confirmed | Save and load |
| `0x407800` | `File_Write` | confirmed | Save and load |
| `0x407870` | `File_Read` | confirmed | Save and load |
| `0x4080e0` | `Palette_Present` | inferred | Main loop |
| `0x40b8c0` | `Sound_CreateBuffer` | confirmed | Sound |
| `0x410e30` | `Text_ReadFile` | confirmed | Text files |
| `0x410f40` | `Text_ParseFile` | confirmed | Text files |
| `0x4111a0` | `Text_Lookup` | confirmed | Text files |
| `0x412570` | `Text_LoadLanguage` | confirmed | Text files |
| `0x415130` | `Music_LoadFile` | confirmed | Music |
| `0x415390` | `Music_Stop` | inferred | Music |
| `0x415480` | `Music_SetVolume` | inferred | Music |
| `0x415940` | `Music_ReadVarLen` | confirmed | Music |
| `0x417bb0` | `Platform_GameThreadMain` | confirmed | Program start and game flow |
| `0x417c50` | `Platform_StartGameThread` | confirmed | Program start and game flow |
| `0x419a60` | `Music_ApplyOption` | confirmed | Music |
| `0x41da10` | `Game_Entry` | confirmed | Program start and game flow |
| `0x41dbea` | — | unknown | Program start and game flow |
| `0x41e615` | `Building_Weights` | confirmed | Simulation |
| `0x41e640` | `Map_ObjectClassTable` | confirmed | Castle and build sites |
| `0x41e6c0` | `Game_InitOnce` | confirmed | Program start and game flow |
| `0x41e706` | `Game_Restart` | confirmed | Program start and game flow |
| `0x41e710` | `Game_StartClock` | confirmed | Timing |
| `0x41e8e0` | `RuleData_Load` | confirmed | Graphics archives |
| `0x41e958` | `StartScreen_PlayLogo` | inferred | Program start and game flow |
| `0x41ea82` | `StartScreen_LogoStep1` | confirmed | Program start and game flow |
| `0x41edea` | `StartScreen_LogoStepLast` | confirmed | Program start and game flow |
| `0x41edf0` | `StartScreen_DrawList` | confirmed | Program start and game flow |
| `0x41ee3b` | `FreeGame_NewSeed` | confirmed | Random generator and map start |
| `0x41ee84` | `Game_Start` | confirmed | Program start and game flow |
| `0x41eeeb` | `Game_PlacePlayers` | confirmed | Program start and game flow |
| `0x41f1f4` | `Castle_PlaceAtStart` | confirmed | Castle and build sites |
| `0x41f2d2` | `Mission_PlaceMilitary` | confirmed | Castle and build sites |
| `0x41f4d7` | `Game_ResumeLoaded` | inferred | Program start and game flow |
| `0x41f6a5` | `Map_BuildNeighborOffsets` | confirmed | Castle and build sites |
| `0x41f86b` | `View_Setup` | confirmed | Views, panels, and drawing |
| `0x42055e` | — | unknown | Program start and game flow |
| `0x420ba0` | `Ai_SetCharacter` | confirmed | Simulation |
| `0x420c41` | `Ai_CharacterTables` | confirmed | Simulation |
| `0x420cc5` | `View_DrawFrameList` | confirmed | Views, panels, and drawing |
| `0x420d9f` | `View_FramePieceLists` | confirmed | Views, panels, and drawing |
| `0x421021` | `View_DrawFrameBorders` | confirmed | Views, panels, and drawing |
| `0x4213ef` | `View_DrawPanelFrames` | confirmed | Views, panels, and drawing |
| `0x421530` | `MapGen_InitParams` | inferred | Map generation |
| `0x4216e9` | `MapGen_Generate` | confirmed | Map generation |
| `0x421841` | `MapGen_CountResource1` | confirmed | Map generation |
| `0x4218ca` | `MapGen_ResetProgress` | confirmed | Map generation |
| `0x4218d8` | `MapGen_StepProgress` | inferred | Map generation |
| `0x42195c` | `Map_SetGeometry` | confirmed | Map generation |
| `0x421cdc` | `Game_SetMoraleShare` | confirmed | Map generation |
| `0x421d28` | `Map_ScanWindowTable` | confirmed | Map generation |
| `0x421d3a` | `MapGen_ClearMap` | confirmed | Map generation |
| `0x421d71` | `MapGen_SeedHeights` | confirmed | Map generation |
| `0x421e75` | `MapGen_SubdivideHeights` | confirmed | Map generation |
| `0x4220ec` | `MapGen_DisplaceMidpoint` | confirmed | Map generation |
| `0x42215a` | `MapGen_LimitSlopes` | confirmed | Map generation |
| `0x42223b` | `MapGen_LimitSlopeStepA` | confirmed | Map generation |
| `0x4222ad` | `MapGen_LimitSlopeStepB` | confirmed | Map generation |
| `0x42231f` | `MapGen_LowerToWaterLevel` | confirmed | Map generation |
| `0x42237d` | `MapGen_ScaleHeights` | confirmed | Map generation |
| `0x4223de` | `MapGen_KeepMainLand` | confirmed | Map generation |
| `0x42280a` | `MapGen_ClearByte3` | confirmed | Map generation |
| `0x422857` | `MapGen_ClassifyTerrain` | confirmed | Map generation |
| `0x42297f` | `MapGen_TerrainFromHeightSum` | confirmed | Map generation |
| `0x422a0e` | `MapGen_FillLakes` | confirmed | Map generation |
| `0x422b72` | `MapGen_FloodLevel` | confirmed | Map generation |
| `0x422bf3` | `MapGen_GrowLake` | confirmed | Map generation |
| `0x423041` | `MapGen_GrowLakeTile` | confirmed | Map generation |
| `0x4232ef` | `MapGen_MarkWaterAdjacent` | confirmed | Map generation |
| `0x42336d` | `MapGen_PlaceTerrainAndObjects` | confirmed | Map generation |
| `0x4234bd` | `MapGen_GradeWaterDepth` | confirmed | Map generation |
| `0x423536` | `MapGen_SetShoreTerrain` | confirmed | Map generation |
| `0x42355f` | `MapGen_ReplaceTerrainNear` | confirmed | Map generation |
| `0x423789` | `MapGen_HasTerrainNearUpper` | confirmed | Map generation |
| `0x4238b2` | `MapGen_HasTerrainNearLower` | inferred | Map generation |
| `0x4239db` | `MapGen_PlacePatches` | confirmed | Map generation |
| `0x423aa3` | `MapGen_RandomPos` | confirmed | Map generation |
| `0x423b30` | `MapGen_SpiralPos` | confirmed | Map generation |
| `0x423c10` | `MapGen_CanPatchLower` | confirmed | Map generation |
| `0x423cc7` | `MapGen_CanPatchUpper` | confirmed | Map generation |
| `0x423d74` | `MapGen_BlendPatchEdges` | confirmed | Map generation |
| `0x423e6a` | `MapGen_ResetTypes7To9` | confirmed | Map generation |
| `0x423f07` | `MapGen_RandomSpiralPos` | confirmed | Map generation |
| `0x423fec` | `MapGen_MarkPeaks` | confirmed | Map generation |
| `0x424755` | `MapGen_ScatterObjects` | confirmed | Map generation |
| `0x424802` | `MapGen_FitsTerrain` | confirmed | Map generation |
| `0x424976` | `MapGen_PlaceDeposits1` | confirmed | Map generation |
| `0x4249bc` | `MapGen_PlaceDeposits2` | confirmed | Map generation |
| `0x424a03` | `MapGen_PlaceDeposits3` | confirmed | Map generation |
| `0x424a58` | `MapGen_PlaceDeposits4` | confirmed | Map generation |
| `0x424a9e` | `MapGen_PlaceDeposits` | confirmed | Map generation |
| `0x424be5` | `MapGen_FillDepositRing` | confirmed | Map generation |
| `0x424c57` | `MapGen_ResolveObjectOverlap` | inferred | Map generation |
| `0x424d87` | `Minimap_Build` | inferred | Views, panels, and drawing |
| `0x424fca` | `Game_InitSettings` | confirmed | Program start and game flow |
| `0x42593a` | `Game_ResetCounters` | confirmed | Program start and game flow |
| `0x425a10` | `Main_Loop` | confirmed | Main loop |
| `0x425c9c` | `Timer_WaitNextCall` | confirmed | Timing |
| `0x425cb9` | `Stats_RecordHistory` | confirmed | Main loop |
| `0x426350` | `Stats_SumRing` | confirmed | Main loop |
| `0x42637e` | `Stats_MissionWon` | confirmed | Main loop |
| `0x42639a` | `Stats_CheckWinner` | confirmed | Main loop |
| `0x426664` | `Stats_Scale` | confirmed | Main loop |
| `0x4266d7` | `Stats_ComputeShares` | confirmed | Main loop |
| `0x426abe` | `Main_HandleKeys` | inferred | Main loop |
| `0x426b57` | `Input_BufferKey` | confirmed | Input |
| `0x426dfc` | `Main_ComputeElapsed` | confirmed | Main loop |
| `0x427062` | `Input_ApplyPointerMotion` | confirmed | Input |
| `0x427133` | `Render_RedrawViewBase` | inferred | Views, panels, and drawing |
| `0x427642` | `Terrain_DrawTiles` | confirmed | Graphics images |
| `0x4278be` | `Terrain_DrawUpper` | confirmed | Graphics images |
| `0x4279d4` | `Render_TriangleVariantsUpper` | confirmed | Graphics images |
| `0x427a25` | `Terrain_DrawLower` | confirmed | Graphics images |
| `0x427b38` | `Render_TriangleVariantsLower` | confirmed | Graphics images |
| `0x427b89` | `Render_TerrainTextures` | confirmed | Graphics images |
| `0x427c09` | `Render_DrawRoadsAndBorders` | confirmed | Roads |
| `0x427d16` | — | confirmed | Roads |
| `0x427d3e` | — | confirmed | Roads |
| `0x427e3a` | — | confirmed | Roads |
| `0x427f1f` | — | confirmed | Roads |
| `0x428008` | `Render_DrawRoadEast` | confirmed | Roads |
| `0x428105` | `Render_DrawRoadSouthEast` | confirmed | Roads |
| `0x4281cc` | `Render_DrawRoadSouth` | confirmed | Roads |
| `0x428389` | `Render_DrawBorderEast` | confirmed | Roads |
| `0x42846d` | `Render_DrawBorderSouthEast` | confirmed | Roads |
| `0x428528` | `Render_DrawBorderSouth` | confirmed | Roads |
| `0x4286d8` | — | unknown | Simulation |
| `0x428728` | `Sim_ClearRetryBits` | confirmed | Simulation |
| `0x428964` | `Sound_RunAmbient` | inferred | Sound |
| `0x428a75` | `Player_MakeSettlers` | confirmed | Simulation |
| `0x428d10` | `Map_ObjectPass` | confirmed | Simulation |
| `0x4290d5` | `Sapling_GrowFirst` | confirmed | Simulation |
| `0x42910f` | `Sapling_GrowSecond` | confirmed | Simulation |
| `0x429146` | `Field_Grow` | confirmed | Simulation |
| `0x429151` | `Field_Ripen` | confirmed | Simulation |
| `0x429170` | `Field_Decay` | confirmed | Simulation |
| `0x429184` | `Field_Clear` | confirmed | Simulation |
| `0x42918f` | `Sign_Clear` | confirmed | Simulation |
| `0x4291c2` | `Sim_StepPhase` | confirmed | Simulation |
| `0x4293f6` | — | confirmed | Simulation |
| `0x429580` | `Ai_PhaseUpdate` | confirmed | Simulation |
| `0x42965c` | `Storage_HandOutGoods` | confirmed | Simulation |
| `0x42a313` | `Storage_HandOutOrder1` | confirmed | Simulation |
| `0x42a35d` | `Storage_HandOutOrder2` | confirmed | Simulation |
| `0x42a3a7` | `Storage_HandOutOrder3` | confirmed | Simulation |
| `0x42a3f1` | `Player_UpdateSettlerCaps` | confirmed | Simulation |
| `0x42a567` | `Player_UpdateSettlerCap` | confirmed | Simulation |
| `0x42a74a` | — | confirmed | Simulation |
| `0x42a7ac` | — | confirmed | Simulation |
| `0x42abac` | `Players_CheckWarnings` | confirmed | Simulation |
| `0x42abed` | `Player_CheckWarnings` | confirmed | Simulation |
| `0x42b18d` | `Player_StepMorale` | confirmed | Simulation |
| `0x42b1ce` | `Player_FormMorale` | confirmed | Simulation |
| `0x42b455` | `Road_RequestCarrier` | confirmed | Simulation |
| `0x42b4bc` | `Road_RequestBoatman` | confirmed | Simulation |
| `0x42bdab` | `Geologist_Request` | confirmed | Simulation |
| `0x42be14` | `Building_RequestWorkerAtFlag` | confirmed | Simulation |
| `0x42be63` | `Building_RequestWorker` | confirmed | Simulation |
| `0x42ca7a` | `Route_NextGeneration` | confirmed | Simulation |
| `0x42cb2d` | `Table18_Pass` | confirmed | Simulation |
| `0x42cd1d` | `Building_TypeJumpTable` | confirmed | Simulation |
| `0x42cf9d` | `Building_Free` | inferred | Castle and build sites |
| `0x42d307` | `Building_SizeTable` | confirmed | Simulation |
| `0x42d328` | `Building_HandleLargeConstruction` | confirmed | Simulation |
| `0x42d55f` | `Building_HandleConstruction` | confirmed | Simulation |
| `0x42d945` | `Building_HandleType2` | confirmed | Simulation |
| `0x42d987` | `Building_HandleType4` | confirmed | Simulation |
| `0x42d9c9` | `Building_HandleType9` | confirmed | Simulation |
| `0x42da0b` | `Building_HandleType17` | confirmed | Simulation |
| `0x42dab6` | `Building_HandleGraniteMine` | confirmed | Simulation |
| `0x42db94` | `Building_HandleCoalMine` | confirmed | Simulation |
| `0x42dc72` | `Building_HandleIronMine` | confirmed | Simulation |
| `0x42dd50` | `Building_HandleGoldMine` | confirmed | Simulation |
| `0x42de2e` | `Building_HandleIronSmelter` | confirmed | Simulation |
| `0x42df73` | `Building_HandleGoldSmelter` | confirmed | Simulation |
| `0x42e0b8` | `Building_HandleType1` | confirmed | Simulation |
| `0x42e0fa` | `Building_HandlePigFarm` | confirmed | Simulation |
| `0x42e1b3` | `Building_HandleButcher` | confirmed | Simulation |
| `0x42e25e` | `Building_HandleFarm` | confirmed | Simulation |
| `0x42e2a0` | `Building_HandleMill` | confirmed | Simulation |
| `0x42e37e` | `Building_HandleBaker` | confirmed | Simulation |
| `0x42e429` | `Building_HandleBoatBuilder` | confirmed | Simulation |
| `0x42e522` | `Building_HandleToolmaker` | confirmed | Simulation |
| `0x42e68c` | `Building_HandleWeaponsmith` | confirmed | Simulation |
| `0x42e7e0` | `Building_HandleCastle` | confirmed | Simulation |
| `0x42ecc7` | `Building_HandleStorehouse` | confirmed | Simulation |
| `0x42ef4c` | `Building_HandleGuardHut` | confirmed | Simulation |
| `0x42efc6` | `Building_MilitaryRoomTables` | inferred | Simulation |
| `0x42efd0` | `Building_HandleWatchtower` | confirmed | Simulation |
| `0x42f04a` | `Building_MilitaryRoomTables` | inferred | Simulation |
| `0x42f054` | `Building_HandleLargeCastle` | confirmed | Simulation |
| `0x42f0cb` | `Building_MilitaryRoomTables` | inferred | Simulation |
| `0x42f0d5` | `Building_HandleMilitary` | confirmed | Simulation |
| `0x42f3d9` | `Table16_Pass` | confirmed | Simulation |
| `0x42f4f1` | `View_BuildSettlerRecords` | confirmed | Simulation |
| `0x42f512` | `View_ScanSettlers` | confirmed | Simulation |
| `0x42f7ea` | `View_PlaceCursorList` | confirmed | Graphics images |
| `0x42fc81` | `Settler_Dispatch` | confirmed | Simulation |
| `0x42fca1` | `Settler_StateJumpTable` | confirmed | Simulation |
| `0x42ff81` | `Settler_CarrierWaits` | confirmed | Simulation |
| `0x43007b` | `Settler_StateDismissed` | confirmed | Castle and build sites |
| `0x4300f1` | `Settler_StateRejoined` | confirmed | Castle and build sites |
| `0x43013b` | `Knight_ArriveAtFlag` | confirmed | Simulation |
| `0x43028d` | `Knight_ReinforceOwnBuilding` | confirmed | Simulation |
| `0x430469` | `Knight_CaptureBuilding` | confirmed | Simulation |
| `0x430b9b` | — | confirmed | Simulation |
| `0x430c5b` | `Node_TakeDownForConquest` | confirmed | Simulation |
| `0x430ee9` | `Player_SwapInSecondView` | confirmed | Input |
| `0x430fd3` | `Player_SwapOutSecondView` | confirmed | Input |
| `0x4310bd` | `Flag_ReleaseSettlers` | confirmed | Views, panels, and drawing |
| `0x4311e6` | `Flag_ReleaseCarrierGoods` | confirmed | Views, panels, and drawing |
| `0x4312ed` | `Flag_ReleaseGoods` | confirmed | Castle and build sites |
| `0x43196a` | `Knight_AttackerAtFlag` | confirmed | Simulation |
| `0x431c31` | `Msg_Post` | confirmed | Main loop |
| `0x431ce2` | `Knight_AttackerWaits` | confirmed | Simulation |
| `0x432003` | `Knight_DefenderToFlag` | confirmed | Simulation |
| `0x43216a` | `Knight_DefenderStands` | confirmed | Simulation |
| `0x43217f` | `Fight_BlowTables` | inferred | Simulation |
| `0x4321ff` | `Knight_FightBlows` | confirmed | Simulation |
| `0x432745` | `Fight_BlowTables` | inferred | Simulation |
| `0x43274a` | `Fight_BlowTables` | inferred | Simulation |
| `0x43279a` | — | confirmed | Simulation |
| `0x43279b` | `Knight_AttackerWon` | confirmed | Simulation |
| `0x432857` | `Knight_Dies` | confirmed | Simulation |
| `0x4328a9` | `Geologist_TestGround` | confirmed | Simulation |
| `0x432a3d` | `Geologist_SearchGround` | confirmed | Simulation |
| `0x432c01` | `BoatBuilder_Work` | confirmed | Simulation |
| `0x432e04` | `Toolmaker_Work` | confirmed | Simulation |
| `0x4330be` | `Weaponsmith_Work` | confirmed | Simulation |
| `0x4332a8` | `Butcher_Work` | confirmed | Simulation |
| `0x4333c1` | `PigFarmer_Work` | confirmed | Simulation |
| `0x433684` | — | confirmed | Simulation |
| `0x433694` | `BakerWorker_Work` | confirmed | Simulation |
| `0x43386b` | `MillWorker_Work` | confirmed | Simulation |
| `0x433a3a` | `Farmer_TendField` | confirmed | Simulation |
| `0x433b35` | `Farmer_SearchNode` | confirmed | Simulation |
| `0x433e05` | `Fisher_Cast` | confirmed | Simulation |
| `0x433f71` | `Fisher_SearchWater` | confirmed | Simulation |
| `0x434133` | `SmelterWorker_Work` | confirmed | Simulation |
| `0x43430d` | `Miner_Work` | confirmed | Simulation |
| `0x434941` | `Miner_YieldTable` | confirmed | Simulation |
| `0x434946` | `Settler_ClaimNode` | confirmed | Simulation |
| `0x4349a0` | `Boatman_RowToShore` | confirmed | Simulation |
| `0x4350f8` | `Boatman_SeekShore` | confirmed | Simulation |
| `0x4353ef` | `Settler_SearchFlag` | confirmed | Simulation |
| `0x43584a` | `Settler_Wander` | confirmed | Views, panels, and drawing |
| `0x4359fe` | `Sawmiller_Saw` | confirmed | Simulation |
| `0x435b17` | `Stonecutter_SearchHeap` | confirmed | Simulation |
| `0x435c5c` | `Stonecutter_Cut` | confirmed | Simulation |
| `0x435e5d` | `Knight_FreeWalk` | confirmed | Simulation |
| `0x4362ba` | `Knight_FieldFightStart` | confirmed | Simulation |
| `0x4362fc` | `Knight_FieldFightStart` | confirmed | Simulation |
| `0x43635a` | `Knight_FieldFightStart` | confirmed | Simulation |
| `0x4366a2` | `Knight_FieldFightStep` | inferred | Simulation |
| `0x436748` | `Knight_FieldFightWait` | confirmed | Simulation |
| `0x4367ed` | `Knight_FieldFightWait` | confirmed | Simulation |
| `0x43683b` | `Knight_FieldFightEnd` | confirmed | Simulation |
| `0x43693d` | `Knight_FieldFightEnd` | confirmed | Simulation |
| `0x436a1a` | `Knight_FieldFightEnd` | confirmed | Simulation |
| `0x436a84` | `Stonecutter_WalkToHeap` | confirmed | Simulation |
| `0x436b46` | `Flag_PutGood` | confirmed | Simulation |
| `0x436c38` | `Settler_FreeWalk` | confirmed | Simulation |
| `0x437ddd` | `Settler_FreeWalkArrived` | confirmed | Simulation |
| `0x437dfb` | `Settler_ArrivalByJob` | confirmed | Simulation |
| `0x438025` | `Stonecutter_FreeWalkArrived` | confirmed | Simulation |
| `0x438194` | `Forester_FreeWalkArrived` | confirmed | Simulation |
| `0x438232` | `Fisher_FreeWalkArrived` | confirmed | Simulation |
| `0x438391` | `Farmer_FreeWalkArrived` | confirmed | Simulation |
| `0x43848f` | `Geologist_FreeWalkArrived` | confirmed | Simulation |
| `0x43858f` | `Knight_ArriveAtFlagWalk` | confirmed | Simulation |
| `0x4385ab` | `Settler_ArriveHome` | confirmed | Simulation |
| `0x4388ff` | `Settler_WalkRows` | confirmed | Simulation |
| `0x4389bf` | `Forester_Plant` | confirmed | Simulation |
| `0x438a9e` | `Woodcutter_Cut` | confirmed | Simulation |
| `0x438b8c` | `Woodcutter_SearchTree` | confirmed | Simulation |
| `0x438c9f` | `Forester_SearchSpot` | confirmed | Simulation |
| `0x438df7` | `Settler_KeepStorage` | confirmed | Simulation |
| `0x438eeb` | `Settler_WaitInStorage` | confirmed | Simulation |
| `0x43910a` | `Settler_WaitInStorageJob10` | confirmed | Simulation |
| `0x43949a` | `Knight_InsideTurn` | confirmed | Simulation |
| `0x4394cd` | `Knight_InsideTurn` | confirmed | Simulation |
| `0x439500` | `Knight_InsideTurn` | confirmed | Simulation |
| `0x439533` | `Knight_InsideTurn` | confirmed | Simulation |
| `0x4398ea` | `Settler_Walk` | confirmed | Simulation |
| `0x43a64c` | `Settler_StepEast` | confirmed | Simulation |
| `0x43ad78` | `Settler_WalkRoad` | confirmed | Simulation |
| `0x43b788` | `Settler_StepRoadEast` | confirmed | Simulation |
| `0x43bc52` | `Carrier_WaitAtEnd` | confirmed | Castle and build sites |
| `0x43c4ea` | `Settler_DeliverGood` | confirmed | Simulation |
| `0x43c6aa` | `Settler_PutDownGood` | confirmed | Simulation |
| `0x43c7c2` | `Settler_EnterBuilding` | confirmed | Simulation |
| `0x43c92b` | `Building_DoorSpeeds` | confirmed | Simulation |
| `0x43c96b` | `Settler_PassDoor` | confirmed | Simulation |
| `0x43ca54` | `Settler_JobStartTable` | confirmed | Simulation |
| `0x43cbac` | `Carrier_Start` | confirmed | Simulation |
| `0x43cc3f` | `Geologist_Start` | confirmed | Simulation |
| `0x43cc5f` | `Settler_EnterStorageJob21` | inferred | Simulation |
| `0x43cd06` | `Settler_EnterStorage` | confirmed | Simulation |
| `0x43cd9d` | `Digger_Start` | confirmed | Simulation |
| `0x43ce20` | `Builder_Start` | confirmed | Simulation |
| `0x43ceea` | `Settler_EnterStorageJob4` | confirmed | Simulation |
| `0x43cf15` | `Woodcutter_Start` | confirmed | Simulation |
| `0x43cf41` | `Sawmiller_Start` | confirmed | Simulation |
| `0x43cfdd` | `Stonecutter_Start` | confirmed | Simulation |
| `0x43d009` | `Forester_Start` | confirmed | Simulation |
| `0x43d035` | `SmelterWorker_Start` | confirmed | Simulation |
| `0x43d14d` | `Fisher_Start` | confirmed | Simulation |
| `0x43d179` | `PigFarmer_Start` | confirmed | Simulation |
| `0x43d275` | `Butcher_Start` | confirmed | Simulation |
| `0x43d311` | `Farmer_Start` | confirmed | Simulation |
| `0x43d33d` | `MillWorker_Start` | confirmed | Simulation |
| `0x43d3d9` | `BakerWorker_Start` | confirmed | Simulation |
| `0x43d475` | `BoatBuilder_Start` | confirmed | Simulation |
| `0x43d511` | `Toolmaker_Start` | confirmed | Simulation |
| `0x43d5fd` | `Weaponsmith_Start` | confirmed | Simulation |
| `0x43d6e9` | `Knight_Start` | confirmed | Simulation |
| `0x43dae0` | `Miner_Start` | confirmed | Simulation |
| `0x43dc83` | `Miner_DiggingTable` | confirmed | Simulation |
| `0x43dceb` | `Settler_WaitStep` | confirmed | Simulation |
| `0x43dd4a` | `Settler_LeaveBuilding` | confirmed | Simulation |
| `0x43de75` | `Knight_LeaveToAttack` | confirmed | Simulation |
| `0x43e008` | `Builder_LeaveSite` | confirmed | Simulation |
| `0x43e036` | `Settler_StepToFlag` | confirmed | Simulation |
| `0x43e1d0` | `Settler_StepOutWithGood` | confirmed | Simulation |
| `0x43e45e` | `Digger_Work` | confirmed | Simulation |
| `0x43e4d6` | `Digger_NodeJumps` | confirmed | Simulation |
| `0x43ebac` | `Digger_StepFrames` | confirmed | Simulation |
| `0x43ebba` | `Digger_PassHeights` | confirmed | Simulation |
| `0x43ec82` | `Builder_Build` | confirmed | Simulation |
| `0x43ef20` | `Builder_FinishBuilding` | confirmed | Simulation |
| `0x43f0ba` | `Builder_MaterialOrder` | confirmed | Simulation |
| `0x43f0fa` | `Builder_BlowSteps` | confirmed | Simulation |
| `0x43f17a` | `Settler_StandByCastle` | confirmed | Simulation |
| `0x43f248` | `Settler_StepTimes` | confirmed | Simulation |
| `0x43f402` | `Settler_FrameRows` | confirmed | Simulation |
| `0x43f4b7` | `Settler_CarriedFigures` | confirmed | Views, panels, and drawing |
| `0x43f4f7` | `Boatman_CarriedFigures` | confirmed | Views, panels, and drawing |
| `0x43f537` | `Settler_BuildRecord` | confirmed | Simulation |
| `0x43f744` | `Settler_FigureStubs` | confirmed | Graphics images |
| `0x43f8a4` | `CastleSettler_FigureWord` | confirmed | Graphics images |
| `0x43f8ae` | `Carrier_FigureWord` | confirmed | Graphics images |
| `0x43f92f` | `Boatman_FigureWord` | confirmed | Graphics images |
| `0x43fa87` | `Digger_FigureWord` | confirmed | Simulation |
| `0x43faf4` | `Builder_FigureWord` | confirmed | Simulation |
| `0x43fb6b` | `Woodcutter_FigureWord` | confirmed | Graphics images |
| `0x43fc21` | `Sawmiller_FigureWord` | confirmed | Simulation |
| `0x43fcd8` | `Stonecutter_FigureWord` | confirmed | Simulation |
| `0x43fd88` | `Forester_FigureWord` | confirmed | Simulation |
| `0x43fdf5` | `Miner_FigureWord` | confirmed | Simulation |
| `0x43fe85` | `SmelterWorker_FigureWord` | confirmed | Simulation |
| `0x43fed8` | `Settler_FigureJob11` | confirmed | Views, panels, and drawing |
| `0x43ff56` | `PigFarmer_FigureWord` | confirmed | Simulation |
| `0x43ff90` | `Butcher_FigureWord` | confirmed | Simulation |
| `0x44002b` | `Farmer_FigureWord` | confirmed | Simulation |
| `0x4400d3` | `MillWorker_FigureWord` | confirmed | Simulation |
| `0x440112` | `BakerWorker_FigureWord` | confirmed | Simulation |
| `0x440151` | `BoatBuilder_FigureWord` | confirmed | Simulation |
| `0x4401e1` | `Toolmaker_FigureWord` | confirmed | Simulation |
| `0x44034c` | `Weaponsmith_FigureWord` | confirmed | Simulation |
| `0x4403f5` | `Geologist_FigureWord` | confirmed | Simulation |
| `0x4404ab` | `Knight_FigureLevel0` | confirmed | Views, panels, and drawing |
| `0x4405aa` | `Knight_FigureDying` | confirmed | Views, panels, and drawing |
| `0x440611` | `Knight_FightSound` | inferred | Views, panels, and drawing |
| `0x440aae` | `Ui_HandleViews` | inferred | Views, panels, and drawing |
| `0x440b01` | — | confirmed | Views, panels, and drawing |
| `0x440c24` | `View_HandleClick` | inferred | Roads |
| `0x440d23` | `View_RunButtonAction` | inferred | Roads |
| `0x441062` | `Msg_HandleOpenClick` | inferred | Views, panels, and drawing |
| `0x44126d` | `Msg_StepNext` | inferred | Views, panels, and drawing |
| `0x4415c0` | `Msg_Open` | inferred | Views, panels, and drawing |
| `0x441987` | `Panel_Reset` | confirmed | Views, panels, and drawing |
| `0x441b31` | — | confirmed | Views, panels, and drawing |
| `0x441ba2` | — | confirmed | Views, panels, and drawing |
| `0x441d2e` | — | confirmed | Views, panels, and drawing |
| `0x442002` | `Road_Cancel` | confirmed | Roads |
| `0x442244` | `Flag_PlaceFromButton` | confirmed | Castle and build sites |
| `0x4422c5` | `Flag_Place` | confirmed | Castle and build sites |
| `0x442509` | — | confirmed | Views, panels, and drawing |
| `0x44257a` | `Rng_StepSettler` | confirmed | Simulation |
| `0x442630` | `Castle_PlaceFromClick` | confirmed | Castle and build sites |
| `0x442704` | `Castle_Place` | confirmed | Castle and build sites |
| `0x442e8a` | `Castle_StartStockRows` | confirmed | Castle and build sites |
| `0x442f0c` | `Castle_CreateSettlers` | inferred | Castle and build sites |
| `0x44333d` | `Settler_CreateInStorage` | confirmed | Castle and build sites |
| `0x443cf0` | `AttackWindow_Open` | confirmed | Views, panels, and drawing |
| `0x443f62` | `Road_ClickStep` | confirmed | Roads |
| `0x444780` | `Map_CountPlayerObjects` | confirmed | Views, panels, and drawing |
| `0x444954` | `Map_CountNodeObject` | confirmed | Views, panels, and drawing |
| `0x444b1a` | — | confirmed | Views, panels, and drawing |
| `0x444b29` | `Road_WalkEnds` | inferred | Roads |
| `0x444d24` | — | inferred | Roads |
| `0x444e68` | `Road_Commit` | confirmed | Roads |
| `0x4454e7` | `Road_LengthClass` | confirmed | Roads |
| `0x445570` | `Player_SetTransportPriorities` | confirmed | Program start and game flow |
| `0x445643` | `Player_SetGoodsOrder` | confirmed | Program start and game flow |
| `0x445716` | `Player_SetDefaults1` | confirmed | Program start and game flow |
| `0x445752` | `Player_SetDefaults2` | confirmed | Program start and game flow |
| `0x44579c` | `Player_SetDefaults3` | confirmed | Program start and game flow |
| `0x4457e6` | `Player_SetDefaults4` | confirmed | Simulation |
| `0x44591d` | `Panel_HandleClick` | inferred | Views, panels, and drawing |
| `0x446f54` | — | unknown | Main loop |
| `0x447699` | `Panel_LowerDefenders` | confirmed | Simulation |
| `0x4476cc` | `Panel_RaiseDefenders` | confirmed | Simulation |
| `0x447770` | — | confirmed | Simulation |
| `0x4478e2` | `Panel_SetWeakAttackers` | confirmed | Simulation |
| `0x44791c` | `Panel_SetStrongAttackers` | confirmed | Simulation |
| `0x447956` | `Switch_AcceptGoods` | confirmed | Views, panels, and drawing |
| `0x4479a3` | `Switch_RefuseGoods` | confirmed | Views, panels, and drawing |
| `0x447a35` | `Switch_EmptyGoodsOut` | confirmed | Views, panels, and drawing |
| `0x447ac7` | `Switch_AcceptSettlers` | confirmed | Views, panels, and drawing |
| `0x447b14` | `Switch_RefuseSettlers` | confirmed | Views, panels, and drawing |
| `0x447ba6` | `Switch_EmptySettlersOut` | confirmed | Views, panels, and drawing |
| `0x447c38` | `Panel_SelectedStorageItem` | confirmed | Views, panels, and drawing |
| `0x447d21` | `Geologist_Click` | confirmed | Simulation |
| `0x448418` | `Game_ConfirmEnd` | inferred | Program start and game flow |
| `0x448436` | `Game_EndToStartScreen` | confirmed | Program start and game flow |
| `0x448c72` | `Panel_LowerOccupation` | confirmed | Simulation |
| `0x448cc7` | `Panel_RaiseOccupation` | confirmed | Simulation |
| `0x448d10` | `Panel_LowerKept` | confirmed | Simulation |
| `0x448d55` | `Panel_RaiseKept` | confirmed | Simulation |
| `0x449a63` | `Building_Place` | confirmed | Castle and build sites |
| `0x449f18` | `Building_NeedsTable` | confirmed | Simulation |
| `0x449f58` | `Flag_MoveDeposit` | confirmed | Castle and build sites |
| `0x44a0aa` | `Deposit_MergeInto` | confirmed | Castle and build sites |
| `0x44ab85` | `AttackWindow_Lower` | confirmed | Views, panels, and drawing |
| `0x44abba` | `AttackWindow_SetNear` | confirmed | Views, panels, and drawing |
| `0x44acdc` | `AttackWindow_Raise` | confirmed | Views, panels, and drawing |
| `0x44ad2b` | `AttackWindow_Attack` | confirmed | Views, panels, and drawing |
| `0x44ad82` | `Attack_Launch` | confirmed | Views, panels, and drawing |
| `0x44b63a` | `BuildSite_EvaluateAt` | confirmed | Simulation |
| `0x44b6ce` | `Road_UpdateCursor` | confirmed | Roads |
| `0x44b6e6` | `BuildSite_Evaluate` | confirmed | Castle and build sites |
| `0x44ba52` | `BuildSite_EvaluateFromSouthEast` | inferred | Castle and build sites |
| `0x44bd72` | `BuildSite_EvaluateBuilding` | inferred | Castle and build sites |
| `0x44be72` | `BuildSite_SortTriangle` | confirmed | Castle and build sites |
| `0x44c768` | — | confirmed | Views, panels, and drawing |
| `0x44c8cf` | `Panel_WriteButtonList` | confirmed | Views, panels, and drawing |
| `0x44cb6e` | `Msg_RunTimers` | confirmed | Main loop |
| `0x44cb8f` | `Msg_RunPlayerTimers` | inferred | Main loop |
| `0x44d19c` | — | unknown | Main loop |
| `0x44d1c0` | `Msg_DrawIcon` | inferred | Main loop |
| `0x44d263` | — | unknown | Main loop |
| `0x44d270` | `Msg_DrawIconAlt` | inferred | Main loop |
| `0x44d2fc` | — | unknown | Views, panels, and drawing |
| `0x44d38d` | `Render_DrawMapView` | confirmed | Views, panels, and drawing |
| `0x44d3ae` | `Render_DrawViewRows` | confirmed | Views, panels, and drawing |
| `0x44d5b4` | `Render_DrawRowTiles` | confirmed | Views, panels, and drawing |
| `0x44d77e` | `Render_AddWaitingCarrier` | confirmed | Views, panels, and drawing |
| `0x44d87d` | `Render_WaitingCarrierPhases` | confirmed | Graphics images |
| `0x44d89d` | `Render_WaitingCarrierFigures` | confirmed | Graphics images |
| `0x44da4d` | `Gfx_DrawObjectSprite` | confirmed | Graphics images |
| `0x44db26` | `Render_DrawFlag` | inferred | Castle and build sites |
| `0x44de9a` | `Gfx_DrawSpriteBase320` | confirmed | Graphics images |
| `0x44e114` | `Gfx_SpriteLists` | confirmed | Graphics images |
| `0x44e329` | `Building_Draw` | confirmed | Views, panels, and drawing |
| `0x44e385` | `Building_DrawByType` | confirmed | Views, panels, and drawing |
| `0x44e3aa` | `Building_DrawJumpTable` | confirmed | Simulation |
| `0x44e64b` | `Building_DrawBoatBuilder` | confirmed | Views, panels, and drawing |
| `0x44ec2f` | `Building_DrawGuardHut` | confirmed | Castle and build sites |
| `0x44ed02` | `Gfx_DrawFarm` | confirmed | Simulation |
| `0x44f225` | `Gfx_BuildingPairTable` | confirmed | Graphics images |
| `0x44f5dd` | `Building_DrawWatchtower` | confirmed | Castle and build sites |
| `0x44f6b0` | `Building_DrawLargeCastle` | confirmed | Castle and build sites |
| `0x44f91d` | `Gfx_DrawCastle` | confirmed | Simulation |
| `0x44fa79` | `Gfx_DrawBuildingSite` | confirmed | Simulation |
| `0x44fd16` | `Gfx_ObjectNumberTable` | confirmed | Graphics images |
| `0x44fd2f` | `Gfx_DrawCastleGrowing` | confirmed | Simulation |
| `0x44fd4a` | `Gfx_DrawSpriteBase320Low` | confirmed | Graphics images |
| `0x44fd5f` | `Sound_Request` | inferred | Sound |
| `0x44fee2` | `Gfx_DrawGrowingWithShadow` | confirmed | Simulation |
| `0x44ff59` | `Gfx_DrawPhaseSprite` | confirmed | Graphics images |
| `0x44ffe7` | `Render_DrawRowSettlers` | confirmed | Graphics images |
| `0x44fff3` | `Gfx_DrawSettlerRecords` | confirmed | Graphics images |
| `0x4501a1` | `Settler_FigureBases` | confirmed | Graphics images |
| `0x4503c5` | `Settler_FigureOffsets` | confirmed | Graphics images |
| `0x450609` | `Save_ConfirmSlot` | confirmed | Save and load |
| `0x45080d` | `Render_MarkTwoDirty` | confirmed | Views, panels, and drawing |
| `0x450a35` | `Render_DrawViewOverlay` | confirmed | Views, panels, and drawing |
| `0x450a56` | `Render_DrawViewLayers` | confirmed | Views, panels, and drawing |
| `0x450a8f` | — | confirmed | Views, panels, and drawing |
| `0x450ae7` | `BuildHelp_DrawMarkers` | confirmed | Views, panels, and drawing |
| `0x450d85` | `BuildHelp_DrawRowMarkers` | confirmed | Views, panels, and drawing |
| `0x450f6e` | `Render_DrawCursorList` | confirmed | Views, panels, and drawing |
| `0x4511d5` | `Text_DrawGlyphs` | inferred | Graphics images |
| `0x451355` | `Panel_Update` | inferred | Views, panels, and drawing |
| `0x4513a8` | `Panel_UpdateView` | inferred | Views, panels, and drawing |
| `0x4517dd` | `Panel_ShowResult` | confirmed | Views, panels, and drawing |
| `0x454c8d` | `Panel_DrawMineFood` | confirmed | Simulation |
| `0x455861` | `Panel_DrawSettingBar` | confirmed | Simulation |
| `0x45772e` | `Game_Pause` | confirmed | Timing |
| `0x457751` | `Game_Resume` | confirmed | Timing |
| `0x45ac83` | `Minimap_DrawPanel` | inferred | Views, panels, and drawing |
| `0x45ae45` | `Minimap_DrawTiles` | inferred | Views, panels, and drawing |
| `0x45afcf` | — | unknown | Views, panels, and drawing |
| `0x45bb96` | — | unknown | Views, panels, and drawing |
| `0x45ce5a` | `Panel_CopyToScreen` | inferred | Views, panels, and drawing |
| `0x45ce7b` | `Panel_CopyViewToScreen` | inferred | Views, panels, and drawing |
| `0x45d09b` | `Storage_Pick` | confirmed | Simulation |
| `0x45d3ea` | `Flag_StorageSearch` | confirmed | Simulation |
| `0x45d718` | `Frame_WaitAndPresent` | confirmed | Main loop |
| `0x45d7ad` | `Table70_Allocate` | confirmed | Castle and build sites |
| `0x45d974` | `Table70_Free` | confirmed | Castle and build sites |
| `0x45da8f` | `Table18_Allocate` | confirmed | Castle and build sites |
| `0x45dc0d` | `Table18_Free` | confirmed | Castle and build sites |
| `0x45dd1c` | `Table120_Allocate` | confirmed | Castle and build sites |
| `0x45e012` | `Table120_Free` | confirmed | Castle and build sites |
| `0x45e121` | `Table16_Allocate` | confirmed | Castle and build sites |
| `0x45e273` | `Table16_Free` | confirmed | Castle and build sites |
| `0x45e375` | `Territory_Update` | confirmed | Castle and build sites |
| `0x45e44b` | `Territory_ClearScratch` | confirmed | Castle and build sites |
| `0x45e4ca` | `Territory_Influence` | confirmed | Castle and build sites |
| `0x45e881` | `Territory_WeightRows` | confirmed | Castle and build sites |
| `0x45e88b` | `Territory_WeightRows` | confirmed | Castle and build sites |
| `0x45e895` | `Territory_WeightRows` | confirmed | Castle and build sites |
| `0x45e89f` | `Territory_RadiusMask` | confirmed | Castle and build sites |
| `0x45eb4c` | `Territory_Assign` | confirmed | Castle and build sites |
| `0x45ed5f` | `Territory_TakeDown` | confirmed | Castle and build sites |
| `0x45f154` | `Territory_EnemyDistance` | confirmed | Castle and build sites |
| `0x45f402` | `Building_SetEnemyDistance` | confirmed | Simulation |
| `0x45f565` | `Building_EnemyScanOffsets` | confirmed | Castle and build sites |
| `0x45f755` | `Save_WriteArchiveIndex` | confirmed | Save and load |
| `0x45f7ab` | `Load_LoadSlot` | confirmed | Save and load |
| `0x45f961` | `Panel_DrawStateImage` | confirmed | Views, panels, and drawing |
| `0x45fa13` | `Save_WriteGame` | confirmed | Save and load |
| `0x4600a8` | `Save_WriteMap` | inferred | Save and load |
| `0x46010d` | `Save_WriteTable16` | confirmed | Save and load |
| `0x4601f4` | `Save_WriteTable70` | confirmed | Save and load |
| `0x4602db` | `Save_WriteTable18` | confirmed | Save and load |
| `0x4603c2` | `Save_WriteTable120` | confirmed | Save and load |
| `0x46049a` | `Save_WriteRecord` | confirmed | Save and load |
| `0x4604ed` | `Load_ReadGame` | confirmed | Save and load |
| `0x460bba` | `Load_ReadMap` | inferred | Save and load |
| `0x460c28` | `Load_ReadTable16` | confirmed | Save and load |
| `0x460d5a` | `Load_ReadTable70` | confirmed | Save and load |
| `0x460e8c` | `Load_ReadTable18` | confirmed | Save and load |
| `0x460fbe` | `Load_ReadTable120` | confirmed | Save and load |
| `0x4610e3` | `Load_ReadRecord` | inferred | Save and load |
| `0x461136` | `Mem_CopyBytes` | confirmed | Save and load |
| `0x461157` | `Table_ToOffsets70` | confirmed | Save and load |
| `0x461231` | `Table_ToPointers70` | confirmed | Save and load |
| `0x46130b` | `Table_ToOffsets18` | confirmed | Save and load |
| `0x4613e7` | `Table_ToPointers18` | confirmed | Save and load |
| `0x4614c3` | `Table_ToOffsets16` | confirmed | Save and load |
| `0x461548` | `Table_ToPointers16` | confirmed | Save and load |
| `0x4615cf` | `Click_Remove` | confirmed | Castle and build sites |
| `0x4617fd` | `Building_Remove` | confirmed | Castle and build sites |
| `0x461b22` | — | confirmed | Simulation |
| `0x462153` | `Flag_TakeDown` | confirmed | Castle and build sites |
| `0x462acd` | `Road_CarrierCapacities` | confirmed | Roads |
| `0x462ad5` | `Building_ClearPlayerRequests` | confirmed | Castle and build sites |
| `0x462bbc` | `Flag_ClearPlayerRequests` | confirmed | Castle and build sites |
| `0x462bf8` | `Player_ClearRequestWords` | confirmed | Castle and build sites |
| `0x462c8d` | `Good_CountLost` | confirmed | Castle and build sites |
| `0x462ca4` | `Good_ReleaseRequest` | confirmed | Simulation |
| `0x462d6d` | `Good_Kinds` | confirmed | Simulation |
| `0x462d88` | `Click_RemoveRoad` | confirmed | Castle and build sites |
| `0x462e1d` | `Road_TakeDown` | confirmed | Roads |
| `0x463204` | `Road_TakeDownWalk` | confirmed | Roads |
| `0x46385b` | `Settler_DismissFromRoad` | confirmed | Roads |
| `0x463a40` | `Road_GatherSettlers` | confirmed | Roads |
| `0x463ef9` | `Carrier_DismissWaiting` | confirmed | Roads |
| `0x464008` | `Carrier_TakeWaiting` | inferred | Roads |
| `0x464117` | `Good_DestinationClasses` | confirmed | Simulation |
| `0x46414d` | `Table70_Pass` | confirmed | Simulation |
| `0x464bb2` | `Flag_SeedRoadSearch` | confirmed | Simulation |
| `0x464c36` | `Flag_VisitRoads` | confirmed | Simulation |
| `0x4655d4` | `Ai_AfterSiteFlag` | confirmed | Simulation |
| `0x465d55` | `Ai_TakeInRoad` | confirmed | Simulation |
| `0x4662e2` | `Road_SplitAtFlag` | confirmed | Roads |
| `0x466719` | `Road_LinkHalf` | confirmed | Roads |
| `0x466ade` | `Rng_Step` | confirmed | Random generator and map start |
| `0x466b94` | `StartScreen_SwitchPage` | confirmed | Program start and game flow |
| `0x466cc7` | `StartScreen_BuildPage` | inferred | Program start and game flow |
| `0x46736c` | — | unknown | Program start and game flow |
| `0x467547` | `StartScreen_ShowSeed` | confirmed | Program start and game flow |
| `0x4678c7` | `StartScreen_FormatSeedGroup` | confirmed | Program start and game flow |
| `0x4679a3` | — | unknown | Program start and game flow |
| `0x467c03` | `StartScreen_HandleClick` | inferred | Program start and game flow |
| `0x4684b6` | `StartScreen_ResumeLoaded` | confirmed | Program start and game flow |
| `0x468577` | `StartScreen_OpenLoad` | inferred | Program start and game flow |
| `0x4685bc` | `StartScreen_StartGame` | confirmed | Program start and game flow |
| `0x468717` | `Game_SetStartParams` | confirmed | Program start and game flow |
| `0x468ba9` | — | inferred | Program start and game flow |
| `0x468c1c` | — | inferred | Program start and game flow |
| `0x4690aa` | `StartScreen_SetBar` | confirmed | Random generator and map start |
| `0x4692aa` | `FreeGame_OpenScreen` | inferred | Random generator and map start |
| `0x4692d4` | `FreeGame_RandomizeOpponents` | confirmed | Random generator and map start |
| `0x4694e0` | `Game_RequestQuit` | confirmed | Program start and game flow |
| `0x4694f8` | — | inferred | Program start and game flow |
| `0x4696a1` | `StartScreen_SmallerMap` | confirmed | Program start and game flow |
| `0x4696cb` | `StartScreen_LargerMap` | confirmed | Program start and game flow |
| `0x46986d` | `Ai_ExecutorEntry` | confirmed | Simulation |
| `0x46997a` | `Ai_TaskRotation` | confirmed | Simulation |
| `0x469a7a` | — | confirmed | Simulation |
| `0x469db4` | `Ai_RoadsAndFlagsTask` | confirmed | Simulation |
| `0x46a599` | `Ai_SearchFlagRoad` | confirmed | Simulation |
| `0x46aaca` | — | confirmed | Simulation |
| `0x46ac33` | — | confirmed | Simulation |
| `0x46b231` | `Review_Storehouse` | confirmed | Simulation |
| `0x46b681` | — | confirmed | Simulation |
| `0x46ba4b` | — | confirmed | Simulation |
| `0x46bab8` | — | confirmed | Simulation |
| `0x46bb9a` | — | confirmed | Simulation |
| `0x46bd68` | — | confirmed | Simulation |
| `0x46c19c` | — | confirmed | Simulation |
| `0x46c240` | — | confirmed | Simulation |
| `0x46c262` | `Ai_AttackTask` | confirmed | Simulation |
| `0x46cf43` | — | confirmed | Simulation |
| `0x46d5ff` | — | confirmed | Simulation |
| `0x46d643` | — | confirmed | Simulation |
| `0x46d652` | `Ai_CanBuild` | confirmed | Simulation |
| `0x46d832` | `Ai_PlaceGoal` | confirmed | Simulation |
| `0x46e00b` | `Ai_SearchRoad` | confirmed | Simulation |
| `0x46f6f1` | `Ai_AvoidanceShapes` | confirmed | Simulation |
| `0x46f722` | `Ai_AvoidanceShapes` | confirmed | Simulation |
| `0x46f7cb` | `Ai_CommitRoad` | confirmed | Simulation |
| `0x46fe00` | `Ai_WriteRoad` | confirmed | Simulation |
| `0x46fe6d` | `Ai_WalkRoad` | confirmed | Simulation |
| `0x470032` | `Ai_JudgeNode` | confirmed | Simulation |
| `0x4709c6` | — | confirmed | Simulation |
| `0x47378a` | — | confirmed | Simulation |
| `0x473795` | — | confirmed | Simulation |
| `0x474265` | — | confirmed | Simulation |
| `0x474bb8` | — | confirmed | Simulation |
| `0x474bf4` | `Ai_SiteCastle` | confirmed | Simulation |
| `0x474da3` | `Ai_UpdatePlayer` | confirmed | Simulation |
| `0x475230` | — | confirmed | Simulation |
| `0x475244` | `Ai_EvaluateAction` | confirmed | Simulation |
| `0x4754b0` | `Ai_RunActions` | confirmed | Simulation |
| `0x47556e` | `Ai_ScoreAttackWeapons` | inferred | Simulation |
| `0x4756ed` | `Ai_ScoreAttackIndustry` | inferred | Simulation |
| `0x475950` | `Ai_ScoreAttackGold` | inferred | Simulation |
| `0x475a7e` | `Ai_ScoreAttackFood` | inferred | Simulation |
| `0x475c95` | `Ai_ScoreAttackMaterials` | inferred | Simulation |
| `0x475e14` | `Ai_ScoreAttackGoldDeposit` | inferred | Simulation |
| `0x475ef6` | `Ai_ScoreAttackIronDeposit` | inferred | Simulation |
| `0x475fd5` | `Ai_ScoreAttackCoalDeposit` | inferred | Simulation |
| `0x4760b4` | `Ai_ScoreAttackStoneDeposit` | inferred | Simulation |
| `0x47619e` | `Ai_ChooseGoal` | confirmed | Simulation |
| `0x476529` | `Ai_RecordGoal` | confirmed | Simulation |
| `0x47661b` | `Ai_GoalFactorsOne` | confirmed | Simulation |
| `0x476862` | `Ai_GoalFactorsTwo` | confirmed | Simulation |
| `0x4769ed` | `Ai_GoalFactorsThree` | confirmed | Simulation |
| `0x476af1` | `Ai_GoalCondition00` | confirmed | Simulation |
| `0x476b6b` | `Ai_GoalCondition01` | confirmed | Simulation |
| `0x476caf` | `Ai_GoalCondition02` | confirmed | Simulation |
| `0x476eb4` | `Ai_GoalCondition03` | confirmed | Simulation |
| `0x476f68` | `Ai_GoalCondition04` | confirmed | Simulation |
| `0x477073` | `Ai_GoalCondition05` | confirmed | Simulation |
| `0x477114` | `Ai_GoalCondition06` | confirmed | Simulation |
| `0x4771b5` | `Ai_GoalCondition07` | confirmed | Simulation |
| `0x477256` | `Ai_GoalCondition08` | confirmed | Simulation |
| `0x4772f7` | `Ai_GoalCondition09` | confirmed | Simulation |
| `0x4774f1` | `Ai_GoalCondition10` | confirmed | Simulation |
| `0x477656` | `Ai_GoalCondition11` | confirmed | Simulation |
| `0x4777f3` | `Ai_GoalCondition12` | confirmed | Simulation |
| `0x4779c2` | `Ai_GoalCondition13` | confirmed | Simulation |
| `0x477ab8` | `Ai_GoalCondition14` | confirmed | Simulation |
| `0x477b61` | `Ai_GoalCondition15` | confirmed | Simulation |
| `0x477cac` | `Ai_GoalCondition16` | confirmed | Simulation |
| `0x477da2` | `Ai_GoalCondition17` | confirmed | Simulation |
| `0x477e98` | `Ai_GoalCondition18` | confirmed | Simulation |
| `0x478021` | `Ai_GoalCondition19` | confirmed | Simulation |
| `0x478118` | `Ai_GoalCondition20` | confirmed | Simulation |
| `0x47820f` | `Ai_GoalCondition21` | confirmed | Simulation |
| `0x47849d` | `Ai_GoalCondition22` | confirmed | Simulation |
| `0x47872c` | `Ai_GoalCondition23` | confirmed | Simulation |
| `0x478823` | `Ai_GoalCondition25` | confirmed | Simulation |
| `0x47895d` | `Ai_GoalCondition24` | confirmed | Simulation |
| `0x478f2b` | `Ai_RunSearches` | confirmed | Simulation |
| `0x479213` | `Ai_ObjectCounters` | confirmed | Simulation |
| `0x479293` | `Ai_RingScanFull` | confirmed | Simulation |
| `0x479403` | `Ai_RingScanBuilt` | confirmed | Simulation |
| `0x47958c` | `Ai_RingScanBuiltPlain` | confirmed | Simulation |
| `0x4796f1` | `Ai_RingScanOwners` | confirmed | Simulation |
| `0x47978c` | `Ai_RingScanFinished` | confirmed | Simulation |
| `0x4798e0` | `Ai_RingScanFlag` | confirmed | Simulation |
| `0x479a9a` | `Ai_CopyCountersTo3` | confirmed | Simulation |
| `0x479abc` | `Ai_CopyCountersTo2` | confirmed | Simulation |
| `0x479ade` | `Ai_CopyCountersTo1` | confirmed | Simulation |
| `0x479cb2` | `Timer_GameEntry` | confirmed | Timing |
| `0x479cc0` | `Timer_Handler` | confirmed | Timing |
| `0x479e54` | `Sound_UpdateChannels` | inferred | Sound |
| `0x47a32d` | `Sound_Play` | confirmed | Sound |
| `0x47a4c3` | `Input_UpdatePointer` | inferred | Input |
| `0x47b19c` | `Gfx_BlitTextured` | confirmed | Game code band |
| `0x47b4f9` | `Gfx_BlitSpriteOverColor8` | confirmed | Game code band |
| `0x674048` | `Speed_Factor` | confirmed | Timing |
| `0x674824` | `StartScreen_SpriteList` | confirmed | Graphics images |
| `0x674923` | `Render_WaitingCarrierOffsets` | confirmed | Graphics images |
| `0x6749a3` | `Render_WaitingCarriers` | confirmed | Graphics images |
| `0x674a30` | `BuildSite_NeighborTiles` | inferred | Castle and build sites |
| `0x674adc` | `Road_GatherResultA` | confirmed | Roads |
| `0x674b04` | `Road_GatherResultB` | confirmed | Roads |
| `0x674b2c` | `Mission_Records` | confirmed | Program start and game flow |
| `0x67d608` | `Timer_RateHz` | confirmed | Timing |
| `0x67d614` | `Loca_FileTable` | inferred | Files and configuration |
| `0x6812ec` | `Archive_Base` | confirmed | Graphics archives |
| `0x6816d0` | `Palette_Current` | confirmed | Graphics images |
<!-- by-address:end -->

## Unexplored

The Ghidra project of the dump holds 7536 functions in `Siedler1.exe` and 513 of them in the game code
band, after `CreateMissingFunctions` and the index entries (`tools/GhidraDump/README.md`). A routine
reached only through a computed jump can still be missing, so 513 is a lower bound. The index also
names routines that are no function of the dump, such as the entries of a jump table. The count of the
named routines can therefore be higher than the count of the functions.

<!-- coverage:start -->
Coverage: the index names 617 routines of the 513 functions in the dump's game code band and lists 54 more without a name: 593 confirmed, 67 inferred, 11 unknown.
<!-- coverage:end -->

Open anchors:

- The layout of the fields of the item tables' items ([Item tables](item-tables.md#roles)).
- The terrain codes 0 to 15.
- The start-up routines without a role: `0x41e62e`, `0x420545`, `0x41e726`, `0x41f76b`, `0x420452`,
  `0x420fff`, `0x41f513`, `0x41f58b`, and the resource loaders called by
  `Game_InitSettings`.
- The panel handlers dispatched by `Panel_HandleClick` and `Panel_Update`.
