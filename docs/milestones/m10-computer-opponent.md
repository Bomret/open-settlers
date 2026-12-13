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
territory, and attacks player 0's guard hut. `play/computer-opponent.play` checks the History Edition run, `play/basic-computer-opponent.play` the basic set's,
and `src/Launch.Tests/ComputerOpponentLayoutTests.cs` runs both headless and pins one digest for each.

## Open

- **likely:** the word at player `+0x116` has no task that owns it: the placement and the fight move it, and only `0x42a7ac` reads it, so the engine does
  not decay it ([Computer executor](../rules/computer-executor.md)).
- **likely:** the attack task clears the first goal entry where the jump to a greater mark finds none (the node (0,0) in the engine, a stand-in); investigation #600.
- **likely:** the free-site road mode of the road search (`0x46f7cb`'s skip of 4 and `0x4655d4`) and the flag layer cap of 994 are not ported
  ([Computer roads](../rules/computer-roads.md)).
- **likely:** the storehouse's building review (the storage item's bits, the flag request bits, and `+0x1b2`) is not ported: the engine places no storehouse.
