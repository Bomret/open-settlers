# 32. A player's commands apply in the order given

**Status:** Accepted

Amends [ADR 0020](0020-content-is-a-catalog-of-named-entries-and-the-original-s-codes-stay-at-its-edge.md): the tie
rank of a building type does not order the commands of one tick.

The command queue orders commands by tick, then by player, then by arrival. It merges none, so each command a player
gives applies, in the order given. The engine runs no tick during a pause
([ADR 0012](0012-the-engine-skips-the-originals-pause-work.md)), so all commands given in a pause wait for one tick.
None of them may be lost or reordered. The order between players comes from their numbers. The order in which the
commands of different players arrive therefore changes nothing, and the same seed and commands give the same game
(INV-0002).

## Considered options

The decision weighed this option, which was in force:

- Order the commands of one tick by their values, with the tie ranks for two building types, and merge commands that
  compare as equal. The order of arrival then changes nothing, even within one player's commands. Two different
  switches of one storage given in one tick merge into one, and a recruit command given twice recruits once. A
  player's commands can apply in another order than the one given, so each repeated press of a setting needs a tick of
  its own.

## Consequences

The decision has these consequences:

- The order in which one player gives the commands of one tick is part of the game's input. Another order can give
  another game.
- No rule reads the tie rank of a building type. Content sets still state it, the readers still require it, and the
  catalog still refuses two types with one rank.
- A double click within one tick gives two commands.
