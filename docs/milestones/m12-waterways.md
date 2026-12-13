# M12 Waterways: scope

Goal and done condition: [roadmap, M12](../roadmap.md#m12-waterways). Marks:
[Leads](AGENTS.md#leads).

The boat chain has four parts: the boat builder (building type 3, job 17), the boat as a good, the water road,
and the boatman (job 1). The engine ports none of them.

## The boat builder

- `Building_HandleBoatBuilder` (`0x42e429`): known.
- `0x43d475`: entry `0x11` of the job start table `0x43ca54`, the start routine of job 17. likely
- `Player_SetDefaults2` (`0x445752`) and the player word `+0x14a`: known
  ([Distribution settings](../rules/distribution.md#the-words)).

## The boat

- Good 9: inferred ([Food buildings](../rules/food-buildings.md)). `Road_RequestBoatman` takes one from a storage's
  count of it ([Castle](../rules/castle.md) gives the layout of the counts). No routine read so far puts it.

## Water roads

- `Road_Commit` (`0x444e68`) and the water test of a road's steps: known ([Roads](../rules/roads.md#water-roads)).
- The bit `+4` of a flag item's direction, clear for a water road: known
  ([Carriers](../rules/carriers.md#the-request)).

## The boatman

- `Road_RequestBoatman` (`0x42b4bc`): known, not ported.
- `0x4350f8`: known, not ported.
- Entry 1 of `0x43ca54` is `Settler_EnterStorage` (`0x43cd06`): job 1 has no start routine of its own. likely

## Open questions

- What the game does with a road that is land at one end and water at the other, which taking down a flag between
  a land road and a water road leaves ([Roads](../rules/roads.md#water-roads)).
- How the carriers' handover at a flag treats a water road ([Carriers](../rules/carriers.md)).
