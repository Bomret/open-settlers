# 27. Storages are one ordered table of storage items

**Status:** Accepted

The original keeps every storage of the game, the castles and the storehouses, as items of one table of fixed-size
records. A storehouse allocates its item when it is built, the split of new settlers walks the items in slot order
(`0x44333d`), and the take-down of a castle frees its item while the player's castle bit stays set
([The fight](../rules/military-fight.md), "The capture"). The engine holds the storages the same way: one ordered
table of storage items for all players, in which the castle is one item like any storehouse, and the castle bit is
state of the player apart from the castle's item. A rule that asks whether a player has a castle reads the castle bit,
and a rule that asks for a storage reads the table.

## Considered options

The decision weighed these options:

- Keep one castle stock per player and add a list of storehouses beside it. It changes fewer readers, but it cannot
  give the split of new settlers the original's slot order across the castle and the storehouses, and it cannot free
  the castle's storage while the player keeps the castle bit.
