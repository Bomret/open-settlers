# Progress — slice 09 (#651)

base: 7bee2d475ae9f3f82d7e92004095e14284a9b962
dispatch: superdev:implementer
- start: slice 09, port storage branch of Building_Remove (0x4617fd) in Removal over StorageTable
- RED run 1: test file did not compile (SlotOf/IsFree on read-only lists); fixing helpers, then expect RED on behaviour
- verify: play/storehouse-takedown.play ran exit 0 (castle remove refused, storehouse razed, expect-gone store)
- decision: existing-tests survey (grep of the test tree on Removal/RemoveBuildingAt/storehouse take-down): SettlerSearchTests (storehouse taken down while a settler walks to it), RemovalTests (click class); nothing orphaned, nothing deleted.
- decision: the 0x4312ed storage-item loop clears the outstanding slots +0x3a..+0x3e; the engine holds none (slice 05 stand-in), so it has no counterpart; documented in docs/rules/storehouse.md and the ReleaseGoodsFor comment.
- decision: the original lowers the player's count of every freed settler's job; the engine holds only KnightsAt, so only knights lower a count (documented).

## Self-check — build
- Acceptance 1 (take-down, burn start, capture sweep, lost node match recording): "A storehouse taken down, burned, swept by a capture, and lost with its land each match the recording: stock, settlers escaping and freed, strength". Covered: StorehouseTakeDownTests.ARecordedTakeDownEscapesAndFreesTheSettlersAsTheOriginalDoes quotes down-store-few (6 settlers, none freed, str 7->7) and down-store-many (15 settlers, slots 33..35 freed, str 23->6) of storehouse-takedowns.txt; ATakenDownStorehouseLosesItsStockAndItsItem... (gold 3+2 off the total, item freed); AStorehouseThatFallsWithItsLandIs... (TakeDownLostNode); AStorehouseInTheSweepOfACapture... (HandOver radius 2). Wrong implementation rejected: freeing all settlers, or escaping all, fails the many row; skipping the knight weight fails 95/6.
  Job counts: only the knights' (KnightsAt) are held by the engine; the other jobs' counts are not ported (reported). The burn itself (the countdown) is the existing building burn, unchanged.
- Acceptance 2 (goods and settlers on the way go elsewhere): ReleaseGoodsFor (0x4312ed first two loops) already sends a ToStorage{Target} walker home and drops goods' destinations (slice 04, SettlerSearchTests.ASettlerSentToAStorehouseThatIsTakenDownOnTheWay...); the storage-item loop is without counterpart (no outstanding slots). Covered for what the engine holds.
- Acceptance 3 (new storehouse takes the freed item, holds nothing): ANewStorehouseThatTakesTheFreedItemHoldsNothingOfTheOldOne: same slot, Count(Log)=0, no waiting woodcutter, BuildingSlot -1. Wrong impl: leaving the item allocated fails (slot differs).
- Acceptance 4 (click offered on own storehouse, castle refused): TheClickOnAnOwnStorehouseIsOffered...: ClickClass 3 / CommandAt RemoveBuilding for 21,5; castle 0 / null. The made tables give the castle code class 0 (not 6), so the made-up test cannot tell the IsCastle guard from class 0; the guard stays unchanged. play/storehouse-takedown.play (exit 0): Remove on the castle at 6,10 leaves it; Remove on the storehouse at 10,10 razes it, count storehouse = 0, expect-gone store.
- Keeper: TheKeeperLosesTheStorageJobAndGoesHome (job CastleSettler -> Carrier, activity ClaimsHomeNode/SearchesHome); the recording shows 20:0.1C.
- Verify skill: followed (play run above), not observable: the burn's flames/drawing not inspected.
- Trace: runs of 19:22, 19:23, 19:25 failed before the commit (20:38+01:00 = 19:38Z); the green runs followed.
- implementer build: DONE_WITH_CONCERNS, 7bee2d47..797feed0
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
- src/Application.Tests/StorehouseTakeDownTests.cs:144-184 · `ARecordedTakeDownEscapesAndFreesTheSettlersAsTheOriginalDoes` quotes `down-store-few`/`down-store-many` for the freed/escaped split and the strength, but asserts none of the recording's job counts, although acceptance 1 names "job counts" and `storehouse-takedowns.txt:14-15` records them (`22=7` -> `22=6`, `25=2` -> gone). The test even seeds `KnightsAt` from the jobs and never reads it back, so a wrong or missing `KnightsAt` decrement passes the recorded test (only the made-up `TheFirstTwelve…` test pins it). · The acceptance's job-count comparison against the emulator is unbacked. · Assert `game.Players.KnightsAt[0][level]` after the take-down for each level against the recording's `down` line (down-store-many: level 0 from 4 to 3, level 3 from 2 to 0; down-store-few: unchanged), e.g. as an extra DataRow argument.

#### Minor (nice to have)
- src/Application.Tests/StorehouseTakeDownTests.cs:9-12 · The class comment names "the burn's start through the computer's take-down" as a covered way, but no test drives `Removal.TakeDown` (the computer's path); the burn/countdown after the take-down is never ticked either. · The comment over-claims coverage. All paths converge on `TakeBuildingDown`, so the risk is low. · Either add a one-line test through `game.Removal.TakeDown(building)` asserting the item is freed, or drop the claim from the comment.
- src/Application.Tests/StorehouseTakeDownTests.cs:202-233 · The lost-node and capture-sweep tests check only `IsDemolishing` and the freed item (the lost-node test adds one escaping knight); neither checks a freed settler, strength, or `Resource1Total`, and the sweep test uses only the storehouse owner's own player. · Acceptance 1 says each way matches the recording; the code is shared, so this is a thin pin. · Optionally reuse the `down-store-many` settler set in one of them.
- (range-level) No test in the slice drives a good whose destination is the storehouse's flag through the take-down (acceptance 2, "goods … go elsewhere"). The settler half is emulator-backed by slice 04 (`settler-searches.txt` `home-storehouse-taken-down-on-the-way`); the goods half rests on the generic `ReleaseGoodsFor` loop emulated for huts (`hut-flag-freed`). · ⚠️ cannot verify from diff that a storehouse-bound good behaves as the emulator shows; no storehouse recording holds one. · Optionally add a logic test with a good routed to the storehouse flag.

Docs: `docs/rules/storehouse.md:198-205` and `docs/rules/removal.md:133` state honestly that the outstanding slots (`+0x3a`..`+0x3e`), their `Good_CountLost`, and the `0x4312ed` storage-item loop have no engine counterpart, and that only the knights' job count is held. Matches the controller note. No finding.

Checked and sound: `FreeStorage` (src/Application/Removal.cs:982-1022) selects settlers on the building's node in `WaitsInCastle` (code 1) or `Leaving` (code 0xf) in slot order, first twelve to `ClaimsHomeNode` (0x1c), the rest freed; knight weight `1 << Level` off `Strength`; matches `storehouse-takedowns.txt:15` (freed 33,34,35; str 23 -> 6) and the rule at `storehouse.md:84-88`. Resource-1 deduction by `CountsAgainstResource1` agrees with item `+0x20`/`+0x22` = entries 13/14 (harness: word at 6 plus twice the entry) = codes 14/15. Iterating a precomputed ascending slot list while `SettlerTable.Free` trims trailing freed slots is safe (later listed slots are live and higher). The keeper (state 0x0C, `BuiltCastle`) is not caught by the state-1/15 filter and goes home through `SendWorkerHome`, as the recording shows (`20:0.1C`). Every `Removal` construction that runs a game passes `storages` (GameFactory, GameBench). Program-index row `0x461b22` already exists; no new routine named.

Recorded runs: final run at the tip 797feed0, tree clean, `StorehouseTakeDownTests` pass. Tests are non-tautological: removing `FreeStorage` fails every take-down test.

### Simplicity
Lean already. Ship.

### After reading the progress log
- Added: Minor, src/Application.Tests/StorehouseTakeDownTests.cs:66-75 · the log (line 17) concedes the made-up tables give the castle's object class 0, so `TheClickOnAnOwnStorehouseIsOfferedAndTheClickOnTheCastleRefused` cannot tell the `IsCastle` guard (Removal.cs:150) from an unbuildable class; the castle-refused half of acceptance 4 is pinned only by the play run on the basic set. · Give the made-up castle code the castle class (IsCastle true) in the test's tables, or build the test on tables where the castle code is class 6.
- The self-check's acceptance-1 claim lists "job counts" as not ported for other jobs but does not notice the recorded test leaves the knights' counts unasserted; the Important finding stands.
- Verify skill: the self-check quotes a play-run observation (castle refused, storehouse razed, `expect-gone store`) for acceptance 1 (click way) and 4; consistent with `play/storehouse-takedown.play`. Acceptance 2 and 3 are not observable in the map view beyond what the unit tests show; the log records no observation for them, which is acceptable for acceptance 3 (pure state) and acceptance 2 (rests on slice 04's run).
- Dependency verification: no new dependency in the range.

### Verdict: specification ✅   |   quality: changes-needed
- slice-reviewer cycle 0: spec ✅ quality changes-needed, 1 Important, 4 Minor
dispatch: superdev:implementer
- mutation: KnightsAt decrement -=2 failed 3 tests (KnightsAt asserts incl. recorded many); restored
- mutation: ReleaseGoodsFor call removed failed 1 test (the storehouse-flag good test); restored
- mutation: IsCastle guard removed failed the click test (castle class 6 now); restored

Self-check — fix cycle 1
- F1 (Important, recorded test asserts no job counts): ARecordedTakeDown... now seeds KnightsAt from the line "start down" jobs (many: 22=7, 25=2; few: 22=3, 24=1) and asserts after (many: 22=6, 25=0; few unchanged). Wrong implementation rejected: KnightsAt decrement of 2 failed 3 tests incl. down-store-many (found 5, expected 6). Covered.
- F2: comment now names Removal.TakeDown; new test TheComputersTakeDownOfAStorehouseFreesItsItemAndItsSettlers. Covered.
- F3: sweep test asserts a freed settler (13th), freed knight, strength 10->6, KnightsAt 0, Resource1Total 50->48; lost-node asserts KnightsAt stays 1. Wrong impl rejected: the same decrement mutant.
- F4: AGoodBoundForTheStorehousesFlag... lays a log on flag 20,6 bound for the storehouse flag; asserts Destination null. Removing ReleaseGoodsFor in TakeBuildingDown failed it (found 3).
- F5: made-up tables carry objectSizes [0,3,4,5,6] (castle code 4 = class 6). Removing the IsCastle guard failed the click test (found 3).
- F6: program-index row 0x4617fd now states the storage branch; rows 0x461b22, 0x4312ed, 0x44b6e6, 0x4615cf, 0x462c8d checked and correct. No datum for the cap 12 (immediate in code). mise run index equivalent run (program_index.py with the shared re-local/dump) changed no generated section.
- Trace: increments here are test-gap/doc fixes over working behavior; no RED-first for them (mutation evidence above).
- implementer fix 1: DONE, 797feed0..c351eae1
dispatch: superdev:slice-reviewer

## Review — cycle 1

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
None.

#### Minor (nice to have)
- src/Application.Tests/StorehouseTakeDownTests.cs:21-22 · The new comment names the object classes "the storehouse (code 2) 4, the large hut 5", but the made-up tables give the storehouse the large size (ConstructionTables.cs:141), and `BuildingPlacement.cs:179` writes `MapObject.LargeHut` (code 3) for a large building, so the storehouse stands on code 3, class 5. `docs/rules/storehouse.md` (the click bullet) says the same ("an object code 3 building, class 5"). · The comment contradicts the docs and the code it describes; a reader tracing the click class follows the wrong code. · Write "the flag 3, the small hut (code 2) 4, the large hut and the storehouse (code 3) 5, and the castle (code 4) 6".
- src/Application.Tests/StorehouseTakeDownTests.cs:261 · The `because` text "the thirteenth settler of the node is freed" counts only the waiting settlers; with the keeper on the node (the recording's slot 20, and the docs' "the keeper is the first of them") the Jobless is the fourteenth settler of the node and the first freed one. · Misstates the escape count the test means to pin (twelve waiting plus the keeper escape). · Say "the thirteenth waiting settler, past the keeper and the twelve, is freed".

Checked and sound in the range: the recorded test's new knight counts match `storehouse-takedowns.txt` (down-store-few `22=3+24=1` before and after -> [3,0,1,0,0]; down-store-many `22=7+25=2` -> `22=6`, 25 gone -> [7,0,0,2,0] to [6,0,0,0,0]), and the strength arithmetic (23 - 1 - 8 - 8 = 6) agrees with the freed slots 33:22, 34:25, 35:25. The capture-sweep test now pins a freed settler, a freed level-2 knight (10 -> 6, KnightsAt[2] 1 -> 0), and Resource1Total 50 -> 48 for 2 gold. The new `TakeDown` test drives the computer's path. The new good test lays a log bound for the storehouse flag and asserts its destination cleared by `ReleaseGoodsFor`. `objectSizes` threads through `ConstructionTables.Tables` to `MadeProgram.MadeTables` (MadeProgram.cs:277-281), so the castle's code 4 now has class 6 and the click test reaches the `IsCastle` guard (Removal.cs:150). The program-index row `0x4617fd` now describes the storage branch (`0x462c8d`, `+0x20`/`+0x22`, `Table120_Free`, loop `0x461b22`) consistent with storehouse.md "The take-down"; the description is no generated section, and the rows `0x461b22` and `0x462c8d` stand.

Docs on the carry-out (controller note): `docs/rules/storehouse.md` (the take-down bullet) states as **Not ported** the outstanding slots `+0x3a`..`+0x3e` counted lost and their clearing by the last loop of `0x4312ed`, and that the engine's storage lays a handed-out good on its flag at once. Honest. No finding.

Recorded runs: the final run at the tip c351eae1, tree clean, passes `StorehouseTakeDownTests`, `RemovalTests`, `SettlerSearchTests`, `WalkHomeBehaviorTests`, `CarrierBehaviorTests`, `GoldenTests`, and `PlayScriptTests`. The new assertions are not tautological: each reads state the take-down writes against values from the recording or the made-up setup.

### After reading the progress log
- Earlier findings:
  - Important, recorded test asserts no job counts — closed (DataRow knightsBefore/knightsAfter from the "start down"/"down" lines, asserted per level; values match the recording).
  - Minor, comment over-claims the computer's take-down — closed (comment names `Removal.TakeDown`; test `TheComputersTakeDownOfAStorehouseFreesItsItemAndItsSettlers`).
  - Minor, lost-node and sweep tests thin — closed (sweep test pins freed settlers, strength, KnightsAt, Resource1Total; lost-node test pins KnightsAt).
  - Minor, no storehouse-bound good driven through the take-down — closed (`AGoodBoundForTheStorehousesFlagLosesItsDestinationWhenTheStorehouseIsTakenDown`). The emulator recording holds no such good; the test is a logic test over made-up tables, which the constraints allow.
  - Minor (added), click test cannot tell the IsCastle guard from class 0 — closed (`objectSizes` gives code 4 class 6; the log's guard-removal mutant fails the test).
  - Controller item 6, program-index rows — closed (row `0x4617fd` updated; generated sections unchanged, consistent with a description-only edit).
- Added: none.

### Verdict: specification ✅   |   quality: approved

- slice-reviewer cycle 1: spec ✅ quality approved, 2 Minor

## Open Minors

- src/Application.Tests/StorehouseTakeDownTests.cs:21-22 · The comment puts the storehouse on object code 2, class 4; it stands on code 3, class 5 (MapObject.LargeHut), as storehouse.md says. · Correct the comment.
- src/Application.Tests/StorehouseTakeDownTests.cs:261 · The because text calls the freed jobless settler the thirteenth of the node; counting the keeper he is the fourteenth. · Correct the text.
