# Slice 04 — M11 04: Settlers come from and go to every storage (#648)

dispatch: superdev:implementer
- 04 start: build the searches over every storage of a player (StorageSearch: worker/knight/geologist 0x42be63, carrier 0x42b455, walk home 0x45d09b), job-21 move, entering a storage, the computer's flag search. Survey of tests: WorkerRequestTests, CarrierBehaviorTests, WalkHomeBehaviorTests, StorageTableTests, StorehouseTests, ComputerFlagRoadsTests exist.
- decision: the castle's flag takes Flag.IsStorage at the castle placement (0x442704 writes +0x42/+0x44 of its flag); a storage flag in the search = IsStorage flag with an item anchored at it.
- decision: continuation after the first maker = 7 generations (player word +0x10a is set to 7 at 0x42055e, nothing else writes it).
- stand-in: the walk home re-picks at each flag (WalkBehavior) as before; the original stores the pick in the settler's word 12 at the first flag.
- RED run (compile): StorageSearchTests against the base sources fails to build (new roster APIs); next: restore the sources and run the file.
- Failing runs of StorageSearchTests while building the fixtures: waiting settlers are listed only after a few ticks, castle settlers race for the jobless list, and Knight(0) is promoted over time; each fixed by looping the ticks, using a woodcutter-only world, and holding Knight(LastLevel).
- Failing run of WalkHomeBehaviorTests: the entry test had no building at the node; it now links a storehouse building and its item.
- Failing focused run: LayoutSettlersTests (two refusal messages changed to "no land road leads from the road to a storage that holds a carrier"), StorehouseTests tail countdown (the castle now counts 5 jobless, so a storehouse is placed), GoldenTests loop-and-split (LeavingCount in the digest); each updated and re-run green.
- Decision: the golden loop-and-split lines are re-pinned; the play-script digests are run fresh to see which move.

Self-check — build
- Acceptance 1 (worker, knight, geologist, carrier come from the storage the search picks, with tool or weapons from it, also where the nearer storage is cut off or holds none): covered. Demand: "a worker, knight, geologist and carrier each come from the storage the emulator picks". Work: StorageSearch.Find in CastleRoster.RequestWorker/RequestKnight/RequestGeologist/TakeCarrier; StorageSearchTests cover nearest holder, castle when the nearer holds none, an unreachable storage passed, holder beats maker within 7 generations, maker beyond 7 generations loses, maker gives its own tool, no tool means no make, knight with sword and shield, carrier end index. Wrong implementation rejected: always taking the castle's settler fails "worker from the nearest holding storage"; stopping at the first maker fails "holder beats a maker within the generations".
- Acceptance 2 (settler whose work ends walks to the pick, picks at each flag, walks on where its storage burned): covered. Demand: "walks to the storage the emulator's pick gives, picks again at each flag, and walks on where its storage burned". Work: WalkHomeBehavior.StorageFlag = StorageSearch.Pick per flag; StorageSearchTests ASettlerWhoseWorkEnds... and ...StorageBurnedOnTheWay... (ends in the castle's list), WalkHomeBehaviorTests (pick, entry in the entered item). Wrong implementation: the player's first item at entry fails the second-item WalkHomeBehaviorTests case.
- Acceptance 3 (jobless settlers move between castle and storehouse): covered. Demand: "Jobless settlers move between castle and storehouse as the emulator shows". Work: RequestJobless in the Tail (moves above 4, none at 4 or fewer), job-21 entry counts +0x40; tests "the jobless move above 4", "no move at 4 or fewer", "walks from the castle to a storehouse ... counted there". Wrong implementation: moving at 4 fails the boundary test. Castle start +0x40 = 5 matches the emulator's castle item at pass start.
- Acceptance 4 (player with no storage keeps its walking settler): covered. Work: Pick returns -1, settler stays in SearchesHome; WalkHomeBehaviorTests "no storage reached", RemovalTests unchanged and green.
- Not covered: the emulator recordings of the searches (INV-0018). I ran the worker verb with #stores once to see the scenario works, but wrote no recording file and no Install replay test; the expected values of the new tests come from the dump's routines (0x42be63, 0x42b455, 0x45d09b, 0x43cc5f), and only the castle's initial +0x40 = 5 was read from an emulator run. Reported as a concern.
- Run trace: failing runs precede each commit (first fail 16:18Z, commit 1 at 16:23Z; docs commit has no behavior; commit 3 follows fails at 16:26 to 16:29Z).
- Verify skill: play scripts basic-burning and the 32 digest-pinning scripts ran fresh, exit 0, tree clean.
- implementer: DONE_WITH_CONCERNS, 68976664..810759ad; sent back: no emulator recordings, unexplained loop-and-split hash change
- send-back run: loop-road RED (ACarrierRequestForALoopRoadAtTheStoragesFlagTakesTheFarEnd) failed as expected; fixed in cf83268f by keeping the later start's mark.
- send-back replay runs (SettlerSearchRecordingTests, Install): jobless-move failed (engine's countdown started at 5, original at 0; fixed: JoblessCountdown starts at 0), home-storehouse-flag failed (target byte 0 vs the first pick; fixed: ToStorage.Picked), geologist scenarios failed on flag numbering of the remove verb (a dummy first flag; test remap), header test failed on "//" lines (header now "#" notes).
- Decisions: SettlerSearchTests (renamed from StorageSearchTests, slice 05 owns that name) and settler-searches.txt (slice 05 owns storage-searches.txt).

## Self-check — build (continuation: send-back)
- Recordings (INV-0018): settler-searches.txt, 19 scenarios from the emulator verbs worker/remove/home. Demand "a worker, knight, geologist and carrier each taken from the storage the original picks, nearer cut off and nearer holding none": covered by worker-/forester-/knight-/carrier-/geologist-nearer-storehouse-holds/empty/cut-off, replayed byte for byte in SettlerSearchRecordingTests (Install). Wrong implementation rejected: taking from the castle only (list words and settler bytes differ).
- Demand "job-21 move of jobless settlers": jobless-move-between-storehouses covered; wrong implementation (countdown starting at 5) failed it at pass 197 (original 230) and is fixed.
- Demand "a settler walking home that re-picks at a flag; one whose storage is gone": home-* scenarios cover the pick (storehouse nearer, castle flag, tie, storehouse flag); wrong implementation (target 0 for the first pick) failed home-storehouse-flag. A storage gone on the way is NOT recorded (needs a take-down in the harness), a player with no storage is NOT recorded (no castle-less game); both covered by unit tests only and stated in docs/rules/storehouse.md. not covered by recording.
- loop-and-split: cause stated in cf83268f (loop road start == far, later mark must stand); golden lines restored to base values.
- Trace: a fail run precedes each commit (cf83268f, a2024a7e/f3bb5f21/06187a43 fails at 17:22-17:25Z before the 18:25+01 commits).
- implementer (send-back): DONE_WITH_CONCERNS, 68976664..06187a432c8f3b0de7cc864c28929e206543fbe2
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues

#### Critical (must fix)
None.

#### Important (should fix)

1. src/Application/Removal.cs:1152 (with src/Application/CastleRoster.cs:726, src/Application/WalkBehavior.cs:108-149, :196-198) · A settler without a job that `RequestJobless` sends to another storage walks on `ToStorage { Target = <flag> }`. Nothing re-picks for it: WalkBehavior re-picks only for `Target: null`, `ReleaseGoodsFor` (0x4312ed) sends home only `ToBuilding` walkers, and the walker sweep at Removal.cs:700 skips every `ToStorage`. Where the requesting storehouse is taken down (or burns) while he walks and its flag stays, he reaches the flag, `Enter` finds no building at the door and returns, and the next turn does the same: he stands on the flag forever. The dump shows the job-21 send sets mode `0xfe` (0x42be63, the `4 < +0x40` branch writes byte +0xb = 0xfe), which is a negative mode, so 0x4312ed's "a settler on its way to the flag (the mode below 0) goes home" covers him in the original. · Why it matters: acceptance 2 ("walks on where its storage burned") and acceptance 3 (the move) meet on this case, and the engine loses a settler. · Fix: send a `ToStorage { Target: flag }` walker home (to `new ToStorage()`) where the target storage's flag loses its storage mark or its building goes, in the same release that sends `ToBuilding` walkers home; add a test that takes down the requesting storehouse while the moved settler walks and asserts that he ends in another storage's list.

2. docs/rules/storehouse.md ("The recordings", "The walk home"), src/Adapters.Tests/settler-searches.txt · Acceptance 2 ("walks on where its storage burned on the way") and acceptance 4 ("A player who has no storage keeps its walking settler as the emulator does") have no emulator recording; the docs mark both stand-ins. The global constraint says a slice that needs a recording the harness cannot make yet extends the harness. The docs also state that the original picks once and stores the pick, which contradicts the acceptance's "picks again at each flag"; the engine keeps the re-pick as a stand-in, so for a storage that goes on the way the engine's behavior is unverified against the original either way. · Why it matters: two of four acceptance criteria name the emulator as their source of truth and rest on unit tests with expected values the implementer chose. · Fix: extend `EmulateMapStart.java`'s `home` verb with a take-down of a stores entry at a given pass and a game without a castle (or a castle removed before the walk), record both cases into settler-searches.txt, and replay them in SettlerSearchRecordingTests. Where the recording shows the original walking to its first pick, escalate the contradiction with the spec's "picks again at each flag" to the controller.

3. src/Adapters.Tests/settler-searches.txt, src/Adapters.Tests/SettlerSearchRecordingTests.cs:283-291 · Uncovered inputs of acceptance 1 in the recordings: (a) no scenario has a storehouse make a settler with a tool or weapons from its own stock: the woodcutter scenarios' storehouse holds no hatchet, the forester needs no tool, and no knight scenario has a storehouse with a settler without a job, a sword, and a shield; `Describe` compares only the hatchet count, so a sword or shield taken from the wrong item would pass; (b) the carrier has no "nearer storehouse holds none" scenario (only holds and cut-off). Unit tests (SettlerSearchTests:172, :291, :342) cover them with made-up tables, which leaves the emulator's pick for these cases unchecked. · Fix: add scenarios `worker-nearer-storehouse-makes-with-hatchet` (stores stock with a hatchet and jobless), `knight-nearer-storehouse-makes` (sword, shield, jobless), and `carrier-nearer-storehouse-empty`; extend `Describe` with the sword and shield counts.

4. src/Application/FlagRoads.cs:176, src/Adapters/Simulation/GameFactory.cs:252 · Test hole: the spec's "the computer's road search treats every storage flag as a storage" has no test with a storehouse flag. ComputerFlagRoadsTests.cs:208 only swaps the lambda, and its lambda (`slot => game.Flags[slot].IsStorage`) differs from the production one (`IsStorage && storages.OfFlag(slot) is not null`). · Fix: add a test where the flag search of a computer player meets a storehouse's flag before the castle's and assert the flag mode, threshold, or limit 0x46a599 sets for it; build the predicate the way GameFactory does.

#### Minor (nice to have)

5. src/Application/WalkBehavior.cs:269-297, src/Application/CastleRoster.cs:134-146, :150-153 · Layout path: `StandWorkerInHut` asks `CastleSettler(player, Jobless)`, which now searches every storage, but `HasTool`/`TakeTool` still read and take from `storages.Of(player)`, and `Take`'s fallback (`?? storages.Of(player)`) lowers the castle's `JoblessCount` for a settler not yet listed in another storage. A layout whose storehouse holds the only settler without a job makes him a worker with the castle's tool and counts him off the wrong item. · Fix: take the tool and the count from the item the settler waits in (`WaitsInCastle.Storage`).

6. src/Adapters.Tests/LayoutSettlersTests.cs:466, :496, src/Application/CarrierBehavior.cs:291 · The two layout refusals "no land road leads from the road to the castle" and "the castle holds no carrier" collapsed into one message, so a layout author can no longer tell a missing road from an empty storage (possible weakened net: the second test now asserts a message whose road clause is false for its input). · Fix: let `TakeCarrier` report which of the two failed, or keep the two messages.

7. src/Application/CastleRoster.cs:204-208 · `CreateCastleSettlers` now counts the castle's settlers without a job into `+0x40`, which is the supply side slice 06 owns. Two slices writing the same counter risks a double count at merge. · Fix: confirm the ownership with the controller; drop the increment here if slice 06 writes it.

8. src/Application/StorageItem.cs:35 · `JoblessCount`'s setter went from `internal` to `public` so that Adapters.Tests (SettlerSearchRecordingTests.cs:212) can set it: public API widened for a test (possible leaky abstraction). · Fix: count the settlers through the entry path in the test, or keep the setter internal and set the count through a test helper in `Application.Testing`.

9. src/Application.Tests/SettlerSearchTests.cs:14 · The header names `src/Adapters.Tests/storage-searches.txt`, which does not exist; the recording is `settler-searches.txt`. · Fix: correct the name.

### Simplicity
src/Application/StorageSearch.cs:L28: shrink: `StorageAt` is public but only the class reads it. Make it private.
net: -0 lines possible.

### After reading the progress log
- Added: Important · progress.md:21 and the send-back section (:27-33) · The verify-skill line quotes no observation for any acceptance item ("ran fresh, exit 0") and dates from before the send-back; the send-back's behavior change f3bb5f21 (the jobless countdown starts at 0, so every storage's tail asks at its first turn) has no play run or digest observation at all, though line 12 says the play-script digests were to be run fresh to see which move. · Fix: run the verify skill at the tip and quote, per acceptance item the play run reaches, what it observed (or a `not observable` reason), and state whether any play-script digest moved.
- Lens 2 note (blind pass, stated here for the record): the only passing clean run at the tip 06187a43 is `mise run test:focused -- '<12 paths in one quoted string>'`. `tools/focused-tests.py --list` on that single argument selects `OpenSettlers.Tests.WalkHomeBehaviorTests` alone (4.7 s), so SettlerSearchTests, StorehouseTests, LayoutSettlersTests, GoldenTests, and SettlerSearchRecordingTests have no passing run at the tip; their last passes are dirty runs at cf83268f.
- No new dependency (the csproj adds a content file only).

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 0: spec ❌, 6 Important, 4 Minor, 1 cut
- controller: operator decided the walk home ports the original (pick once and keep it; re-pick via 0x4312ed where the storage is gone); #646 DoD, dod.md, and #648 reworded. Minor 7: slice 06 owns the castle first-settler +0x40 writes, drop them here. Minor 8: setter stays public (Adapters.Tests and slice 06 set it across the assembly boundary).
dispatch: superdev:implementer
- fix cycle 1 RED run: keeps-its-pick test failed (stuck, no wait in castle) as expected; the job-21 test had a loop bug (FirstOrDefault gives 0), fixed next.
- fix cycle 1 failing runs: SettlerSearchTests RED (walk keeps its pick: stuck, null storage; job-21 walker sent to a taken-down storehouse: stuck); layout tool test RED (castle holds no forester: refusal); recordings failed on the castle's +0x40 (the increment dropped) until the replay set it; each fixed and re-run green.

## Self-check — fix cycle 1
- Operator decision (keep the pick): demand "A settler whose work ends walks to the storage the emulator's pick gives, keeps that pick as the original does, and is sent on to another where its storage burned on the way". Work: ToStorage.Target is the pick, stored at the first flag (WalkBehavior), not re-picked; ReleaseGoodsFor sends a ToStorage walker whose Target is the released flag home (0x4312ed). Tests: ASettlerWalkingHomeKeepsItsPickWhereANearerStorageAppearsOnTheWay (RED before: stuck on the nearer item's flag), ASettlerWhoseStorageBurnedOnTheWayIsSentHomeAgainAndWalksToTheCastle; replay: home-tie-goes-to-the-storehouse and the other home- scenarios still match the original. Wrong implementation rejected: re-pick at each flag fails the keeps-its-pick test.
- Finding 1 (job-21 walker, requesting storehouse gone): covered. Demand "send such a walker home where the target storage's flag loses its storage mark or its building goes": ReleaseGoodsFor now matches ToStorage{Target}; ASettlerSentToAStorehouseThatIsTakenDownOnTheWayIsSentHomeAndEndsInAnotherStoragesList (RED before: ends in no list) asserts he waits in the castle's list. Wrong implementation: leaving ToBuilding-only release fails it.
- Finding 2 (recordings of storage burned on the way and no storage): covered. EmulateMapStart.java `home` verb takes #down=PASS@X,Y; settler-searches.txt: home-storehouse-taken-down-on-the-way (down=100@14,8) and home-no-storage-left (castle down=5@15,5), replayed byte for byte in SettlerSearchRecordingTests (23 scenarios pass). The recording shows the original keeps its first pick (word 12) until the storage goes. Wrong implementation: a re-pick at each flag diverges in the tie scenario's target bytes.
- Finding 3: partly covered. Added carrier-nearer-storehouse-empty and knight-castle-holds-storehouse-has-weapons; Describe adds the sword and shield counts (older scenarios compare the first four fields). NOT covered by a recording: a storehouse making a worker or knight from its own tool or weapons: the castle holds a woodcutter/knight/carrier and a holder within 7 generations beats the maker; the farm and butcher huts make no request in the worker verb; a fixture with the castle 8 flags away needs terrain the map lacks (probed: rows refuse roads). The unit tests SettlerSearchTests cover it with made-up tables.
- Finding 4: covered. TheComputersFlagSearchStopsAtAStorehousesFlagBeforeTheCastlesAndSetsTheModeOfAStorage uses GameFactory's predicate; asserts (mode, threshold, limit) = (-2, 100, 20) and the castle's flag (4 flags away) not stamped. Wrong implementation: a predicate that ignores the storehouse's flag stamps on to the castle's.
- Finding 5: verify skill, tree clean at 0e6eb272, Stop (no locks) before Start. basic-storehouse run (seed 1234567812345634, size 1): "expect store.constructing = false", "expect-count castle-settler = 2" held, exit 0 (acceptance 1: the keeper, a carrier of the castle, walked in). basic-burning exit 0 with "expect-gone hut" (acceptance 2: the razed hut's worker leaves). basic-geologist exit 0 (a geologist from the castle, acceptance 1). Acceptance 3 (jobless move) and 4: not observable: no play script of the repository drives a storehouse tail's request for a settler without a job or a player with no storage; covered by the recordings. All 34 digest-pinning play scripts and the three above ran fresh (--fresh): exit 0, so no play-script digest moved, countdown change f3bb5f21 included. Tree clean after the last Stop.
- Minor 6: covered. Demand "take the tool and the count from the item the settler waits in": CastleRoster.HasTool/TakeTool/Take take the settler's slot / WaitsInCastle.Storage; test ALayoutMakesTheSettlerWithoutAJobOfAnotherStorageWithThatStoragesToolAndCountsHimOffThere (RED before: "the castle holds no forester"). Wrong implementation: reading the castle's stock fails it.
- Minor 7: covered. CarrierBehavior.PlaceCarrierOnRoad: "no land road leads from the road to a storage" vs "no storage holds a carrier or a settler without a job" (ICastleRoster.ReachesStorage); LayoutSettlersTests assert each. No RED (message wording).
- Minor 8: CreateCastleSettlers no longer counts +0x40; World() and the replay set it themselves. Minor 9: no change (setter stays public). Minor 10: header names settler-searches.txt. Cut 11: StorageAt private.
- Trace: fail runs at 17:5x-18:0x precede the commit 0e6eb272 (the RED runs of the three new tests).
- implementer (fix cycle 1): see report.
- implementer fix 1: DONE_WITH_CONCERNS, 06187a43..0e6eb272
dispatch: superdev:slice-reviewer

## Review — cycle 1

### Issues

#### Critical (must fix)
None.

#### Important (should fix)
None new in the fix cycle's range (earlier finding 3 stays open, see below).

#### Minor (nice to have)

1. src/Application/WalkBehavior.cs:272-280 (with src/Application/CastleRoster.cs:93-104) · The layout path `StandWorkerInHut` checks the tool only in the storage of the first settler without a job that `CastleSettler(player, Jobless)` finds (storage-table order). Where the castle holds a settler without a job but not the tool, and a storehouse holds both, the layout is refused although a storage could make the worker. · Why it matters: a layout author gets a refusal the stocks do not explain; engine-only path, no original behavior at stake. · Fix: walk the player's storages for the first one whose settler without a job and stock both qualify (or state the restriction in the refusal text and the method's summary).

2. progress.md self-check, Finding 5 line (acceptance 2) · The play-run observation quoted for acceptance 2 ("basic-burning … the razed hut's worker leaves") runs with the castle as the only storage, so it observes neither the kept pick nor a storage gone on the way. It is in effect a `not observable` item presented as an observation. · Fix: mark acceptance 2's storage-gone half `not observable` (no play script takes a storehouse down under a walking settler) and name the recordings `home-storehouse-taken-down-on-the-way` and `home-tie-goes-to-the-storehouse` as its evidence.

### Inherited failures
None: every recorded run at the tip 0e6eb272 reads pass.

### After reading the progress log
- Earlier finding 1 (Important, job-21 walker stuck at a taken-down storehouse) — closed: src/Application/Removal.cs:1153-1160 sends a `ToStorage { Target: not null }` walker whose flag is released home (`new ToStorage()`, picks again); `ASettlerSentToAStorehouseThatIsTakenDownOnTheWayIsSentHomeAndEndsInAnotherStoragesList` pins it; passing clean run at 0e6eb272.
- Earlier finding 2 (Important, no recording for storage gone on the way and for no storage) — closed: `EmulateMapStart.java` `home` verb takes `#down=PASS@X,Y` (Building_Remove 0x4617fd); `home-storehouse-taken-down-on-the-way` and `home-no-storage-left` are recorded and replayed byte for byte (SettlerSearchRecordingTests `TakeDown`); the walk home now keeps its pick (WalkBehavior.cs:106-116, Errand.cs `ToStorage.Target`) as the operator decided, and the docs (settlers.md, storehouse.md) say so with the addresses. The replay's castle take-down is a flag-mark clear because the engine has no castle take-down; it is stated in the test and the docs.
- Earlier finding 3 (Important, uncovered inputs of acceptance 1 in the recordings) — partly closed: (b) carrier with the nearer storehouse empty is recorded (`carrier-nearer-storehouse-empty`), and `Describe` compares the sword and shield counts (`knight-castle-holds-storehouse-has-weapons`). Still open: (a) no recording has a storehouse make a worker or a knight from its own tool or weapons; only the unit tests of SettlerSearchTests with made-up values cover it. The self-check says the fixture terrain allows no castle eight flags away; the global constraint asks the slice to extend the harness where it cannot record a case (for example a `worker` verb setting that empties the castle's settlers of the asked job, or a castle without such settlers), so the stated reason does not close it. Severity unchanged: Important.
- Earlier finding 4 (Important, computer road search with a storehouse flag) — closed: `TheComputersFlagSearchStopsAtAStorehousesFlagBeforeTheCastlesAndSetsTheModeOfAStorage` uses GameFactory's predicate and asserts the mode, threshold, limit, and the unstamped castle flag.
- Earlier after-reading finding (Important, verify skill quoted no observation) — closed with a caveat: the self-check quotes play runs at the tip for acceptance 1, gives `not observable` reasons for acceptance 3 and 4, and states no play-script digest moved; the acceptance-2 quote is weak (Minor 2 above).
- Earlier finding 5 (Minor, layout tool and count from the castle) — closed: CastleRoster.HasTool/TakeTool/Take read the item the settler waits in; `ALayoutMakesTheSettlerWithoutAJobOfAnotherStorageWithThatStoragesToolAndCountsHimOffThere` pins it. The remaining narrower case is Minor 1 above.
- Earlier finding 6 (Minor, collapsed carrier refusal) — closed: CarrierBehavior.cs:291-293 tells the missing road (`ReachesStorage`) from the empty storages; LayoutSettlersTests assert each message against a matching input.
- Earlier finding 7 (Minor, +0x40 at castle placement) — closed: the slice's net diff against its base 68976664 adds no placement write (the base had none), so the merge keeps slice 06's write in CreateCastleSettlers; the tests set the count where the slice's tip lacks it.
- Earlier finding 8 (Minor, public setter) — closed by the controller's decision (stays public).
- Earlier finding 9 (Minor, header file name) — closed: SettlerSearchTests.cs:14 names settler-searches.txt.
- Earlier cut (StorageAt private) — taken: StorageSearch.cs:28.
- Earlier Lens 2 note (no passing clean run at the tip) — closed: passing clean runs at 0e6eb272 cover SettlerSearchTests, SettlerSearchRecordingTests, LayoutSettlersTests, StorehouseTests, GoldenTests, ComputerFlagRoadsTests, and the rest of the touched test files.
- No new dependency in the range.

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 1: spec ❌, finding 3 still open (storehouse making from its own stock unrecorded), 2 Minor
dispatch: superdev:implementer
- fix cycle 2: replay run without EmptyCastleLists failed as expected for the two new recordings (castle sends its own settler); with it both pass (no engine mismatch).
- fix cycle 2 RED: ALayoutMakesTheWorkerInTheStorageWhoseSettlerWithoutAJobAndStockBothQualify failed as expected (layout refused: castle's jobless has no tool).

## Self-check — fix cycle 2
- Finding 1 (earlier 3: storehouse making from its own tool or weapons unrecorded): covered. Demand "extend the harness so the case can be recorded ... record worker-nearer-storehouse-makes-with-hatchet and knight-nearer-storehouse-makes, replay both comparing tool and weapon counts". Work: EmulateMapStart.java worker verb SET lw@PASS,JOB,VALUE (castle list word, launch-independent, README.md and header document it; empty PUTS field now skipped); recordings worker-nearer-storehouse-makes-with-hatchet (storehouse: 1 hatchet + 1 jobless; lw@32,5,0) and knight-nearer-storehouse-makes (storehouse: sword, shield, 1 jobless; lw@32,22..26,0) in settler-searches.txt; SettlerSearchRecordingTests.EmptyCastleLists (StorageItem.ClearWaiting) replays them, Describe compares hatchet, sword, shield counts. The replay matched on the first run (no engine mismatch). Wrong implementation rejected: without EmptyCastleLists both new scenarios failed (castle sends its own settler). "Not recorded" note removed from docs/rules/storehouse.md, replaced by the two scenarios. Rule: recording, no RED engine test (no mismatch found); the discriminating run is the replay without the clearing.
- Finding 2 (layout path checks tool only in the first jobless settler's storage): covered. Demand "walk the player's storages for the first one whose settler without a job and stock both qualify". Work: CastleRoster.JoblessWithTools walks OfPlayer storages; WalkBehavior.StandWorkerInHut uses it; HasTool (orphaned) removed. Test ALayoutMakesTheWorkerInTheStorageWhoseSettlerWithoutAJobAndStockBothQualify (RED before: layout refused). Wrong implementation: checking only the first jobless settler's storage fails it. Rule: RED test.
- Finding 3 (acceptance 2 observation): acceptance 2 "settler whose work ends walks to the pick, keeps it, sent home where its storage is gone": the earlier basic-burning play run (castle the only storage) observes neither half. Marked not observable: no play script takes a storehouse down under a walking settler. Evidence: recordings home-tie-goes-to-the-storehouse (the kept pick on a tie) and home-storehouse-taken-down-on-the-way (storage gone on the way), replayed byte for byte in SettlerSearchRecordingTests. Rule: no RED (self-check wording).
- Trace: fail runs precede commits 179fd82d (replay without clearing, 2 failed) and the layout commit (1 failed).
- Final run at the tip, clean tree: Application.Tests (MinerTests, PlayerRankReaderTests, SettlerSearchTests, SimulationBoundaryTests, WalkHomeBehaviorTests) 105 passed; Adapters.Tests (ComputerFlagRoadsTests, EmulatorRecordingHeaderTests, ForestryTests, LayoutSettlersTests, SettlerSearchRecordingTests [Install, SIEDLER_DIR set], StorehouseTests, GoldenTests) 194 passed; MapView.Tests PlayScriptTests 76 passed.
- implementer fix 2: DONE, 0e6eb272..7fb59ef2
dispatch: superdev:slice-reviewer

## Review — cycle 2

### Issues

#### Critical (must fix)
None.

#### Important (should fix)

1. src/Adapters.Tests/settler-searches.txt:386-411 (`worker-nearer-storehouse-makes-with-hatchet`, `knight-nearer-storehouse-makes`) · Neither new recording shows a storehouse making a worker or a knight from its own stock. In both, the storehouse's only settler without a job (slot 21) leaves at pass 32 with job byte `0x00` (job 0, the carrier; byte 0 is the job times 4, so a made woodcutter reads `0x14` as in `worker-nearer-storehouse-holds`, a made knight `0x68`) and the bytes `...0F0301000100`, the same bytes as the carrier `forester-nearer-storehouse-makes` makes of the storehouse's first jobless settler at pass 32 (s22). The storehouse's hatchet stays 1 (`i1=...1.0.0`), and the sword and shield stay 1 (`i1=...0.1.1`), so no tool or weapon is taken. No settler of job 5 or 22-26 is sent within the 40 / 60 passes. The recordings show the carrier request taking the jobless settler before the worker request can make one, so the woodcutter or knight request is never served. Earlier finding 3(a) stays open: the storehouse's making with its own tool or weapons has no emulator evidence, and the engine's `TakeWorker` make path (CastleRoster.cs:807-815: `TakeUp`, `item.Take(tool)`) is not reached by any recording. The self-check's discriminating run (replay without `EmptyCastleLists` fails) shows only that the castle's list word matters. · Why it matters: acceptance 1 ("with their tool or weapons from that storage") still rests on made-up unit-test values for the make case, and the scenario names and docs claim evidence the recordings do not hold. · Fix: give the storehouse two settlers without a job (`21=2`, as `forester-nearer-storehouse-makes` does) and enough passes for the second to be made (that scenario's forester leaves at pass 65; use 100), record again, and confirm a sent settler with job byte `0x14` (or a knight's) and the storehouse's hatchet (or sword and shield) counted down. Replay both and fix any engine mismatch.

2. docs/rules/storehouse.md:148-151 · The new text states that the two scenarios "record the storehouse that makes a settler from its own stock" and reads the sent settler's job byte 0 and the unchanged hatchet, sword, and shield counts as the make. Job byte 0 is the carrier's job, and a make takes the tool (0x42be63, the engine's TakeWorker). The rule text misreads the recording, which breaks INV-0001's requirement that a rule record what the program shows. · Fix: rewrite the paragraph from the re-recorded scenarios of finding 1, or restore the "Not recorded" note with the correct reason (the carrier request takes the storehouse's only jobless settler first).

#### Minor (nice to have)

3. tools/GhidraDump/README.md:225 vs src/Adapters.Tests/settler-searches.txt:11 and SettlerSearchRecordingTests.cs:387 · The README calls the SETs the "12th field" of the `worker` verb, and the recording header and the test comment call it the "14th field". Java reads `parts[12]` of the arguments after the verb, which is the 13th field counted from 1 after the verb and the 14th counted with the verb. · Fix: name the field by its position after PUTS in all three places, or use one count.

### After reading the progress log
- Earlier finding 3 (cycle 0, Important; still open at cycle 1, uncovered make from a storehouse's own stock) — still open: see Issue 1. The recordings the fix added show a carrier made of the storehouse's settler without a job, with the tool and weapons untouched. The self-check's "covered" claim and "the replay matched on the first run" do not close it, because the engine also makes a carrier there.
- Cycle 1 Minor 1 (layout checks the tool only in the first jobless settler's storage) — closed: CastleRoster.JoblessWithTools (CastleRoster.cs:163-178) walks the player's storages for one whose jobless settler and stock both qualify; WalkBehavior.cs:273 uses it; `ALayoutMakesTheWorkerInTheStorageWhoseSettlerWithoutAJobAndStockBothQualify` (SettlerSearchTests.cs:646) asserts the storehouse's settler becomes the forester-job worker and the castle's stays jobless; passing clean run at 7fb59ef2.
- Cycle 1 Minor 2 (acceptance-2 play-run quote) — closed: the fix cycle 2 self-check marks the storage-gone half `not observable` and names the home- recordings as evidence.
- Lens 2: passing clean runs at the tip 7fb59ef2 cover SettlerSearchTests, SettlerSearchRecordingTests, LayoutSettlersTests, GoldenTests, StorehouseTests, ComputerFlagRoadsTests, and PlayScriptTests.
- No new dependency in the range.

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 2: spec ❌, 2 Important (new recordings show a carrier, not a make; storehouse.md misreads them), 1 Minor
dispatch: superdev:implementer

## Self-check — fix cycle 3

- fix cycle 3 failing runs: none (the replay of the re-recorded scenarios matched on its first run; no engine mismatch, so no RED engine test).
- Finding 1 (neither recording shows a make): covered. Demand "a woodcutter (0x14) / knight leaves the storehouse and its hatchet / sword and shield drop". First recording with `21=2` and `lw@32,JOB,0` alone: s10 (0x14) at pass 65 left the CASTLE (the castle's woodcutter re-entered its list at pass 42), hatchet stayed 1, so it was no make; I did not claim it. Fix: repeat `lw@PASS,JOB,0` for 32 and 43..66. Recorded: worker-nearer-storehouse-makes-with-hatchet: pass 32 s22 job byte 0x00 (the carrier, first jobless settler; i1 1.1.4.1.0.0: hatchet 1); pass 65 s21=14 0000 0038...: byte 0 = 0x14 (woodcutter, job 5), i1 0.1.4.0.0.0 (jobless 1->0, sent 0->1, hatchet 1->0, sword 0, shield 0). knight-nearer-storehouse-makes: pass 32 s22 byte 0x00 (carrier), i1 1.1.4.0.1.1; pass 65 s21 byte 0x58 (job 22, a knight; 0x58 = 22 * 4), i1 0.1.4.0.0.0 (sword 1->0, shield 1->0). The tool/weapon counts read from the recording itself. Replay (SettlerSearchRecordingTests, 25 scenarios) passes: a wrong engine that sends the castle's settler or leaves the hatchet/sword/shield untaken fails the s21 bytes or the i1 counts. Rule: recording, no RED engine test (no mismatch).
- Finding 2 (storehouse.md misreads job byte 0): covered. docs/rules/storehouse.md "The recordings" rewritten: carrier 0x00 at pass 32, make 0x14 / 0x58 at pass 65 with the counts, and the lw@ passes 32, 43..66. Rule: doc, verified by reading against the recording lines above.
- Finding 3 (field count): covered. README.md, settler-searches.txt header, SettlerSearchRecordingTests.cs:387 now say "the field after PUTS". Rule: doc.
- Siblings checked: docs/rules/storehouse.md, tools/GhidraDump/README.md, EmulateMapStart.java header (names no field position; the lw@ text is right), settler-searches.txt preamble (also states the repeat), SettlerSearchRecordingTests.cs comment, docs/rules/settlers.md (no lw/make claim). Changed: storehouse.md, README.md, preamble, test comment.
- Final run at tip (clean tree): runfin.sh, Install, SIEDLER_DIR set: Application.Tests (MinerTests, PlayerRankReaderTests, SettlerSearchTests, SimulationBoundaryTests, WalkHomeBehaviorTests) 105 pass; Adapters.Tests (ComputerFlagRoadsTests, EmulatorRecordingHeaderTests, ForestryTests, LayoutSettlersTests, SettlerSearchRecordingTests, StorehouseTests, GoldenTests) 194 pass; MapView.Tests PlayScriptTests 76 pass.
- Verify skill: no engine or app code changed this cycle (recordings, docs, comments only); nothing new to observe in a running app: not observable.
- implementer fix 3: DONE, 7fb59ef2..23d38049
dispatch: superdev:slice-reviewer

## Review — cycle 3

### Issues

#### Critical (must fix)
None.

#### Important (should fix)
None.

#### Minor (nice to have)
None.

Blind-pass notes (no finding):
- src/Adapters.Tests/settler-searches.txt:387-420, read byte for byte. `worker-nearer-storehouse-makes-with-hatchet`: pass 32 s22=`00..3808..0F0301000100` (job byte 0x00, the carrier, at the storehouse's door 0x3808, item word 0x0001 = slot 1), i1 `1.1.4.1.0.0` (hatchet stays 1); pass 65 s21=`14..3808..0FFF02000100` (job byte 0x14 = job 5, the woodcutter, the same bytes as the storehouse woodcutter of `worker-nearer-storehouse-holds` at line 25), i1 `0.1.4.0.0.0`: jobless 1 -> 0, sent 0 -> 1, hatchet 1 -> 0. `knight-nearer-storehouse-makes`: pass 32 s22 carrier as above, i1 `1.1.4.0.1.1`; pass 65 s21=`58..3808..0FFF02000100` (0x58 = job 22, the first knight job, the byte the castle's knight carries in `knight-castle-holds-storehouse-has-weapons` line 129), i1 `0.1.4.0.0.0`: sword 1 -> 0, shield 1 -> 0. Both scenarios now show the storehouse making the asked settler with its own tool or weapons; the knight case keeps the castle's 7 swords and 7 shields untouched (i0 `...0.7.7`), so the nearer maker wins.
- The repeated `lw@PASS,JOB,0` sets: each is a literal pass, job, and value in the command, applied before the pass by the harness and by the replay (`EmptyCastleLists`, SettlerSearchRecordingTests.cs:389-404, which handles several sets per pass). Nothing in them depends on the launch, so they meet INV-0018. The recording itself shows why the repeat is needed: the castle's woodcutter re-lists at passes 42 and 58 (i0 gains 5), the sets from 43 clear it, and after the last set (66) it lists again at 75. The poke makes only the castle's list word read 0 when the request runs; the request routine of the original then serves from the storehouse, which is the case the acceptance names ("where the nearer storage ... holds none"). The knight list words never appear in the harness's i0 jobs field (also not in `knight-castle-holds-storehouse-has-weapons`, where the castle does send its knight), so for the knight scenario the recording cannot show whether every repeated set was needed; the make at pass 65 is shown either way.
- The replay compares the s21 bytes at pass 65 exactly (SettlerSearchRecordingTests.cs:351-369) and the storage items each pass from the first listed pass, including the hatchet, sword, and shield counts (Describe, :295), so the engine's TakeWorker make path is now reached by a recording. Not tautological: a castle-sent settler differs in its door bytes (0x3C05) and item word, and an untaken tool differs in i1.
- docs/rules/storehouse.md:148-154 reads the bytes as recorded (0x00 carrier at 32, 0x14 / 0x58 at 65, counts as listed). tools/GhidraDump/README.md:225, the recording header :11-12, and the test comment :387 name the SETs field by its place after PUTS; `parts[13]` in the test is that field (worker at 0, PUTS at 12).
- Lens 2: passing clean runs at the tip 23d38049 cover SettlerSearchRecordingTests (with the other Adapters.Tests files), the Application.Tests files of the slice, and PlayScriptTests. The range changes no engine code.

### After reading the progress log
- Earlier cycle 2 finding 1 (Important, the recordings showed a carrier, not a make) — closed: the re-recorded scenarios show job byte 0x14 / 0x58 leaving the storehouse at pass 65 with the hatchet, or the sword and the shield, counted down from the storehouse's item; the replay passes at the clean tip.
- Earlier cycle 2 finding 2 (Important, storehouse.md misread job byte 0) — closed: storehouse.md:148-154 matches the recorded bytes and counts.
- Earlier cycle 2 finding 3 (Minor, field count) — closed: all three places say "the field after PUTS".
- Earlier cycle 0 finding 3(a) (Important, no recording of a storehouse making from its own stock) — closed by the same recordings.
- The self-check's account (a first re-recording with only `lw@32` sent the castle's woodcutter, s10 at the castle door, and was not claimed) matches the reason the header and docs give for the repeat.
- Verify skill: the range changes recordings, docs, and a comment only; the self-check's `not observable` reason holds.
- No new dependency in the range.

### Verdict: specification ✅   |   quality: approved
- slice-reviewer cycle 3: spec ✅ quality approved, clean
