# 30. A save holds the full game state

**Status:** Accepted

A save holds every value the simulation needs to go on, in the engine's own format. Loading restores that state, and
the game continues exactly as the saved one would have. The save names its format version and the rules of the content
set it was made with. The engine refuses a save whose version or rules differ. The game history stays out of a save, as it
stays out of every rule (INV-0007), so a loaded game starts a fresh one.

## Considered options

The decision weighed these options:

- Save the start of the game and its commands, and replay them on load. The file is small and needs no list of the
  state. Any corrected rule changes the replayed game, and loading a long game takes long.

## Consequences

The decision has these consequences:

- A new field of the simulation's state must join the save. A digest comparison alone does not show a missing field,
  because the digest leaves some state out.
- A new format version makes earlier saves unreadable.
