# M12 Waterways: scope

Goal and done condition: [roadmap, M12](../roadmap.md#m12-waterways). Marks:
[Leads](AGENTS.md#leads).

The boat chain is ported: the boat builder and his boats ([The boat builder](../rules/boat-builder.md)), the water
road ([Roads](../rules/roads.md#water-roads)), the boatman ([Carriers](../rules/carriers.md#the-boatman)), and the
computer player's part ([Computer roads](../rules/computer-roads.md),
[Computer build task](../rules/computer-build.md)). This file keeps what stays open.

## Water roads of the computer player

- The water test of the water road mode can admit a node that the road rules refuse, because the original's last water
  test reads the wrong byte and always passes. The original builds some of those roads, and the engine does not
  (**stand-in** under ADR 0026, [Computer roads](../rules/computer-roads.md#the-judgment-of-a-node)). How often it
  happens in a game is not measured.
