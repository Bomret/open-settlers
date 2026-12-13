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
On the basic set it attacks the guard hut twice and the hut holds (`play/basic-computer-opponent.play`).
`src/Launch.Tests/ComputerOpponentLayoutTests.cs` runs both headless and pins one digest for each.

## Open

Open work, each stated by its rule note and the [program index](../rules/program-index.md):

- Where the attack task's target holds no finished military building, the original's scan jumps into the next goal's list and can take the map's first words as its entry, a defect. The engine starts the scan again from the goal's list, a stand-in under ADR 0026, and writes no map byte ([Computer attack](../rules/computer-attack.md#the-target)).
- The free-site road mode of the road search is not ported ([Computer roads](../rules/computer-roads.md#the-commit)).
- The storehouse's building review is not ported, so the engine places no storehouse ([Computer building review](../rules/computer-building-review.md)).
