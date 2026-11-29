# M7 Territory: scope

Goal and done condition: [roadmap, M7](../roadmap.md#m7-territory). Marks: [Leads](AGENTS.md#leads).

## Territory

- Owner bits: `0x444e68`, `0x44bd72`, and `0x44a0aa` compare the top three bits of tile byte 1 with a
  player number. The program index calls byte 1 the height, so either the bits hold the owner or the
  survey misread the layer. guess
- `0x444e68`: counts the tiles of one owner in a ring and maps the count to a level through
  `0x4454e7`. guess
- `0x4454e7`: maps a count to steps of 16 at thresholds from 4 to 24. guess
- `0x41e726` and `0x41f6a5`: build the spiral tables at `Map_SpiralTable` (known) and `+0xc4`, which
  bound the search radii. likely

## Knights

- The new-settlers timer makes knights from the swords and shields in a storage: known
  ([New settlers](../rules/new-settlers.md)).

## Open questions

- Where are the military buildings, and how does a knight walk to one and occupy it? No lead names them.
