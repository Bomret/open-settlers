# M12 Waterways: scope

Goal and done condition: [roadmap, M12](../roadmap.md#m12-waterways). Marks:
[Leads](AGENTS.md#leads).

The boat chain is ported: the boat builder and his boats ([The boat builder](../rules/boat-builder.md)), the water
road ([Roads](../rules/roads.md#water-roads)), the boatman ([Carriers](../rules/carriers.md#the-boatman)), and the
computer player's part ([Computer roads](../rules/computer-roads.md),
[Computer build task](../rules/computer-build.md)). This file keeps what stays open.

## Water roads of the computer player

- The engine runs the follow-up of a placed flag, `0x4655d4`, for the flags of the water road mode only. After a
  building's flag or a geologist's flag it does not run (**stand-in**,
  [Computer roads](../rules/computer-roads.md#the-follow-up-of-a-placed-flag)).
- The water test of the water road mode can admit a node that the road rules refuse. The original builds some of those
  roads, and the engine does not (**stand-in**, [Computer roads](../rules/computer-roads.md)).

## Unexplained in emulator runs

- A carrier that waits in state `0x42` holds words at 12 and 14 that differ from the engine's, first at the pass 137 of
  the boat builder's construction. `src/Adapters.Tests/` leaves that carrier out of `construction-boat-builder.txt`.
- Of two planks laid on the castle's flag in one pass, one reached the boat builder and the other went back to the
  castle. Planks laid on the boat builder's own flag went back to the castle.
