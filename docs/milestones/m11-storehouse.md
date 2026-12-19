# M11 Storehouse: scope

Goal and done condition: [roadmap, M11](../roadmap.md#m11-storehouse). Marks:
[Leads](AGENTS.md#leads). The rules the milestone recovered are in [Storehouse](../rules/storehouse.md), with
their addresses and the program index.

The game plays a storehouse on both content sets: `play/storehouse-game.play` (History Edition) and
`play/basic-storehouse-game.play` (basic set) run on `layouts/storehouse-game.jsonc`. Each builds a storehouse,
sets its switches, checks its stock and its waiting settlers, takes it down, and pins the digest of the run. The
History Edition script also takes the second party's castle. `src/Launch.Tests/StorehouseGameLayoutTests.cs` runs the
layout twice to one digest.

## Open

- The goods settler's carry-out and the outstanding slots `+0x3a` to `+0x3e` of a storage item are not ported. A storage
  that hands goods out lays them on its flag at once ([Storehouse](../rules/storehouse.md#the-switches-in-the-engine)). likely
- The player's evacuation order of goods (the player block's bytes from `+0x60`, changed by the panel's reset button
  `0x447e1c`) is a table value of each good, and the engine has no panel to change it.
- The tail of the storehouse's handler (`0x42edb9`) adds the item's word at `+0x22` to the owner's word `+0x180`, which the
  rule note marks inferred ([Storehouse](../rules/storehouse.md#the-first-turn)). likely
- The basic set's castle states no attack rule, so no attack captures a castle there, and a computer player of that set
  never attacks one. The capture is checked on the History Edition only.
- The computer opponent's attack on an empty castle of a person is pinned headless
  (`ComputerOpponentLayoutTests`) and has no play script. The capture play script takes a second party's castle by a
  person's attack command.
