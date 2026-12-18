# M11 Storehouse: scope

Goal and done condition: [roadmap, M11](../roadmap.md#m11-storehouse). Marks:
[Leads](AGENTS.md#leads).

The storehouse is the building type `0xa` ([Food buildings](../rules/food-buildings.md)). The engine knows it
as a storage in its catalog, and `BuildingPlacement.PlaceableOf` places it
([Build sites](../rules/build-sites.md)). The searches of a good with no request and the hand-out to the requests reach every storage of the player
([Storehouse](../rules/storehouse.md#the-searches)); the searches of settlers still reach the castle only.

## The building

- `0x42ecc7`: entry `0xa` of the handler table `0x42cd1d`, an entry of its own within the bounds of
  `Building_HandleCastle` (`0x42e7e0`). The instruction before it is an unconditional jump, and only the table reaches
  it. Whether it shares code of the castle's handler is open. likely
- The size table `0x42d307` and the needs table `0x449f18`: known.
- The door table `0x43c92b` and the second-figure mask `0x4a0400`: known ([Construction](../rules/construction.md)).

## The storage searches

The searches of the original look for the flag of any storage. `Flag_StorageSearch` and `Storage_HandOutGoods` reach every storage in the engine;
the others take only the castle today:

- `Building_RequestWorker` (`0x42be63`): known.
- `Road_RequestCarrier` (`0x42b455`): known.
- `Flag_StorageSearch` (`0x45d3ea`): known, ported over every storage.
- `Storage_Pick` (`0x45d09b`): known.
- `Storage_HandOutGoods` (`0x42965c`) and its three orders `0x42a313`, `0x42a35d`, `0x42a3a7`: known, ported over every storage.
- The branch of `Storage_HandOutGoods` for a storage with bit 1 of its second byte set: not ported
  ([Materials](../rules/construction-materials.md)). It may be the storehouse's "empty out" switch. guess

## Settlers in a storage

- `Settler_EnterStorage` (`0x43cd06`) and `Settler_WaitInStorage` (`0x438eeb`): known.
- `Settler_EnterStorageJob21` (`0x43cc5f`): known, not ported.
- `Settler_LeaveBuilding` (`0x43dd4a`): known.

## Open questions

- Where the original splits new settlers over the castle and the storehouses (manual, p. 58).
- Where the switches of a storehouse for goods and for settlers lie: accept, refuse, or empty out (manual,
  p. 76–77), which byte of the storage item holds them, and whether bit 1 of its second byte is one of them.
- What a storehouse loses when it burns or is captured, and which settlers escape (manual, p. 77).
- Whether the computer opponent places storehouses ([M10 scope](m10-computer-opponent.md)).
