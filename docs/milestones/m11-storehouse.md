# M11 Storehouse: scope

Goal and done condition: [roadmap, M11](../roadmap.md#m11-storehouse). Marks:
[Leads](AGENTS.md#leads). The rules the milestone recovered are in [Storehouse](../rules/storehouse.md), with
their addresses and the program index.

The game plays a storehouse on both content sets: `play/storehouse-game.play` (History Edition) and
`play/basic-storehouse-game.play` (basic set) run on `layouts/storehouse-game.jsonc`. Each builds a storehouse,
sets its switches in its panel, and checks its stock and its waiting settlers. Then it takes the storehouse down and pins the digest of the run.
Both scripts also take the second party's castle, and the second party's storehouse burns with the castle's land. `src/Launch.Tests/StorehouseGameLayoutTests.cs` runs the
layout twice to one digest.

## Open

- An emptying storage lays the goods it sends out on its flag at once. In the original, these goods take the outstanding slots
  `+0x3a` to `+0x3e` of the storage's item, and the keeper carries them out ([Storehouse](../rules/storehouse.md#the-switches-in-the-engine)). likely
- The player's evacuation order of goods (the player block's bytes from `+0x60`, changed by the panel's reset button
  `0x447e1c`) is a table value of each good, and the engine has no panel to change it.
- The tail of the storehouse's handler (`0x42edb9`) clears the link of the building's node where it names a settler that
  stands elsewhere. The rule note marks this inferred ([Storehouse](../rules/storehouse.md#the-first-turn)). likely
- The computer opponent's attack on an empty castle of a person is pinned headless
  (`ComputerOpponentLayoutTests`) and has no play script. The capture play script takes a second party's castle by a
  person's attack command.
