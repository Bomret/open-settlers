## 01 — storage table (#647)

- `StorageItem` (`src/Application/StorageItem.cs`, was `CastleStock`): `Player`, `Slot`, `BuildingSlot`, `FlagSlot`, `Anchor(building, flag)`, `LeavingCount`, `JoblessCount` (no reader yet), `Waiting(job)`, internal `Entry(job)`, `Stock`, `Count`/`Add`/`Take`, `Place(IReadOnlyDictionary<Good,int>)`. No `Castle`. Ctor `(catalog, player = 0, slot = -1)`.
- `StorageTable` (`src/Application/StorageTable.cs`): `Count`, `NextSlot`, `this[slot]` (throws for a free slot), `IsUsed(slot)`, `Allocate(player)`, `Free(slot)`, `All` (slot order), `OfPlayer(player)`, `Of(player)` (first item, or an empty item outside the table when none). The engine's table has no size limit yet: `+0x264` is the slot limit, `+0x266` the in-use high-water mark (`docs/rules/item-tables.md`); slice 03 needs the limit for "table full".
- `Game.Storages` (public `StorageTable`).
- `PlayerBlocks.HasCastle(player)`, `CastleOf(player)` (nullable `Castle`), `PlaceCastle(player, castle)` — the castle bit and node.
- Ctor changes: `PlaceCastleHandler(…, PlayerBlocks players, supplies?)`; `PlaceFlagHandler`, `SendGeologistHandler` take `PlayerBlocks`; `BuildingPlacement` has no `storages`; `RoadPlanner(tables, map, players, player)`; `SettlerSupply`/`SettlerSupplies` take the table and a player number.
- `CastleRoster.Idle`/`KnightIdle` write to `storages[waits.Storage]`. `ReleaseDefender`, `CreateCastleSettlers`, `SettlerSupply.MakeSettler`, `WalkHomeBehavior.EnterStorage`, `Game.StandKnight` set `WaitsInCastle.Storage` to the player's first item's slot. `Take`, `CastleSettler`, `RequestWorker`/`RequestKnight`/`RequestGeologist`, and the distribution still read `Of(player)`; the storehouse slices switch them to searches over `OfPlayer`/`All`.
- `GameDigest` reads `Storages.Of(p)` and `Players.CastleOf(p)`; a waiting settler's storage byte is its item's slot.
- Test helpers: `src/Application.Testing/GameStorage.cs` extension members `CastleStock`, `StorageOf`, `LeavingCountOf`, `WaitingSlotOf`, `CastleLeavingCount`, `CastleWaitingSlot` read `Storages.Of(p)`.

## 02 — emulator storehouses (#653)

- Scenario settings after the command text: `#stores=HEAD/STOCK/WAITING/SWITCHES;...` (HEAD `X,Y,PLAYER` stands a new storehouse through `0x42ecc7` + `0x43cbac`; `@X,Y` gives an existing building an item through `0x45dd1c`) and `#slots=N` (table limit; `#slots=1` = table full). Applied by the `startWorld` verbs (capture, supply, gold, remove, goods, worker, wood, carrier, home, mission, attack, fight, …); census, settings, recruit, review, needs, distribute get the item alone (slot 26 on, no keeper/flag/settlers). The `searchWorld` verbs, `entry`, and `cycle` drop them (queued Minor). README "The scenario settings"; `EmulateMapStart.java` header.
- `capture` options: attackers `-` = none; `down@PASS=X/Y` runs `Building_Remove`; `end` runs to the burning slot's release. Lines `start down`, `down` (freed with weight, escaped), `burned`.
- `goods`/`worker` with building type 10 print `sh=`/`sl=`.
- Recordings: `src/Adapters.Tests/storehouse-stands.txt` (stands, site-keeper, site-table-full), `src/Adapters.Tests/storehouse-takedowns.txt`, `capture-castle` in `military-capture.txt` (re-recorded to the end of the burn).
- Rule facts (`docs/rules/storehouse.md`): item byte 0 owner, byte 1 switches, word 2 flag slot, word 4 building slot, stock at 6+2·good, waiting list heads `+0x42+2·job`, `+0x40` jobless count, `+0x4a` leaving count. Keeper = a job-0 carrier made job 4, state 0xC, timer 0x3F; sets flag `+0x42=0xC0`, `+0x44=0x80`. First turn allocates (full table: retries every turn); later turns request job 0, then job 21. Byte 1 bit 3 + `+0x4a` < 3 makes a waiting settler leave; bits 1 and 3 stop job-21 requests; bits 0 and 2 unknown. Take-down: the first 12 settlers in state 1/0xF escape (0x1C), the rest are freed; the keeper leaves on top through the worker branch; a freed knight takes `1<<level` off strength, a non-knight 0. The castle bit stays set after the burn.

## 03 — storehouse built (#658)

- `StorageTable.Limit` (default unlimited; only tests set it), `StorageTable.IsFull`, `StorageTable.OfBuilding(buildingSlot)`; `Allocate` gives the new item a zero stock.
- `Flag.IsStorage`; `FlagEncoder.StorageMark(Flag)` → `(byte At42, byte At44)` (0xC0/0x80 marked).
- `Building.Asked` (`src/Domain/Building.cs`): the slot the last worker request picked; set in `CastleRoster.RequestWorker` and `WalkBehavior.StandWorkerInHut`. `WalkBehavior.Enter` for a storage takes the entrant as worker only when `coming && Asked == slot` (stand-in). Any new path that sets `WorkerOnTheWay` must set `Asked` too.
- `CastleRoster.HandleStorehouse` (first turn allocates and anchors, then returns before the tail, `0x42ed8d`; later turns request the keeper, then run the tail), `CastleRoster.Tail` (every storage, the castle included: the `+0x160` jobless countdown → job-21 request, the item's gold add, the node-link clear; returns for a storage building with no anchored item), `CastleRoster.KeeperRequest` (public static, a carrier with no tool). `+0x174` (castle's repeated knight request) and `+0x160` are two counters; `+0x174` stays unported.
- `PlayerBlocks.JoblessCountdown`, `JoblessCountdownStart` (5).
- `CarrierRules : JobRules<Carrier>`, `Start` = the keeper routine `0x43cbac` (job 4, state 12, timer 0x3F, flag marked).
- `CarrierBehavior`'s `addToStock` takes the building slot and fires for any `IsStorage` building; `GameFactory` stocks into `storages.OfBuilding(slot)`. `CarrierRig.StockedAt` (testing).
- Basic set: `buildings.jsonc` key `storage` (optional bool), entry `storehouse`, `OpenSettlersSource.StorehouseKey`; tie ranks from 9 up renumbered +1. History Edition sprites: scaffold 193, finished 192 (`ObjectSprites`).
- `BuildGoals` excludes the storehouse (computer never places one; slice 11).
- Recording test `StorehouseStandsTests` (Install category) replays `site-keeper` and `site-table-full`.

## 06 — new settlers and totals (#657)

- `SettlerSupply`/`SettlerSupplies` ctors take `BuildingTable` after `StorageTable`; private `Pick(knightTry)` ports 0x44333d (slot order, skip barred, first with +0x40 == 0 else fewest; knight try needs sword+shield, falls back without; knight made only where both goods are). No storage → no settler.
- `StorageItem.BarsNewSettlers` (bool, public set; item byte 1 bit 2 = no new settlers, confirmed by `split-barred`). Slice 07 may map the settler switch onto it.
- `StorageItem.JoblessCount` is a `ushort` with a public setter (INV-0012 reason in its doc). Writers in 06: `SettlerSupply` (+1, knight −1), `CastleRoster` castle first settlers (castle starts at 5), `PostDefender` (0x42e7e0, −1), `RecruitHandler` (−1). Slice 04 adds the request-side −1s and 0x43cc5f's +1.
- `PlayerBlocks.JoblessCountdownStart = 5` in 06; slice 04 starts the countdown at 0 (the original) — reconcile at 04's merge.
- `Census.CountStock` sums every item of the player; `SettingsTask(..., Func<int, IEnumerable<StorageItem>> storagesOf, ...)` one summary per storage (counts waiting jobless settlers, `simplicity:`); `RecruitHandler` works on the item named by `WaitsInCastle.Storage`; `EmergencyCheck` reads the castle's item only (as 0x108 names it; freed-castle edge is a departure).
- Harness: `supply` prints ` st=SLOT:SWORDS,SHIELDS,JOBLESS/...` under `#stores`; `warn` takes `#stores`. Recordings: `storehouse-supply.txt` (replayed by `StorehouseSupplyRecordingTests`), `emergency-program.txt` `warn-storehouse-*`, `military-gold.txt` `gold-storehouse`.
- Play script: `play/basic-storehouse-split.play`.

## 05 — goods over storages (#655)

- `GoodsTransport(movement, flags, roads, history, buildings?)`; `FlagRequestSearch.Race(flags, roads, List<int> starts, GoodClass, floor)` is the shared race (returns each start's found flag, -1 none); `Find` = one-start `Race`. `StorageDistribution` hands out over all storages (best rank per storage, last-listed first, first search to reach a flag labels it).
- `PlaceCastleHandler` sets `Flag.IsStorage`; `FlagEncoder.StorageMark` doc names 0x442704.
- Stand-in: a storage lays the handed-out good at once; the original's goods settler (job 4, states 11/12) carries it out and frees the outstanding slots +0x3a/+0x3b — a later slice of this feature.
- Recordings: `src/Adapters.Tests/storage-searches.txt` (`StorageSearchTests`), incl. `sites-both`, `surplus-storehouse`. Layout `layouts/storehouse-goods.jsonc`, play `play/storehouse-goods.play`.

## 04 — settlers over storages (#648)

- `StorageSearch(flags, roads, storages)`: `Find` (first holder in search order, else first maker + 7 generations, +0x10a), `Pick` (walk home, nearest storage flag or -1), `Reaches(starts, landOnly)`; `StorageAt` private.
- `CastleRoster`: `RequestWorker/RequestKnight/RequestGeologist/TakeWorker` over every storage; `RequestJobless` (job 21 from a storage with +0x40 > 4, mode 0xfe); `JoblessWithTools(player, tool, secondTool)` → slot or -1; `HasTool/TakeTool/Take` take the settler's slot and its item. `ICastleRoster.TakeCarrier`, `ICastleRoster.ReachesStorage(start, far)`.
- `Errand.ToStorage.Target` (int?): the kept pick (null before the first flag). `Removal.ReleaseGoodsFor` (0x4312ed) sends a `ToStorage { Target }` walker home where its flag is released.
- `StorageTable.OfFlag`; `StorageItem.ClearWaiting(Job)` public. `PlayerBlocks.JoblessCountdown` starts at 0 (the original); restarts at `JoblessCountdownStart` = 5.
- `GoodsTransport` and `WalkHomeBehavior` ctors as merged: `(movement, flags, roads, history, buildings?)`, `(movement, storages, flags, roads, history, draws)`.
- Harness: `home` `#down=PASS@X,Y;...`; `worker` SET field after PUTS `lw@PASS,JOB,VALUE`; `worker` lists `it<k>=`, `cd=`; `home` lists `w=`. Removal-family lines list `st1=`..`st7=` (05). Recordings: `src/Adapters.Tests/settler-searches.txt` (`SettlerSearchRecordingTests`, 25 scenarios).

## 09 — storehouse taken down (#651)

- `Removal(..., StorageTable? storages = null)`; private `FreeStorage(Building)` ports 0x4617fd's storage branch, called from `TakeBuildingDown` before the worker branch (click, `TakeDown`, `HandOver` sweep, `TakeDownLostNode`): gold and gold ore off `Map.Resource1Total`, item freed with its stock; settlers on the node in `WaitsInCastle`/`Leaving`, slot order: first 12 → `ClaimsHomeNode` (0x1c), the rest freed (knight: `Strength -= 1<<level`, `KnightsAt[level]--`; other jobs' counts not held); keeper sent home by `SendWorkerHome`.
- Remove click on an own storehouse is class 3 (`RemoveBuilding`); the castle stays refused (`IsCastle`).
- Not ported (carry-out feature after this scope): the outstanding slots +0x3a..+0x3e, their `Good_CountLost`, the 0x4312ed item loop over them.
- `ConstructionTables.Tables(..., objectSizes?)` test helper pass-through. Play `play/storehouse-takedown.play`.

## 07 — The storage switches (#650)
- `CommandKind.SetSwitch = 12`, `Command.Switch` (`StorageSwitch` Goods|Settlers), `Command.Mode` (`SwitchMode` Accept|Refuse|EmptyOut) in `src/Application/StorageSwitch.cs`; `SetSwitchHandler(…, Removal)` names the storage by its building's node.
- `StorageItem.GoodsSwitch`/`SettlersSwitch`; `BarsNewSettlers` is derived (settlers switch not accept).
- `Flag.AcceptsGoods` (+0x44 bit 7), `Flag.AcceptsSettlers` (+0x42 bit 7); `IsStorage = true` sets both.
- `GoodEntry.EvacuationRank`, `RuleTables.EvacuationRank(Good)` (HE: 0x445643; basic: priority).
- `Errand.ToWander`, `Activity.Wanders` (0x49), `WalkHomeBehavior.Wander`; settler mode 0xfd.
- `Removal.ReleaseCarrierGoods(int flag, Cause cause)` (0x4311e6 goods part).
- `EventType.SwitchSet`; play verb `set-switch <x> <y> goods|settlers accept|refuse|empty-out`; emulator click `u@x,y,A`; recording `storage-switches.txt`.

## 08 — The storage panel (#649)
- `ClickOutcome` (`src/MapView/ClickDecision.cs`): `Command?`, `StorageItem? Open`, `Nothing`; `ClickDecision.Decide` returns it.
- `StoragePanel` (`src/MapView/StoragePanel.cs`): `Stock`, `Switch`, `IsOpen` (false on a freed item, burning, or another owner), `Word`.
- `CastleReadout.Bar(Game)` sums player 0's storages in catalog order.
- The panel's box passes clicks through; only its buttons take one.

## 10 — The capture of a castle (#652)
- `PlayerBlocks.MoraleAdjustment[4]` (+0x15e), `CastleSettler[4]` (+0x16e, -1 for none), `FreedCastleItem[4]` (+0x108); `PlayerBlocks.InGame`/`Share` leave out players with `OutOfGame`.
- `Removal.TakeDown(Building)` is also the castle capture; `Game.TakeCastleDown(int player)` is a test seam.
- `AttackLaunch.RuleOf` reads the castle's occupied bit as `AtWork`; TestCatalog castle `Attack = { Reach = 32, Offer = 20 }`.
- `GameFactory.Create(..., IRandomDraws? draws = null)`; `Setups.ReplayWithTwoPlayersOutOfGame()`.
- Harness: `remove` click `x@X,Y[,1]`; `supply` HUTS part and `#down=PASS@X,Y`; capture verb options `rng` (`down rng=`) and `ground` (`down heights=`, `down objects=`); the capture sets `+0xdc` to 0x41e615.
- Fixtures `castle-falls-owner-places`, `castle-down-serves`, `capture-castle-worker`; play `play/castle-falls.play` with `layouts/castle-falls.jsonc`.

## 11 — The computer opponent builds storehouses (#654)
- `BuildGoals.IsAvailable` admits goal 10 (the storehouse).
- `StorehouseReview` (public; ports 0x46b231 with thresholds 0x46b681, `+0x1b2`): `Handles(BuildingType)`, `Run(player, building, slot)`; `BuildingReview` requires it as its last constructor argument.
- `Spiral.ReviewOffsets` (265 entries); `GoodsTransport.FlagStorageSearch(int)` is internal.
- Harness verb `storereview:CURSOR:BUILDINGS:NODES:WORDS:STORE`; recording `src/Application.Tests/computer-review-storehouse.txt`; play `play/basic-computer-storehouse.play`.

## 12 (#656) — merged 5babd107
- Content format: the castle entry takes an optional `attack {reach, offer}` (offer 1–15); `StandInRules.CastleAttack : AttackRule?` becomes the castle's `BuildingEntry.Attack`. content/basic's castle states the stand-in {9, 12}.
- Play fields: a building with a storage item lists `stock:<good>` and `waiting`; `expect <alias>.stock:<good>`, `expect <alias>.waiting`.
- `layouts/storehouse-game.jsonc`; `play/storehouse-game.play`, `play/basic-storehouse-game.play`; `StorehouseGameLayoutTests`.
