# 24. The computer opponent runs in the simulation and acts through commands

**Status:** Accepted

The computer opponent is part of the simulation. It runs in the phases the original gives the computer players, which are phases 33 to 48 of a game with a computer player.
It draws from the game's one random generator in the original's order.
It keeps its own state in the game state of its player. That state holds its goals' best sites, its counters, its thresholds, and its executor state.

What it decides to do to the game it sends as commands of its player. These are the same commands a person sends, and the game applies them through the same handlers in the same tick.
It writes its own bookkeeping itself: the census, the site lists, and the thresholds.
Where the original's opponent does something no command of a person does, the command set gains a command for it, with the address of the original's routine.
The opponent never changes the game on its own.

## Considered options

The decision weighed these options:

- A controller outside the simulation that reads the game state and sends commands from the host. The phase order stays.
  The opponent's random draws and its timing would leave the original's order, and the same seed and the same commands would no longer give the same game.
- An opponent that changes the game state directly, as the original's road commit and settings writes do. It is closest to
  the program's code. It adds a second way into the simulation beside the commands, which every rule and the history would have to know.

## Consequences

The decision has these consequences:

- A game with a computer player is replayed from its seed and the person's commands alone. The opponent's commands
  follow from the game state.
- The event history names each command the opponent sends, with its goal or task as the cause.
- A game with no computer player keeps its 33 phases, its random draws, and its digest.
- The opponent's state is game state. It enters the digest for a game that has a computer player. The save
  format of the free-play release has to carry it.
