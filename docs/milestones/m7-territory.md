# M7 Territory: scope

Goal and done condition: [roadmap, M7](../roadmap.md#m7-territory). Marks: [Leads](AGENTS.md#leads).

## Territory

- `Territory_Update` (`0x45e375`, [program index](../rules/program-index.md#castle-and-build-sites)): claims the territory
  around a building and updates the border marks. likely
  - Its callers are the start-of-mission placement (`0x41f2d2`), the castle placement (`0x442704`), and `Building_Remove`
    (`0x4617fd`). The removal calls it for a military building only where the word at 10 of the item, the settler inside,
    is not 0, so an occupied one gives its territory back ([Removal](../rules/removal.md#taking-a-military-building-down)). known
  - It runs five passes over the tiles around the building: `0x45e44b`, `0x45e4ca`, `0x45eb4c`, `0x45ed5f`, and `0x45f154`. The
    second to last is called by `0x45eb4c`, which keeps each player's count of owned nodes (player `+0x112`) and takes down what
    stands on a node that loses its owner ([Removal](../rules/removal.md#the-take-down-of-a-lost-node)). known
- The owner bits: the top three bits of tile byte 1 hold the owner as the player's number plus 4 (`BuildSite_Evaluate`,
  [Build sites](../rules/build-sites.md#the-node-state)). known
- The routines `0x444e68`, `0x44bd72`, `0x44a0aa`, `0x4454e7`, and `0x41f6a5` that an earlier survey listed here are road and
  build-site routines the program index already names (`0x44bd72` is `BuildSite_EvaluateBuilding`, `0x44a0aa` is
  `Deposit_MergeInto`). They hold no territory rule.

## Military buildings

- The three types, their tables, handlers, and the call that ends their construction: [Military buildings](../rules/military-buildings.md).
  known
- The soldier handler range `0x43013b` to `0x4312ed`: a soldier's work at a military building, entry `0x34` of the settler jump
  table. The program index calls its entry inferred. likely
- `Building_Remove`'s military branch (`0x4617fd`, the type bytes `0x2c`, `0x54`, and `0x58`): takes the high nibble of item byte 9
  off the player word at `+0x4c`, runs `Territory_Update` for an occupied building, and sends the knights inside home
  ([Removal](../rules/removal.md#taking-a-military-building-down)). known

## Knights

- The new-settlers timer makes knights from the swords and shields in a storage: known
  ([New settlers](../rules/new-settlers.md)).

## Open questions

- How does a knight walk to a military building and occupy it? The soldier handler range above is the lead.
