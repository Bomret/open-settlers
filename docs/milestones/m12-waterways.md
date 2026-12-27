# M12 Waterways: scope

Goal and done condition: [roadmap, M12](../roadmap.md#m12-waterways). Marks:
[Leads](AGENTS.md#leads).

The boat chain has four parts: the boat builder (building type 3, job 17), the boat as a good, the water road,
and the boatman (job 1). The engine ports the boat builder's house, its worker's start, and his work on a boat. It
ports the water road, the boatman's request, and his work on the road
([Carriers](../rules/carriers.md#the-boatman)).

## The boat builder

The site, the request for the worker, the worker's start, the rank of the request for planks, and the work on a boat are ported
([The boat builder](../rules/boat-builder.md)). The computer player builds the type as its goal 3
([Computer build task](../rules/computer-build.md)).

## The boat

- Good 9: inferred ([Food buildings](../rules/food-buildings.md)). `Road_RequestBoatman` takes one from a storage's
  count of it ([Castle](../rules/castle.md) gives the layout of the counts). The boat builder's work puts it
  ([The boat builder](../rules/boat-builder.md#the-work)).

## Water roads

- `Road_Commit` (`0x444e68`) and the water test of a road's steps: known ([Roads](../rules/roads.md#water-roads)).
- The bit `+4` of a flag item's direction, clear for a water road: known
  ([Carriers](../rules/carriers.md#the-request)).

## The boatman

- `Road_RequestBoatman` (`0x42b4bc`): known and ported.
- `0x4350f8` and `0x4349a0`: known and ported ([Carriers](../rules/carriers.md#a-road-that-goes)).
- Entry 1 of `0x43ca54` is `Settler_EnterStorage` (`0x43cd06`): job 1 has no start routine of its own. likely

## Open questions

- How the carriers' handover at a flag treats a water road ([Carriers](../rules/carriers.md)).
