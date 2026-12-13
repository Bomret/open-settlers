# M10 Computer opponent: scope

Goal and done condition: [roadmap, M10](../roadmap.md#m10-computer-opponent). Marks:
[Leads](AGENTS.md#leads).

The routines this scope investigated (the survey, the goal conditions and their shared factors, the ring searches, the placement check, the executor,
and the player statistics the phases run) are in the [program index](../rules/program-index.md), and the rule notes
[Computer player](../rules/computer-player.md), [Computer survey](../rules/computer-survey.md), [Computer executor](../rules/computer-executor.md),
[Computer build task](../rules/computer-build.md), [Computer attack](../rules/computer-attack.md), [Computer settings](../rules/computer-settings.md),
[Computer roads](../rules/computer-roads.md), [Computer flag roads](../rules/computer-flag-roads.md), and
[Computer building review](../rules/computer-building-review.md) state the rules. The goals are the building types 1 to 24 (goal 24 the castle), the
geologist (25), and the attack goals 26 to 34 ([Computer survey](../rules/computer-survey.md)).

The computer opponent plays `layouts/computer-opponent.jsonc` on both content sets with no command for player 1: it builds its economy, grows its
territory, and attacks player 0. On the History Edition it attacks the castle, then the guard hut, and captures the hut (`play/computer-opponent.play`); on the basic set it attacks
the guard hut twice and the hut holds (`play/basic-computer-opponent.play`),
and `src/Launch.Tests/ComputerOpponentLayoutTests.cs` runs both headless and pins one digest for each.

## Open

Open work, each stated by its rule note and the [program index](../rules/program-index.md) except the under-attack flag, which no rule note states:

- The refill of the threshold word from player `+0x116` is not ported ([Computer executor](../rules/computer-executor.md#the-threshold-decay)); investigation #598.
- The attack task clears the first goal entry where the jump to a greater mark finds none: the engine clears the node (0,0), a stand-in ([Computer attack](../rules/computer-attack.md)); investigation #600.
- The handler that clears a military building's under-attack flag after an attack ends is not ported; investigation #602. No rule note states it.
- The free-site road mode of the road search is not ported ([Computer roads](../rules/computer-roads.md#the-commit)).
- The storehouse's building review is not ported, so the engine places no storehouse ([Computer building review](../rules/computer-building-review.md)).
