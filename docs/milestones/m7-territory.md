# M7 Territory: scope

Goal and done condition: [roadmap, M7](../roadmap.md#m7-territory). Marks: [Leads](AGENTS.md#leads).

## Territory

- `Territory_Update` (`0x45e375`), its five passes (`0x45e44b`, `0x45e4ca`, `0x45eb4c`, `0x45ed5f`, `0x45f154`), and its
  callers: [program index](../rules/program-index.md#castle-and-build-sites), [Territory](../rules/territory.md). known
- The owner bits: the top three bits of tile byte 1 hold the owner as the player's number plus 4 (`BuildSite_Evaluate`,
  [Build sites](../rules/build-sites.md#the-node-state)). known
- The routines `0x444e68`, `0x44bd72`, `0x44a0aa`, `0x4454e7`, and `0x41f6a5` that an earlier survey listed here are road and
  build-site routines the program index already names (`0x44bd72` is `BuildSite_EvaluateBuilding`, `0x44a0aa` is
  `Deposit_MergeInto`). They hold no territory rule.

## Military buildings

- The three types, their tables, handlers, and the call that ends their construction: [Military buildings](../rules/military-buildings.md).
  known
- The request for a knight, the knight's arrival (`Knight_Start`, `0x43d6e9`), and the knights inside: [Military
  buildings](../rules/military-buildings.md#the-knights-arrival). known
- `0x43013b` is `Knight_ArriveAtFlag`, state `0x34`: the attack and reinforcement arrival of M9, not the walk of a requested
  knight ([Military buildings](../rules/military-buildings.md#the-attack-arrival-not-ported)). known
- `Building_Remove`'s military branch (`0x4617fd`): [Removal](../rules/removal.md#taking-a-military-building-down). known

## Knights

- The new-settlers timer makes knights from the swords and shields in a storage: known
  ([New settlers](../rules/new-settlers.md)).
