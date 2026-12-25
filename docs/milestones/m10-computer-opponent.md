# M10 Computer opponent: scope

Goal and done condition: [roadmap, M10](../roadmap.md#m10-computer-opponent). Marks:
[Leads](AGENTS.md#leads).

This scope investigated the survey, the goal conditions and their shared factors, the ring searches, the placement check, the executor,
and the player statistics the phases run. The [program index](../rules/program-index.md) records the routines.

These rule notes state the rules:

- [Computer player](../rules/computer-player.md)
- [Computer survey](../rules/computer-survey.md)
- [Computer executor](../rules/computer-executor.md)
- [Computer build task](../rules/computer-build.md)
- [Computer attack](../rules/computer-attack.md)
- [Computer settings](../rules/computer-settings.md)
- [Computer roads](../rules/computer-roads.md)
- [Computer flag roads](../rules/computer-flag-roads.md)
- [Computer building review](../rules/computer-building-review.md)

The goals are the building types 1 to 24, where goal 24 is the castle. Goal 25 is the geologist, and the goals 26 to 34 are the attack goals ([Computer survey](../rules/computer-survey.md)).

The computer opponent plays `layouts/computer-opponent.jsonc` on both content sets with no command for player 1. It builds its economy, grows its
territory, and attacks player 0.
On the History Edition it attacks the castle, then the guard hut, and captures the hut (`play/computer-opponent.play`).
On the basic set it attacks the guard hut twice and captures it (`play/basic-computer-opponent.play`).
`src/Launch.Tests/ComputerOpponentLayoutTests.cs` runs both headless and pins one digest for each.

## Open

Open work, each stated by its rule note and the [program index](../rules/program-index.md):

- Where the attack task's target holds no finished military building, the original's scan jumps into the next goal's list and can take the map's first words as its entry, a defect. The engine starts the scan again from the goal's list, a stand-in under ADR 0026, and writes no map byte ([Computer attack](../rules/computer-attack.md#the-target)).
- The free-site road mode of the road search is not ported ([Computer roads](../rules/computer-roads.md#the-commit)).
- With a poor start stock the computer player runs out of planks and stops growing. `layouts/computer-opponent.jsonc` has a seed that draws the start stock level 28.
  With the seed `1234567812345678` in its place, which draws the level 2, the storage of player 1 holds no plank from the tick 20000 on for the basic set and from the
  tick 10000 on for the History Edition. Up to the tick 45000 the computer player then places no storehouse on either set. It launches no attack on the basic set, and one
  attack without a capture on the History Edition. The building review takes down each woodcutter's hut that has no tree in its search
  ([Computer building review](../rules/computer-building-review.md)). No further hut follows the last: the can-build check refuses while no builder waits and
  the castle holds no hammer ([Computer build task](../rules/computer-build.md#the-entry-0x469a7a)), and each builder stays at a site that waits for planks.
  The storage's slots stay empty and its keeper stays inside (`src/Launch.Tests/ComputerOpponentLayoutTests.cs`, on the basic set). It is open whether the original's computer player recovers from such a stock.
