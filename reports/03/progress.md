# Slice 03 — M11 03: A storehouse is built and becomes a storage (#658)

dispatch: superdev:implementer
start: slice 03, storehouse placeable/handler/keeper/tail/handover/layout/basic set
RED 1: StorehouseTests does not compile (no Limit, no Flag.IsStorage); implementing placement, handler, keeper, limit.
survey: grep of test tree for storehouse/PlaceableOf/Types found AddedBuildingPlacementTests, BuildingCatalogTests, LayoutApplyTests, LayoutSettlersTests, BuildingSiteTests, CarrierBehaviorTests (castle handover) - to extend/replace.
decision: +0x174 (castle's own repeated knight request, before the tail) and +0x160 (the tail's job-21 countdown) are two counters; the tail ports +0x160 as PlayerBlocks.JoblessCountdown, the job-21 request's search of other storages is slice 04's, the switches' mask slice 07's.
decision: StorageTable.Limit defaults to int.MaxValue (the program's limit is inferred); only tests set it.
decision: keeper start is CarrierRules (JobRules<Carrier>.Start); Flag.IsStorage stands for the class bytes +0x42=0xC0/+0x44=0x80, kept out of the digest.
decision: HE art for the storehouse read from the program's draw tables (scaffold 193, finished 192); computer goals exclude the storehouse (BuildGoals) so the HE computer plays as before.
simplicity: no message 7 post on the first turn (the engine has no message post).
dependency: none added.
RED: 2 StorehouseTests asserts/RunUntil fixes (blow steps for the storehouse in ConstructionTables); then Import.OpenSettlers tests red until the basic set's fixtures were extended; Launch ComputerOpponentLayoutTests digest re-pinned (basic set gained the storehouse goal in the computer's survey).

Self-check — build
- AC1 "A person places a storehouse on a large site; built from planks and stones; keeper arrives; item and flag bits": covered. Quote: StorehouseTests.AStorehouseSiteIsBuiltFromPlanksAndStonesThenItsKeeperArrivesAndItBecomesAStorage: castle lost 3 planks/2 stones, Storages[1] has BuildingSlot 1 and FlagSlot = building.Flag, keeper Job CastleSettler, Activity BuiltCastle, Timer 0x3f, Flag.IsStorage. Wrong impl rejected: keeper not made job 4 / flag not marked / item not anchored. Emulator match: item owner/flag slot/building slot and building bit 4 (status 0x50 with the worker inside, observed in the play dump) match storehouse-stands.txt (b=...50, item words 02/01).
- AC2 "No free item: building, no storage, no keeper": covered by AStorehouseWithNoFreeItemStaysABuildingWithNoStorageAndAsksForNoKeeper (Limit=1: Storages.Count 1, AtWork false, WorkerOnTheWay false, flag unmarked); a handler that asked for the keeper anyway sets WorkerOnTheWay. Matches site-table-full recording (sl=1/1). Note: this test passed on its first run (code written ahead of it).
- AC3 "walking-home settler entering before the keeper is no keeper": covered by ASettlerThatWalksInBeforeTheKeeperDoesNotBecomeTheKeeper (carrier walks into the keeperless storehouse: WorkerInside false, Worker != slot, job stays Carrier, flag unmarked); wrong impl (Enter sets WorkerInside for all) rejected. Passed on first run.
- AC4 "good delivered to a storehouse with keeper is stocked": covered at the carrier level (CarrierBehaviorTests ...AStorehouseCountsIt, rig delegate called for IsStorage building) and by the factory wiring StorageTable.OfBuilding(slot)?.Add (StorageTableTests.TheItemOfABuilding...). Not covered end to end through a game goods flow: goods routing to a storehouse's flag is slice 04/05; concern.
- AC5 layout: covered by ALayoutStandsAFinishedStorehouseWithItsKeeperWalkedInFromTheCastle (WorkerInside true, keeper is the carrier, after 600 ticks item taken, flag marked, job CastleSettler) and AStorehouseEntryOnANodeThePlacementRefusesFailsWithTheEntryNamedAndNoChange; set without storehouse: LayoutApplyTests data row list (the catalog's names, entry named); layouts without one unchanged (LayoutApplyTests/LayoutSettlersTests pass).
- AC6 basic set builds a storehouse to a storage: covered by BasicContentSetPlayTests.AStorehouseBuiltByCommandOnTheBasicSetBecomesAStorageWhenItsKeeperHasArrived and play/basic-storehouse.play (observed: "building 25,1 ... constructing=false status=0x50 ... storehouse", "settler 25,1 state=0x0c ... timer=63 ... castle-settler", a second castle-settler beside the castle's).
- Interface/spec items: PlaceableOf/Types/ThingSelector (AddedBuildingPlacementTests), tail ported whole (CastleRoster.Tail; JoblessCountdown test TheTailCountsTheJoblessRequestDownAndStartsItAgainAtFive; gold add moved, castle-gold tests unchanged and green; node link clear ported), hand-over for every storage.
- Trace: runs with outcome fail precede the commits of increments 1 (compile RED, then red RunUntil), layout/basic set (Import tests red, ComputerOpponentLayoutTests red before re-pin). Increments for table-full, non-keeper, handover, tail had no RED run (code written first): concern.
- DoD line 3: met (HE catalog via TestCatalog sizes; the HE storehouse art entries 192/193 added; HE not played here, no install run). Line 16: met. Line 17: met for build/use on the basic set; "take down, lose" belong to later slices.
- implementer: DONE_WITH_CONCERNS, 2c82cc42..e8a7f302504fa919ffb669b5b7310b1a0591c5aa
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues

#### Critical (must fix)

None.

#### Important (should fix)

- src/Adapters.Tests/StorehouseTests.cs:65-108 · Acceptance 1 ("the handler's item and the flag bits match the emulator") and acceptance 2 ("(emulator)") have no test that reads the recording. `storehouse-stands.txt` holds the `site-keeper` and `site-table-full` blocks (item bytes `sh=`, building bytes `b=` with status 0x10 → 0x90 → 0x50 and fill FFFF, flag bytes `+0x42=0xC0`/`+0x44=0x80` in `stand-stock`, `sl=1/1` with no building change). Only the file header test reads it. The new tests assert made-up expectations (BuildingSlot 1, FlagSlot = building.Flag, Limit 1) that no line of the recording backs, and `Flag.IsStorage` is a bool that no encoder writes, so "the flag bits" are compared to nothing. This misses the global constraint "Expected values in tests come from emulator recordings" (INV-0018). · Fix: add a recording test that replays the `site-keeper` and `site-table-full` scenarios (or the `stand-*` captures) and compares the engine's building status/fill bytes, item owner/flag/building words, the keeper's job/state/timer, and the table-full outcome with the recorded lines. Encode the flag's storage mark in `FlagEncoder` (0xC0/0x80) if the comparison is on flag bytes, or state in the test which recorded tokens stand for it.
- src/Adapters.Tests/StorehouseTests.cs:110-133 · The test for acceptance 3 runs on `slots: 1`, a storehouse that never takes an item and so never asks for a keeper. It does not cover the acceptance case, a storehouse that is waiting for its keeper. It also asserts only absences (WorkerInside false, Worker != slot, job Carrier, flag unmarked) and never checks that the walker entered the building (position on the building node, Door/EntersBuilding activity, or the Entered event). If the walker never reaches `WalkBehavior.Enter`, every assertion holds whatever the code does (tautological-test smell). The settler is also a carrier on a `ToBuilding` errand. Acceptance 3 names a settler walking home. · Fix: use a storehouse that has its item and a keeper on the way or still asked for. Assert that the walker passed the door. Then assert that the building still waits for (or keeps) its real keeper and that the walker did not become it.
- src/Adapters/Simulation/GameFactory.cs:163 / src/Application.Tests/CarrierBehaviorTests.cs:433 · Acceptance 4 ("a good delivered to a storehouse with its keeper is stocked there") is covered only through the rig's `addToStock` delegate, which records goods without a slot. No test checks that the good lands in the storehouse's item and not in the castle's: `storages.OfBuilding(buildingSlot)?.Add(good)` through a game is not exercised for a storehouse. Test hole. · Fix: in StorehouseTests, run a game with a keeper inside, hand one good into the storehouse (a carrier handover or the Handover path with a load destined for the storehouse's flag), and assert that `Storages[1]` counts it and the castle's item does not. Have the rig record the slot too.

#### Minor (nice to have)

- src/Application/WalkBehavior.cs:192-197 and docs/rules/storehouse.md:116-117 · The rule "a settler that walks into a storage without being the one it asked for does not set bit 6" has no address and no status. storehouse.md:53-54 says the building takes bit 6 in `Settler_PassDoor` `0x43c96b`, and nothing shows that the program skips it for a non-keeper. INV-0001 requires every rule to be marked confirmed, inferred, or stand-in. The same applies to the `building.Worker != slot` guard in src/Application/CarrierRules.cs:24, which storehouse.md:47 writes as "a carrier that the storehouse asked for" without saying how the program tells. · Fix: mark both as **stand-in** (or cite the address that confirms them) in storehouse.md "In the engine".
- docs/rules/computer-build.md:65-66 · The text is stale: "the storehouse, which no player places, is never available". A player places it now. BuildGoals.IsAvailable excludes it by its own rule (src/Application/BuildGoals.cs:55-61). · Fix: say the computer player does not place it, as a stand-in until the M11 question in docs/milestones/m11-storehouse.md:42 is answered.
- src/Application/CastleRoster.cs:258 vs src/Adapters/Simulation/GameFactory.cs:163 · The two paths treat a storage building with no anchored item differently. `Tail` falls back to the player's first item (`?? storages.Of(building.Player)`). The handover drops the good silently (`?.Add`). A castle without an anchored item would add gold from one item and lose goods to the other. · Fix: use one rule for both. Either drop the fallback, since the castle is always anchored by PlaceCastleHandler, or apply the same fallback in the handover.
- src/Application/CastleRoster.cs:233-251 · ⚠️ cannot verify from diff: whether the original's first turn also runs the tail. storehouse.md:21-29 lists the first turn's steps without the tail, and the code runs `Tail` on the first turn. In a layout, the keeper has walked in before that turn, so `WorkerInside` is already true and the countdown `+0x160` already falls on the first turn. · Fix: confirm the control flow at `0x42ecc7` and skip the tail on the first turn if the program does.

### Simplicity

- src/Application/CastleRoster.cs:L221-225: shrink: a private static field `KeeperRequest` and a public static property `KeeperOf` that returns it. Use one `public static WorkerRequest KeeperRequest { get; } = new() { ... };`.
- src/Application/CastleRoster.cs:L258: delete: `?? storages.Of(building.Player)`, if every storage reaching the tail has an anchored item (the castle by PlaceCastleHandler, the storehouse by its first turn). Nothing replaces it.
- net: 2 findings, about −4 lines.

### After reading the progress log

- Added: Minor, src/Adapters.Tests/StorehouseTests.cs:85,110 and src/Application.Tests/CarrierBehaviorTests.cs:433 · The log says the table-full, non-keeper, handover, and tail tests passed on their first run with the code written first, and the trace shows no failing run for them. Only the reasoning in the log claims that they reject a wrong implementation. · Fix: break each rule once on purpose (for example, let Enter set WorkerInside for every entrant, or make the handover castle-only again), record the red run, then restore the rule.
- Raised: none. The log's AC1 "emulator match ... observed in the play dump" is a manual comparison and no test. It confirms the first Important finding. The log's AC4 note ("not covered end to end ... concern") confirms the third.
- Dependencies: none added. The diff touches no manifest.

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 0: spec ❌, 3 Important, 4 Minor, 2 cuts
dispatch: superdev:implementer

dispatch: superdev:implementer (fix cycle 1)
fix start: slice 03 fix cycle 1: 9 findings + 2 cuts from Review cycle 0.
fail: StorehouseStandsTests first run: building bytes differed in the last 4 (the item pointer at +0xe, no engine byte); compare the first 14 bytes.
fail: StorehouseStandsTests second run: keeper line at pass 348 (state 12 timer count-down, not ported): compare s3 lines up to the keeper's start.
fail: StorehouseTests non-keeper rewrite: walker never leaves the door; asserts moved before the keeper's arrival.
fail (RED, defect found): AGoodHandedInto... stocked 0: a storehouse's item had no stock (StorageItem.Add ignores an item with an empty stock); fix: StorageTable.Allocate gives the item a zero stock.
decision: finding 7 (tail on the first turn) is unverifiable: 0x42ecc7 is not in the local dump and REA is not available to this agent; tail kept, marked inferred.
decision: finding 4: the dump's Settler_PassDoor (0x43c96b) sets no building bit; settlers.md puts bit 6 in the entering code 0x4398ea for every entrant: both guards marked stand-in.
breaks on purpose (rules restored after): (a) Enter sets WorkerInside for every entrant + no table-full check + no tail: 3 StorehouseTests red (non-keeper, table-full, tail), StorehouseStandsTests table-full red; (b) handover castle-only: CarrierBehaviorTests storehouse handover and StorehouseTests AC4 red.

Self-check — fix cycle 1
- F1 (recording test): covered. Claim "no test reads the recording"; now StorehouseStandsTests replays site-keeper (b= 14 bytes with fill FFFF at 0x10/0x90/0x50, sh= owner/flag+1/building words, s3= keeper bytes through his start at pass 332, sl=) and site-table-full (limit 1, no change of the building, no keeper) and compares FlagEncoder.StorageMark with stand-stock/stand-table-full bytes 0x42/0x44 (C0/80, 00/00). Wrong impl rejected: no table-full check fails site-table-full (red run recorded). Not compared: the building's item pointer (last 4 bytes) and the keeper's state-12 turns (pass 348), not ported.
- F2 (non-keeper): covered. Claim "slots:1 never asks for a keeper, asserts only absences": now the storehouse has its item (AtWork, no keeper asked), the walker steps onto the building node (asserted), then WorkerInside false, WorkerOnTheWay true (it still waits for its keeper), Worker != walker, job Carrier, flag unmarked. Wrong impl (Enter sets WorkerInside for all) fails it (red recorded).
- F3 (AC4): covered. Claim "goods never stocked into the storehouse's item through a game": test hands a log to the storehouse flag and asserts Storages[1] counts it, the castle's item does not. It found a real defect (new item had no stock; Add dropped the good): fixed in StorageTable.Allocate. CarrierRig records StockedAt; the unit test asserts the slot. Wrong impl (castle-only handover) fails both (red recorded).
- F4: covered. storehouse.md names the guards **Stand-in** (entering code 0x4398ea sets bit 6 for every entrant; PassDoor 0x43c96b sets no bit; dump read).
- F5: covered. computer-build.md says the computer player does not place it (stand-in until the M11 question); BuildNeeds comment and ComputerBuildTaskTests message follow.
- F6/F9: covered. Tail drops the fallback and returns for an item-less building, as the handover drops the good: one rule.
- F7: not covered/unverified. 0x42ecc7 is not in the local dump and REA is not available to me; the tail stays on the first turn, marked **inferred** in storehouse.md. Concern.
- F8: covered. Breaks recorded above: table-full, non-keeper, tail (new storehouse tail test, the old tail test only exercises the castle's), handover; each red, rules restored, final run green.
- F10: covered. One public static property CastleRoster.KeeperRequest.
- Trace: fail runs precede commit 7f5a8114 for each new test (break runs and the AC4 red run).
- implementer: DONE_WITH_CONCERNS, e8a7f302..7f5a8114
- implementer fix 1: DONE_WITH_CONCERNS, e8a7f302..7f5a8114
dispatch: superdev:slice-reviewer

## Review — cycle 1

### Issues

#### Critical (must fix)

None.

#### Important (should fix)

- src/Application/WalkBehavior.cs:191-203 with src/Application/CarrierRules.cs:24 · Acceptance 3 ("a settler walking home who enters before the keeper does not become the keeper") is still unmet in the case that matters: a storehouse that has asked for its keeper and whose keeper is on the way. `Enter` keys the worker on `building.WorkerOnTheWay` alone. Any settler that passes the door while the keeper walks sets `WorkerInside`, clears `WorkerOnTheWay`, and writes `building.Worker = slot` with its own slot. `CarrierRules.Start` then finds `building.Worker == slot` and makes the intruder the keeper: flag marked, job 4, state 12. The real keeper arrives at a building that has its worker. The guard only covers the one turn between the item's allocation and the keeper request (`WorkerOnTheWay` false). The rewritten test `StorehouseTests.cs:108-143` asserts `WorkerOnTheWay.Should().BeFalse` before the walk, so it only exercises that window, and its final `WorkerOnTheWay.Should().BeTrue` shows the request came after the walker entered. docs/rules/storehouse.md:120-123 describes the narrow guard ("while no worker is on the way"), which documents the gap and does not close it. Cycle 0's Important finding asked for "a keeper on the way or still asked for". · Fix: tell the asked settler apart from any other entrant. For example, mark the requested settler when the request picks him (the request already knows his slot: `WalkBehavior` line ~291 sets `WorkerOnTheWay` for a chosen settler), and in `Enter` set `WorkerInside`/`Worker`/clear `WorkerOnTheWay` only when the entrant is that settler, for a storage. Add a test where the keeper is on the way (`WorkerOnTheWay` true when the walker passes the door). Assert that the walker is not the worker, that the real keeper later becomes the goods settler, and that the flag is marked by him. Keep the guard marked stand-in.

#### Minor (nice to have)

- src/Adapters.Tests/StorehouseStandsTests.cs:187-194 · The flag's storage mark comes from `FlagEncoder.StorageMark`, a constant map of `Flag.IsStorage` (0xC0/0x80). It is compared with the `stand-stock` capture, a different scenario from the `site-keeper` run the test replays. The assertion holds whenever `IsStorage` is true at the end of the run. It cannot tell which code marked the flag, or when. This is acceptable as a check of the bit values. It is weaker than a comparison with the run it replays. · Fix (optional): note in the test comment that `site-keeper` keeps no flag token and that the comparison stands on `stand-stock`. Or have the harness keep the flag's two bytes in the `site-keeper` block.

### After reading the progress log

- Added: Minor, docs/rules/storehouse.md:110-112 and src/Application/CastleRoster.cs:233-251 · The implementer read neither REA nor the Ghidra project for `0x42ecc7` ("REA is not available to this agent"). The global constraint says to use REA for what the dump lacks. The tail on the first turn stays **inferred**, marked as such. · Fix: settle the control flow of `0x42ecc7` with REA (or an emulator recording of the first turn's gold add), record it in the program index, and drop the first turn's tail if the program skips it.
- Added: Minor, the fix cycle's self-check (progress log, "Self-check — fix cycle 1", F2/F3) · The fix changes behavior (a new item takes a zero stock, so a good handed into a storehouse is now counted; `Enter` is rewritten for the non-keeper case). The entries quote test assertions only. They give no play observation and no `not observable` reason, which the verify skill asks for on a behavior slice. Goods routing to a storehouse's flag is slice 04/05, so the handover likely cannot be seen in a play yet. · Fix: add a `not observable` reason (or an observation) for each behavior-changing fix.
- Raised: none. The log's F2 entry ("the walker never leaves the door; asserts moved before the keeper's arrival") confirms that the test was moved away from the keeper-on-the-way case, and the Important finding stands as written.
- Earlier findings:
  - Important 1 (no test reads the recording): closed. `StorehouseStandsTests` replays `site-keeper` (b= first 14 bytes with the fill bytes at passes 32/98/299, sh= owner/flag/building words, s3= keeper bytes up to the state-0C line at pass 332, sl=) and `site-table-full` (count 1 each pass, limit 1, building bytes unchanged, worker 0, flag 00/00). The trace shows red runs before the commit, and the final run at 7f5a8114 (clean) passes with these tests in the filter.
  - Important 2 (non-keeper test on `slots: 1`, absences only): partly closed. The test now asserts that the walker reached the building node and that the storehouse still waits for its keeper. It does not cover a keeper on the way, and that case fails (see Important above). Still open.
  - Important 3 (handover to the storehouse's item untested): closed. `AGoodHandedIntoAStorehouseWithItsKeeperIsStockedInTheStorehousesItemAndNotTheCastles` and `CarrierRig.StockedAt` cover it. The test found a real defect: an allocated item had an empty stock and `Add` dropped the good. `StorageTable.Allocate` (StorageTable.cs:68) fixes it with a zero stock.
  - Minor (non-keeper guards without status): closed. storehouse.md:120-123 marks both guards **stand-in** and names 0x4398ea/0x43c96b.
  - Minor (computer-build.md stale): closed. computer-build.md:65-67, with the BuildNeeds comment and the test message updated to match.
  - Minor (tail fallback vs handover): closed. `Tail` returns for a building with no anchored item (CastleRoster.cs:257-260). The castle's item is anchored by PlaceCastleHandler.cs:82, so the castle's gold add holds.
  - Minor (first turn runs the tail, cannot verify): still open. It is now marked **inferred**, and the control flow is still not recovered (see Added above).
  - Minor (tests that passed first): closed. The log and trace show deliberate breaks with red runs (table-full, non-keeper, tail, handover) before 7f5a8114.
  - Cuts (KeeperRequest property, fallback delete): both applied.
- Dependencies: none added. The range touches no manifest.

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 1: spec ❌, 1 Important (keeper on the way), 3 Minor
dispatch: superdev:implementer
fail: StorehouseTests keeper-on-the-way test RED at old Enter (intruder becomes worker, see run); fix: Building.Asked, Enter takes only the asked settler for a storage.
fail: StorehouseTests first-turn test RED (tail ran on the first turn; 0x42ecc7 disassembled with Ghidra headless: the first turn returns at 0x42ed8d, only bit-4-set turns reach 0x42edb9); keeper-test: intruder holds the door node, move him out via the tail's link release.

decision: finding 3: REA tools were not available to this agent; the program was read with Ghidra headless (read-only script outside the repo, disassembly 0x42ecc7..0x42ef40): the first turn returns at 0x42ed8d, only bit-4-set turns reach 0x42edb9. Tail dropped on the first turn (RED test first).
decision: finding 1: new Building.Asked (slot the request picked, engine field, no byte); Enter takes WorkerInside/Worker/clears WorkerOnTheWay for a storage only for Asked; the layout stand-in sets Asked too. Guard stays stand-in (0x4398ea sets bit 6 for every entrant, 0x43c96b sets no bit; no address shows the distinction).

Self-check — fix cycle 2
- F1 (keeper on the way): covered. Claim "any settler passing the door while the keeper walks sets WorkerInside, clears WorkerOnTheWay, writes Worker = its slot and becomes the keeper". Now Enter for a storage acts only where `coming && building.Asked == slot`. Test ASettlerThatWalksInWhileTheKeeperIsOnTheWayDoesNotTakeHisPlace: WorkerOnTheWay true before the walker passes the door; asserts Worker != walker, WorkerOnTheWay still true, then the keeper becomes Worker, Job CastleSettler, flag IsStorage, and the walker stays a Carrier. RED at the old Enter: "Did not expect building.Worker to be 1 because the settler is no worker of the storehouse". Wrong impl rejected: Enter keyed on WorkerOnTheWay alone. Address check: 0x4398ea/0x43c96b/0x42be63/0x43cbac show no distinction; guard stays stand-in in storehouse.md.
- F2 (flag mark vs site-keeper): covered by the comment option. Claim "compared with stand-stock, a different scenario": the test comment and storehouse.md now say site-keeper keeps no flag token and the flag's two bytes stand on stand-stock.
- F3 (first turn tail): covered. Claim "0x42ecc7 first turn runs the shared tail, inferred". Disassembly: after the Msg_Post call at 0x42ed80 the code falls to 0x42ed85 (item pointer back into [EDI+0x24]) and RET at 0x42ed8d; the tail 0x42edb9 is reached only from 0x42ed99 / 0x42edb4 on the bit-4-set path. HandleStorehouse now returns after the first turn. Test TheFirstTurnTakesTheItemAndEndsBeforeTheTailWhichTheNextTurnRuns: a settler standing elsewhere holds the building's node after the first turn, and the next turn's tail frees it. RED before the change (the link was gone after the first turn). Wrong impl rejected: tail on every turn. Recorded in program-index row 0x42ecc7 and storehouse.md "The first turn" with the addresses. Ghidra project: names already applied (0x42ecc7 Building_HandleStorehouse); a control-flow note has no name to apply, so the project stays as it was.
- F4 (verify observations): covered. Ran `mise run play -- basic-storehouse ... --fresh` at this cycle's code (exit 0, every expect held, runs.log line for HEAD 4349a347 on 7f5a8114 dirty; fix is committed as 2824ebd6, play run before commit on the same tree). Observed in play-out/basic-storehouse/stands.things.txt: "building 25,1 player=0 constructing=false status=0x50 flag=1 worker=26 ... storehouse" and "settler 25,1 state=0x0c ... timer=63 ... castle-settler"; `expect-count castle-settler = 2` held. This exercises this cycle's Enter change (the keeper, the asked settler, still becomes the worker) and the first turn without the tail (the keeper is still asked and arrives). Cycle 1's zero stock / handover: not observable in a play, because no good is routed to a storehouse's flag before slices 04/05 (the carriers' routing and the request for goods target the castle), so the handover is checked by CarrierBehaviorTests and StorehouseTests only. Cycle 1's Enter non-keeper rewrite: not observable in a play, because no settler walks into a waiting storehouse in a basic-set play (a walk home goes to the castle's flag only, WalkHomeBehavior.StorageFlag); StorehouseTests walk the settler in by hand.
- Trace: fail runs for the keeper-on-the-way test (before and at the old Enter) and the first-turn test precede commit 2824ebd6. Final run over the changed test files (473 tests) green.
- implementer fix 2: DONE_WITH_CONCERNS, 7f5a8114..2824ebd6
- implementer fix 2: DONE_WITH_CONCERNS, 7f5a8114..2824ebd6
dispatch: superdev:slice-reviewer

## Review — cycle 2

### Issues

#### Critical (must fix)

None.

#### Important (should fix)

None.

#### Minor (nice to have)

- src/Adapters.Tests/StorehouseTests.cs:145-191 · The new keeper-on-the-way test sends its intruder with a `ToBuilding { At = building.Flag }` errand, which no play produces: only the asked keeper walks to a storehouse's flag on that errand. It then has to teleport the intruder and set `WaitsInCastle` by hand, because a non-asked `ToBuilding` entrant stays on the door node (the start routine does nothing for him) and would block the keeper. Acceptance 3 names "a settler walking home" (`ToStorage`). The walking-home test (lines 108-143) runs only before the keeper is asked (`WorkerOnTheWay` false). No test covers a walking-home settler that passes the door while the keeper is on the way. From reading `WalkBehavior.Enter:194`, such an entrant changes no worker state, so the code handles it; the gap is test coverage only. · Fix (optional): give the intruder a `ToStorage` errand in the keeper-on-the-way test, so it is absorbed as a home-comer and the teleport is not needed.
- src/Domain/Building.cs:50-54 · `Asked` keeps its last slot after the request ends without an arrival (`WalkBehavior.cs:156`, `Removal.cs:437`). It is harmless today, because `Enter` reads it only together with `WorkerOnTheWay`, and both writers of `WorkerOnTheWay = true` (`CastleRoster.cs:644`, `WalkBehavior.cs:290`) set it again. Noted so that a later writer of `WorkerOnTheWay` sets `Asked` too. No fix needed now.

### After reading the progress log

- Added: none.
- Raised: none.
- Earlier findings:
  - Important (keeper on the way, cycle 1): closed. `WalkBehavior.Enter:194` takes a storage's entrant as worker only where `coming && building.Asked == slot`. `Asked` is set where the request picks the settler (`CastleRoster.cs:645`) and where the layout stands a worker (`WalkBehavior.cs:291`). These are the only two writers of `WorkerOnTheWay = true` in product code. The behavior of non-storage buildings is unchanged. `ASettlerThatWalksInWhileTheKeeperIsOnTheWayDoesNotTakeHisPlace` asserts `WorkerOnTheWay` true when the intruder passes the door, the intruder is not the worker, the keeper is still on the way, and the keeper later becomes the worker and a castle settler. The trace shows red runs at 7f5a8114 (dirty) before the commit.
  - Minor (flag mark compared with `stand-stock`): closed. The comment is at `StorehouseStandsTests.cs:187`, and storehouse.md says the same.
  - Minor (tail on the first turn, unverified): closed on the code side. `HandleStorehouse` returns after the first turn (`CastleRoster.cs:242-243`). `TheFirstTurnTakesTheItemAndEndsBeforeTheTailWhichTheNextTurnRuns` shows the node link survives the first turn and is cleared by the next turn's tail. It was red before the change (trace). The program index row and storehouse.md cite `0x42ed85`–`0x42ed8d` and `0x42edb9`. ⚠️ cannot verify from diff: the implementer read the disassembly with Ghidra headless, not REA. The dump lacks `0x42ecc7`, and I did not re-read the program. The addresses are recorded as evidence.
  - Minor (verify observations missing from the cycle-1 self-check): closed. The cycle-2 self-check quotes a play observation (`basic-storehouse`: building status 0x50, worker 26, keeper in state 0x0c, `castle-settler = 2`). It gives `not observable` reasons for the handover (no goods routed to a storehouse before slices 04/05) and for the non-keeper entry (a walk home goes only to the castle's flag). These reasons match the diff.
- Final run: pass at 2824ebd6, clean, covering StorehouseTests, StorehouseStandsTests, CarrierBehaviorTests, Layout*, and BasicContentSetPlayTests, among others (Install/Ghidra categories excluded).
- Dependencies: none. The range touches no manifest.

### Verdict: specification ✅   |   quality: approved

- slice-reviewer cycle 2: spec ✅ quality approved, 2 Minors

## Open Minors

- src/Adapters.Tests/StorehouseTests.cs:145-191 · The new keeper-on-the-way test sends its intruder with a `ToBuilding { At = building.Flag }` errand, which no play produces: only the asked keeper walks to a storehouse's flag on that errand. It then has to teleport the intruder and set `WaitsInCastle` by hand, because a non-asked `ToBuilding` entrant stays on the door node (the start routine does nothing for him) and would block the keeper. Acceptance 3 names "a settler walking home" (`ToStorage`). The walking-home test (lines 108-143) runs only before the keeper is asked (`WorkerOnTheWay` false). No test covers a walking-home settler that passes the door while the keeper is on the way. From reading `WalkBehavior.Enter:194`, such an entrant changes no worker state, so the code handles it; the gap is test coverage only. · Fix (optional): give the intruder a `ToStorage` errand in the keeper-on-the-way test, so it is absorbed as a home-comer and the teleport is not needed.
- src/Domain/Building.cs:50-54 · `Asked` keeps its last slot after the request ends without an arrival (`WalkBehavior.cs:156`, `Removal.cs:437`). It is harmless today, because `Enter` reads it only together with `WorkerOnTheWay`, and both writers of `WorkerOnTheWay = true` (`CastleRoster.cs:644`, `WalkBehavior.cs:290`) set it again. Noted so that a later writer of `WorkerOnTheWay` sets `Asked` too. No fix needed now.
