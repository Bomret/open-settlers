# Slice 01 — M11 01: One ordered table of storage items (#647)

dispatch: superdev:implementer

- start: slice 01, one ordered StorageTable (items by slot, first-free allocate, free reuse); castle bit+node move to PlayerBlocks; CastleStock becomes StorageItem; waiting lists written to the item the activity names.
- decision: StorageTable.Of(player) returns the player's first item, else an empty item outside the table (keeps pre-castle reads at 0); slot limit +0x264 / count +0x266 settled in docs (Table120 capacity unbounded in engine until the storehouse slice).
- decision: tests keep the old call shapes through extension members in Application.Testing/GameStorage.cs (Game.CastleStock, StorageOf, ...); the production Game no longer has them.
- failed run (files run): ComputerOpponentLayoutTests basic digest and TwoPlayerLayoutTests digest changed (expected: player 1's castle takes item slot 1, settlers encode it); ComputerMainPassTests has waiting settlers with no item. Next: confirm the digests return to the old pins with the slot forced to 0 (temporary), then re-pin; give the test an item.

## Self-check — build
- AC1 (every search gives its result; one-player digests unchanged; changed multi-player digests re-pinned with the slot as reason): covered. Quote: "a game with one player keeps every golden digest" — the 6396-test file run is green apart from the re-pins; with SettlerEncoder's Storage forced to 0 the two-player digests returned to their old pins (temporary check, reverted), so the slot is the only cause. Re-pinned: ComputerOpponentLayoutTests (basic 0x1247fed582e663d7, History Edition 0x820dbe2c53d2c7ae), TwoPlayerLayoutTests (18090597482845423060), play/basic-computer-opponent.play, play/computer-opponent.play. Wrong implementation rejected: encoding slot 0 for all keeps the old pin and fails these tests.
- AC2 (allocate, free, allocate): covered. StorageTableTests.AFreedSlotIsTakenAgainByTheNextItemAndHoldsNoWaitingSettler: new item slot 1, Waiting(Woodcutter)=0. Wrong implementation rejected: appending a new slot, or reusing the old item object.
- AC3 (waiting settler in the item its activity names): covered. StorageTableTests.AWaitingSettlerIsListedInTheItemItsActivityNamesAndNotInThePlayersFirstItem: Storages[1] lists it, Storages[0] does not. Wrong implementation rejected: writing to Storages.Of(player).
- AC4 (castle bit readers; no test of a storage's castle record): covered. StorageItem has no Castle; grep for ".Castle is null/not null" on storages finds none; readers (GameFactory x3, BuildingPlacement, PlaceCastleHandler, PlaceFlagHandler, RoadPlanner, SendGeologistHandler, SetSettingHandler, CastleRoster, MapView markers/ObjectDraws, MapViewControl) read PlayerBlocks.HasCastle/CastleOf. Wrong implementation rejected: the build fails on any remaining item.Castle.
- Not changed (spec names them, no behaviour change here): EmergencyCheck, KnightRules, AttackTask read no storage castle record (checked by grep: no hit).
- Run trace: mechanical slice, no per-increment RED confirmation required.
- implementer: DONE_WITH_CONCERNS, merged 31156c05..1283e4b7 (no review: mechanical)
