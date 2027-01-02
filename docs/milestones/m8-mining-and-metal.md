# M8 Mining and metal: scope

Goal and done condition: [roadmap, M8](../roadmap.md#m8-mining-and-metal). Marks: [Leads](AGENTS.md#leads).

## Resources

- The resource layer of the map: known (Map tiles). The resource types 1 to 4 are gold ore, iron ore,
  coal, and stone ([Geologist](../rules/geologist.md)).
- `MapGen_CountResource1` and `Map_Resource1Total`: known.
- `0x444780`, `0x444954`: known. They count the knights a player can send against a node
  ([The attack](../rules/military-attack.md#the-count-of-knights)).

## Food and distribution

- The distribution settings (the words at player `+0x140` to `+0x15a`, the nine tool weights at `-0x80` to `-0x70`, and the four setup
  routines `0x445716` to `0x4457e6`) are known: [Distribution settings](../rules/distribution.md). The toolmaker's choice of tool by
  the weights, and the order of the weights' tools, are known: [Toolmaking](../rules/toolmaking.md).

## Open questions

- Every part of M8 is known. Nothing in the plan is open.
  - The miner's food, digging, depletion, output, and empty report: [Mining](../rules/mining.md).
  - The geologist's sending, search, test, signs, and return: [Geologist](../rules/geologist.md).
  - The smelters' requests, ranks, work, and output: [Smelting](../rules/smelting.md).
  - The toolmaker's requests, ranks, work, and pick: [Toolmaking](../rules/toolmaking.md).
  - The weaponsmith's requests, ranks, work, and the alternation of the sword and the shield: [Weaponsmithing](../rules/weaponsmithing.md).
  - The building types of the mines, the smelters, the toolmaker, and the weaponsmith: [Mining buildings](../rules/mining-buildings.md).
- The data at `+0xb0` is known. `0x41e8e0` loads entry 2 of the graphics archive there, the walk sequences that `0x43f537` reads
  ([Settlers](../rules/settlers.md#drawing-the-walk-leads)).
