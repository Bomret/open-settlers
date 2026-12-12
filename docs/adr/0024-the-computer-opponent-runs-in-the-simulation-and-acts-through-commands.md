# 24. The computer opponent runs in the simulation and acts through commands

**Status:** Accepted

The computer opponent is part of the simulation. It runs in the phases the original gives the computer players
(phases 33 to 48 of a game with a computer player), draws from the game's one random generator in the original's
order, and keeps its own state (its goals' best sites, its counters, its thresholds, its executor state) in the game
state of its player. What it decides to do to the game it sends as commands of its player, the same commands a person
sends, and the game applies them through the same handlers in the same tick. Its own bookkeeping (the census, the
site lists, the thresholds) it writes itself. Where the original's opponent does something no command of a person
does, the command set gains a command for it, with the address of the original's routine, rather than the opponent
changing the game on its own.

## Considered options

The decision weighed these options:

- A controller outside the simulation that reads the game state and sends commands from the host: no change to the
  phase order, but the opponent's random draws and its timing would leave the original's order, and the same seed
  and the same commands would no longer give the same game.
- An opponent that changes the game state directly, as the original's road commit and settings writes do: closest to
  the program's code, but a second way into the simulation beside the commands, which every rule and the history
  would have to know.

## Consequences

The decision has these consequences:

- A game with a computer player is replayed from its seed and the person's commands alone; the opponent's commands
  follow from the game state.
- The event history names each command the opponent sends, with its goal or task as the cause.
- A game with no computer player keeps its 33 phases, its random draws, and its digest.
- The opponent's state is game state: it enters the digest for a game that has a computer player, and the save
  format of the free-play release has to carry it.
