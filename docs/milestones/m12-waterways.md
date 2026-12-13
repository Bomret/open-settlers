# M12 Waterways: scope

Goal and done condition: [roadmap, M12](../roadmap.md#m12-waterways). Marks:
[Leads](AGENTS.md#leads).

The boat chain has four parts: the boat builder (building type 3, job 17), the boat as a good, the water road,
and the boatman (job 1). The engine ports none of them.

## The boat builder

- `Building_HandleBoatBuilder` (`0x42e429`): known, entry 3 of the handler table `0x42cd1d`.
- `0x43d475`: entry `0x11` of the job start table `0x43ca54`, the start routine of job 17. likely
- `Player_SetDefaults2` (`0x445752`) and the player word `+0x14a`, the planks to the boat builder: known
  ([Distribution settings](../rules/distribution.md#the-words)).

## The boat

- Good 9, drawn as a boat hull: inferred ([Food buildings](../rules/food-buildings.md)). No routine read so far
  puts it or asks for it.
- `Road_RequestBoatman` reads the count at `+0x16` of the storage item. Its index row names good 8, which the goods
  table holds as the plank. Whether that count is the boats' count, and so whether the boatman takes a boat, is open.
  guess

## Water roads

- `Road_Commit` (`0x444e68`) and the water test of a road's steps: known ([Roads](../rules/roads.md#water-roads)).
  The rule is confirmed by reading and not run on a map with a water road.
- The bit `+4` of a flag item's direction, clear for a water road: known
  ([Carriers](../rules/carriers.md#the-request)).

## The boatman

- `Road_RequestBoatman` (`0x42b4bc`): known, not ported.
- `0x4350f8`: state `0x1a`, the boatman's: known, not ported.
- Entry 1 of `0x43ca54` is `Settler_EnterStorage` (`0x43cd06`): job 1 has no start routine of its own. likely

## Open questions

- Which flags a water road may join, and how the road mode of the original refuses a road that is land at one
  end and water at the other.
- How the carriers' handover at a flag treats a water road ([Carriers](../rules/carriers.md)).
