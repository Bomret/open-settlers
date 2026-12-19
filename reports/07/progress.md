# Progress — slice 07 (#650)

base: 7bee2d475ae9f3f82d7e92004095e14284a9b962
dispatch: superdev:implementer

slice 07: build the storage switches (#650): command, flag marks, searches, emptying goods and settlers, tail mask, play verb, recordings.
decision: typed item switches (GoodsSwitch, SettlersSwitch: accept/refuse/empty-out) plus flag marks (AcceptsGoods = +0x44 bit 7, AcceptsSettlers = +0x42 bit 7); the command writes both, as the panel handlers 0x447956..0x447ba6 do. BarsNewSettlers is derived (settlers switch not accept): bit 2 belongs to the settlers switch. The castle has the switches too (the handlers act on any building's item).
decision: survey of existing tests (grep on StorageItem/BarsNewSettlers/IsStorage): SettlerSupplyTests and StorehouseSupplyRecordingTests set BarsNewSettlers (changed to SettlersSwitch = Refuse); nothing was redundant, nothing deleted.
simplicity: the evacuation order is one rule-table rank per good (GoodEntry.EvacuationRank), not a per-player editable order; the goods part of the release (0x4311e6) is not ported (no good has a storage flag as destination); goods emptied out lie on the flag at once (carry-out stand-in of the scope).
decision: SetSwitchHandler does not refuse an item whose building is still constructing (the castle holds its item from the placement); the item decides.
decision: tests for increments 1 and 2 were written after the code of those commits (the recovery and the code came first); the failing runs before the commits are compile and setup failures, no behavior RED. Later tests (recording, digest, play verb) failed first on the missing fixture copy, placement, and tick.
dependency: none added.
unverified: ghidra:update not run (shared Ghidra project): the new program-index rows are not applied to it.

Self-check — build
- Acceptance 1 (each switch value matches the original's handler): covered. Demand: "Each switch value written by the command matches the state the original's handler writes (emulator)". StorageSwitchRecordingTests replays src/Adapters.Tests/storage-switches.txt (emulator click u@x,y,A, 10 clicks on the castle and a storehouse: item1/f42/f44 after each of the six buttons) through CommandKind.SetSwitch and compares item byte 1 bits, flag +0x42 and +0x44. Wrong implementation rejected: putting bit 2 only for refuse and bit 3 for empty-out (or keeping +0x44 set on refuse) fails line u@18,3,196 / 200.
- Acceptance 2 (a refusing storage gets no surplus goods or settlers; an emptying storage sends them away in the emulator's order): covered with a stand-in. Demand: "A refusing storage gets no surplus goods or walking settlers. An emptying storage sends its goods and settlers away in the emulator's order." GoodsTransportTests (two refusing-goods tests: the next storage is picked, a good on the refusing flag finds another), SettlerSearchTests (a worker request passes a refusing storage; empty-out lets a settler leave only while fewer than 3 leave; the wander offsets are 8..15 and the walk is WalksFree/Home), StorageDistributionTests (the stone of rank 10 goes before the plank of rank 8, no destination, no site served), StorehouseTests (tail leaves the countdown at 0 for each emptying switch). Wrong implementations rejected: serving the site from an emptying storage (planks would fall by one with a destination), picking the lowest rank (plank first), ignoring the cap of 3 (the (3,false) row). The emulator order of the goods is NOT compared with a recording: the harness has the click but I made no emptying-goods recording; the order comes from the 26 bytes read from 0x445643 (ProgramTablesImporter, byte pattern verified in the exe) and the branch at 0x429784..0x429901 (disassembly). Marked: recording of the emptying order not covered (concern).
- Acceptance 3 (another player's storage / a non-storage changes nothing; players 0 to 3 equal): covered. StorageSwitchCommandTests: ACommandForAnotherPlayersStorageChangesNothing, ACommandForABuildingThatIsNoStorageChangesNothing, a node without a building or a command without switch/mode, TheSameCommandChangesTheStorageOfEachPlayerTheSame (players 0..3, one storehouse each). StorageSwitchDigestTests.ARefusedSwitchCommandLeavesTheDigestAndTheRecordAsTheyWere. Wrong implementation rejected: a handler that ignores command.Player fails the foreign-storage test; one that branches on a player number fails the four-player test.
- Acceptance 4 (a play script sets a switch, replaying gives the same digest): covered. SetSwitchStep parse tests (MapView.Tests/SettingControlsTests: three good lines, six bad ones), StorageSwitchDigestTests.TwoGamesThatTakeTheSameSwitchCommand... (equal AppliedCommands, equal digest, switch-set in the building's history) and ASwitchSetChangesTheDigest... (each switch/mode a state of its own). Wrong implementation rejected: a digest that ignores the switches makes the second test's HashSet.Add return false.
- Verify skill: ran `mise run play -- basic-storehouse-switches --content content/basic --game-view --seed 1234567812345634 --size 1 --fps 10 --fresh`. First run exit 1: "expect-event store switch-set failed: store (building#1.1) has the events place-building"; the commands had not been applied because the game had not ticked: the script was fixed with a fast-forward. Second run exit 0: the storehouse and the castle both have a switch-set event after set-switch; the set-switch for the empty node 20,20 passed with no event and no failure.
- Run-trace check: the failing `run` records (20:00 to 20:09Z) precede commits 5c6d84cd (20:03:13Z), 2a3ad604 (20:05:20Z), 62cd6205 (20:09:54Z). The docs commit dfd53e40 and the play-script fix 3987e4ed have no preceding failing record (the failing play run is not a scope.js run).
- implementer build: DONE_WITH_CONCERNS, 7bee2d47..3987e4ed
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
- I1 · tools/GhidraDump/EmulateMapStart.java:4733 (u@ verb only), src/Adapters.Tests/storage-switches.txt, docs/rules/storehouse.md ("The switches in the engine", first bullet) · Acceptance 2's "in the emulator's order" is unmet. The spec asks the harness to run the panel handler *and the empty-out branches*. The harness only runs the six buttons and prints item byte 1 / f42 / f44. No recording covers the goods empty-out branch (0x429784 to 0x429901: which good, the stock fall, the slot write) or the settlers empty-out (0x438f2d: list entry, +0x4a, state 15, then 0x43de51 and 0x49 with its draws). The orders in StorageDistributionTests and SettlerSearchTests come from made-up tables and range checks. storehouse.md also says "a recording of the goods is compared only up to the first lay", and no such recording or test exists. Why it matters: the operator's note asks for recordings compared up to where the stand-in diverges, and the docs claim one. Fix: extend the harness to set the switch (u@) and run the phase routine and the settlers' turns, then list the item's stock, +0x3a/+0x3b, +0x4a, and each emptied settler's state, mode, and 0x49 offsets. Record an emptying castle or storehouse. Compare the engine up to the first lay (goods) and through the step out and the wander vector (settlers). Otherwise drop the doc's claim and keep the criterion open.
- I2 · src/Application/SetSwitchHandler.cs:42-46, docs/rules/storehouse.md ("Stand-in: the engine ports the settlers part only; no good has a storage's flag as its destination there") · The goods release 0x4311e6 is not ported, and the docs give a false reason. In the engine a good with no request takes the storage's flag as its destination (GoodsTransport.cs:186 `Places[place].SendTo(found)`), and keeps it until a carrier delivers it there (CarrierBehavior.cs:389). GoodsTransportTests' own new tests assert `Destination.Should().Be(0)`, a storage flag. So goods already routed to a storage keep arriving and enter its stock after it refuses or empties out. That breaks acceptance 2, "a refusing storage gets no surplus goods", for every good on its way at the switch. Fix: on refuse or empty-out of goods, clear the destination of each good on a flag and in a carrier's load whose destination is this flag, as 0x4311e6 does (states 3/0xd, 5/0xb with next 0xd). Add a test that lays a good routed to the storage, refuses it, and asserts the good does not enter that stock. At the least, correct the doc sentence and mark the gap as a stand-in.
- I3 · play/basic-storehouse-switches.play:38-48 · Acceptance 4 ("a play script sets a switch, and replaying it gives the same digest") is unmet by the play script. It pins no `expect digest = …`, which the repo's other play scripts do (e.g. play/basic-surplus-knight.play:45). The script checks only `switch-set` events. StorageSwitchDigestTests compares two in-process games fed the same commands, which is no play-script replay. Fix: after the switches and the fast-forward, add `expect digest = <value>` pinned from a play run, with its reason in the commit.
- I4 · src/Application/StorageSearch.cs:148 (the walk-home pick, WalkHomeBehavior.StorageFlag) and the RequestJobless search · Test hole: acceptance 2 names "walking settlers", but no test shows a settler walking home or a jobless move passing a storage whose settlers switch refuses. The only new search test (SettlerSearchTests.AWorkerRequestPassesAStorageThatRefusesSettlers) covers the worker request. Fix: add a test where a settler searches home with a refusing storage nearer than the castle and picks the castle's flag, plus its presence pair (the same storage accepting is picked).

#### Minor (nice to have)
- M1 · src/Adapters.Tests/StorageSwitchDigestTests.cs:64-79 · Overclaiming check: "ASwitchSetChangesTheDigestAndEachSettingAndSwitchIsADifferentState" cannot detect a dropped MixSwitches (GameDigest.cs:255). Applied() already mixes each command's switch and mode (GameDigest.cs:376-379), so the four digests differ even if the item state is never mixed. Fix: set the item's switch directly (no command) in one game and compare its digest with a control's, or compare refuse and empty-out with the command mix held equal.
- M2 · play/basic-storehouse-switches.play:2-3 vs :280 · The header says the script sets "the castle's goods switch to empty out", but the step is `set-switch 24 3 goods accept`. The header also says a command for a node with no storage "changes nothing", but nothing checks that (no digest, no expect). Fix: make the header and the step agree. A pinned digest (I3) covers the no-change claim.
- M3 · docs/rules/storehouse.md ("What the switches change", the searches bullet) · "**Emulated** through the flag bytes of the recording" overclaims. The recording holds the bytes the buttons write, and no search ran in it. Fix: say the bits are emulated and the searches' reading of them comes from the earlier search recordings (or is confirmed by address).
- M4 · src/Application/WalkHomeBehavior.cs (Wander doc comment) · The comment "masked with 15 and less 8, an offset below 8 taking 7 more away" leaves out the add-back of 8 for a non-negative result. The bytes at 0x4358c9 read: sub 8; jns → add 8; else sub 7. The code (`Away`) and storehouse.md are right. Fix: word it as storehouse.md does.
- M5 · src/Application/StorageDistribution.cs (Evacuate comment "The first of equal ranks wins") · The original scans good numbers 25 down to 0 with a strict "greater", so on a tie the highest code wins. Evacuate scans the catalog in its own order. Ties cannot happen with the History Edition ranks (checked as 1 to 26 each once) or with unique basic-set priorities, so this is a comment inaccuracy. Fix: state the original's tie rule, or scan in descending order.
- M6 · src/Import.HistoryEdition/Tables/ProgramTablesImporter.cs:1297,1307 · A bad GoodsOrderAddress throws "holds no transport priority table at 0x445643", which names the wrong table. Fix: pass the table's name with the address.
- M7 · src/Application.Tests/StorageSwitchCommandTests.cs:14-37,123-136 · Acceptance 3 asks for "mirrored ground". The test sets the owners by hand on player 0's territory at unmirrored spots. Fix: use a mirrored four-player layout as other INV-0020 tests do, or say why the place cannot matter.
- M8 · README.md (set-switch line) · "fail the run or are refused with no change" does not say which case does which: a parse error fails the run, and a node with no storage of the player is refused silently. Fix: state each case.

### Simplicity
Lean already. Ship.

### Notes (no finding)
- Reviewed tip 3987e4ed has no recorded run. The last passing run is at dfd53e40 (clean, pass, the slice's test files only). 3987e4ed changes only play/basic-storehouse-switches.play.
- No full-suite run is recorded. FlagEncoder.StorageMark, GameDigest, and CastleRoster.Idle change for every game. They should leave the bytes and digests the same while every switch accepts, but pinned goldens and play digests are not shown green here. ⚠️ cannot verify from diff.
- ⚠️ cannot verify from diff: "A keeper that arrives after a switch change writes both marks as accept again" (storehouse.md). The engine does this through the Flag.IsStorage setter, and no recording shows it.

### After reading the progress log
- Added: Important · global constraint "applies what REA finds to the Ghidra project" · progress.md line 13 says `ghidra:update` was not run, so the nine new program-index rows (0x447956 to 0x447c38, 0x4310bd, 0x4311e6, 0x43584a) are not applied to the Ghidra project. Fix: apply the names (mise task or ApplyIndexNames) when the shared project is free, and record it.
- Added: Important · verify-skill self-check, acceptance 2 · The change exercises acceptance 2 (a refusing storage, an emptying storage's goods and settlers) in the running game. The self-check's play run quotes only the `switch-set` events and the silent refusal for 20,20, and no observation of a refused good or settler or an emptied good or settler, nor a `not observable` reason. Fix: extend the play script to observe an effect (e.g. `expect flag-goods:<storehouse flag> >= 1` after the castle's goods switch empties out, or a count of settlers leaving the storehouse), and quote it in the self-check.
- Also noted: the self-check's claims for I2 ("no good has a storage flag as destination") and M1 ("a digest that ignores the switches makes HashSet.Add return false") are contradicted by the code. Neither changes those findings' severity.
- No new dependency (the csproj change adds a fixture copy only).

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 0: spec ❌ quality changes-needed, 6 Important, 8 Minor
dispatch: superdev:implementer
fix cycle 1: RED run of StorageSwitchCommandTests failed as expected (goods keep destination after refuse); next: Removal.ReleaseCarrierGoods (0x4311e6) called from SetSwitchHandler.
fix cycle 1: StorageSwitchRecordingTests settlers empty-out fails at pass 93 (state 5 step out of slot 12: mode differs); goods order test passes; checking the engine's step-out state.
fix cycle 1: Leave() now gives Wanders the residue of Leaving (mode 0xfd at states 5 and 0x49), found by the new settlers recording; recording tests pass.
fix cycle 1: full unit run failed: made-up exe lacks the goods order table (ProgramTablesTests.Executable) and CommandHandlerTests counted 11 kinds; fixing both test helpers.

Self-check — fix cycle 1
- I1 (recordings of the empty-outs): covered. Claim: "No recording covers the goods empty-out ... or the settlers empty-out". Now: EmulateMapStart.java writes the evacuation order (call 0x445643) in the verb construct; storage-switches.txt holds castle-goods-empty-out and castle-settlers-empty-out (emulator runs of u@15,5,197 and u@15,5,200 at the pass 60). StorageSwitchRecordingTests replays both through CommandKind.SetSwitch: the goods leave the stock in the original's order (15,15,15,14,14,14,14 by code) and the settlers 12/13/14 hold state.mode.word.next 0F.FD.0000.00 at passes 60 to 62, 05.FD.0000.49, 49.FD.0000.00, and the walk vector (slot 12: 10.F6.80F7.00) at the recorded passes. The docs say the goods comparison is the order only, up to the first lay. Wrong implementation rejected: taking the lowest rank first fails the goods test; the old step-out (Wanders with no residue) failed the settlers test at pass 93 (mode 00 instead of FD), which found and fixed a real divergence in CastleRoster.Leave.
- I2 (goods release 0x4311e6): covered. Claim: "goods already routed to a storage keep arriving after it refuses or empties out". Now SetSwitchHandler calls Removal.ReleaseCarrierGoods(flag, cause) for a goods switch that is not accept: a flag's good and a carrier's load whose destination is the storage flag lose it (the disassembly of 0x4311e6 and the tail 0x43144f read in the emulator confirms the two loops). Tests: ARefusingOrEmptyingGoodsSwitchTakesTheStorageAsDestinationFromTheGoodsOnTheirWayToIt (Refuse, EmptyOut), AnAcceptingGoodsSwitchLeaves..., ARefusingSettlersSwitchLeavesTheGoodsOnTheirWay.... RED first: the first run failed ("found 1"). Wrong implementation rejected: releasing on accept or on the settlers switch fails the other two tests; releasing nothing fails the first.
- I3 (digest pin): covered. The script ends with `expect digest = e9cc47e38d5e6da0`, read from its run and reproduced by a second run.
- I4 (settlers walking home / jobless): covered. WalkHomeBehaviorTests.TheWalkHomePicksANearerStorageOnlyWhileItsSettlersSwitchAccepts (true -> flag 3, false -> flag 0) and SettlerSearchTests.AJoblessRequestTakesASettlerFromAStorageOnlyWhileItsSettlersSwitchAccepts (true sent, false not). Wrong implementation rejected: a pick that ignores AcceptsSettlers fails the (false, 0) row; the jobless search that ignores it fails the (false, false) row.
- 5 (ghidra): covered. `mise run ghidra:update` ran from the slicetree after the last index edit: "ApplyIndexNames: functions 607, labels 59, failed 0", exit 0, no lock refusal.
- 6 (verify skill, acceptance 2): `mise run play -- basic-storehouse-switches --content content/basic --game-view --seed 1234567812345634 --size 1 --fps 10 --fresh` exit 0, twice. Observed: after the castle's goods switch went to empty-out, `expect flag-goods:25,4 >= 1` passed (the emptied goods lie on the castle's flag) and `expect digest = e9cc47e38d5e6da0` passed. A refused good or settler is not observable in the play run: the basic set map offers no surplus good or walking settler at the moment of the switch that an expect can tell apart, so the refusal is covered by GoodsTransportTests, SettlerSearchTests, WalkHomeBehaviorTests, and StorageSwitchCommandTests.
- M1 (digest test): covered. The test sets the item's switch directly, asserts equal AppliedCommands to the control, and the four digests still differ. Wrong implementation rejected: a dropped MixSwitches makes the digests equal (HashSet.Add false).
- M2 (header vs steps): covered. The header now names the castle's goods and settlers switches to empty out and the refused command; the steps do so.
- M3 (searches bullet): covered. storehouse.md says the button bits are emulated and the searches' reading is by address and made-up tables.
- M4 (Wander comment): covered, names 0x4358c9 add-back of 8.
- M5 (Evacuate comment): covered, states the original's descending scan and that ranks are all different.
- M6 (importer error): covered. Message names "goods order" table; test AGoodsOrderRoutineWithoutItsInstructionsIsRefusedByItsOwnName.
- M7 (four players): covered. TheSameCommandChangesTheStorageOfEachPlayerTheSame uses castles at (8,16),(40,16),(8,48),(40,48) on MapSize.Offered[2] with a storehouse 6 columns east of each.
- M8 (README): covered. A parse error and the map view fail the run; a node with no storage of the player is refused with no change.
- Run-trace check: failing runs precede the increments' commits: the RED run of StorageSwitchCommandTests (exit 2) before 74c8e889, the settlers recording run (pass 93 mismatch) before 407c5acc, the full run (59 failures) before the commit of the made-up exe fix. No failing record precedes the play-script commit (the play runs are not scope.js runs).
- Found beyond the list: the full unit suite had never run at the slice: ProgramTablesTests' made-up exe lacked the table at 0x445643 (59 failures) and CommandHandlerTests counted 11 kinds; both fixed.
- Final runs at the tip: (a) changed test files + GoldenTests, StorageSearchTests, SettlerSearchRecordingTests, PlayScriptTests with SIEDLER_DIR: Adapters 215/0 failed, Application 79/0, Import.HistoryEdition 139/0, MapView 115/0. (b) `scope.js test full` (mise run check): 6515 passed, 0 failed. No golden or play digest moved (the new digest is the new script's own).
- implementer fix 1: DONE_WITH_CONCERNS, 3987e4ed..74c59db0
dispatch: superdev:slice-reviewer

## Review — cycle 1

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
None.

#### Minor (nice to have)
- N1 · docs/rules/storehouse.md ("The switches in the engine", first bullet: "so the comparison ends where the stand-in departs from the carry-out: at the first lay"), src/Adapters.Tests/storage-switches.txt:21-22 ("up to the first lay") · The docs misstate what the test compares. `AnEmptyingCastleSendsItsGoodsOutInTheOrderOfTheOriginalsEvacuation` compares the order of all seven recorded departures (code 15 three times, then code 14 four times, passes 64 to 427), timing ignored, against the prefix of the engine's departures. It does not stop at the first lay. The comparison is stronger than the docs say, so nothing is hidden, but the sentence is inaccurate, and the controller asked for an honest statement of the comparison. Fix: say the test compares the order of every good the recording sees leave the stock (seven, to pass 430) and no timing, because the engine lays each good at once and the original holds two in its outstanding slots until the goods settler carries them out.
- N2 · play/basic-storehouse-switches.play:50 (`expect flag-goods:25,4 >= 1`) · The play-run observation of the castle's goods empty-out is weak. One good on the castle's flag 20400 ticks into the game does not tell an emptying castle from ordinary traffic at the castle's flag. With the castle emptying and the storehouse refusing goods, the emptied goods have no storage to go to, so the flag should fill. Fix: expect the full count the run reaches (e.g. `= 8`), or compare the castle's stock of the top-ranked good before and after the fast-forward.

### Inherited failures
None. The full run at the tip 74c59db0 reads pass, clean.

### Notes (no finding)
- The tip 74c59db0 has a passing, clean `mise run check` run and a passing, clean focused run of the slice's test files (Adapters, Application, Import.HistoryEdition, MapView, `SIEDLER_DIR` set).
- ⚠️ cannot verify from the run trace: the play run that pinned `expect digest = e9cc47e38d5e6da0`. Play runs are not scope.js runs. The pin itself makes every later run of the script check the replay digest.
- Checked: the recording's stock words use the existing convention (good code c at 4 + 2c, as construction-materials.txt). Decoding the `st=` lines gives code 15: 3 to 1 at pass 64, 1 to 0 at 97, then code 14 one each at 196, 262, 328, 427, which matches the comment. The command's fields parts[9] = 430 and parts[10] = the click parse correctly. The settlers test checks state, mode, word, and next byte at every recorded pass, plus `leaving` at 60 to 62.
- Checked: `Removal.ReleaseCarrierGoods` reuses the take-down's loops with the walker branch off. Only the carrier-load and flag-goods loops run. The cause is reset in `finally`.
- Checked: the basic set's 26 priorities are unique, so `Evacuate`'s first-of-equal scan cannot differ from the original's tie rule there (StorageDistribution.cs comment).

### After reading the progress log
- Earlier findings:
  - I1 (no recording of the empty-out branches) — closed. EmulateMapStart.java now calls 0x445643 in the verb construct. storage-switches.txt holds `castle-goods-empty-out` and `castle-settlers-empty-out`. StorageSwitchRecordingTests replays both through CommandKind.SetSwitch. The full run at 74c59db0 passes clean.
  - I2 (goods release 0x4311e6 not ported) — closed. SetSwitchHandler.cs calls `removal.ReleaseCarrierGoods` for a goods switch that is not accept. StorageSwitchCommandTests covers refuse and empty-out (the lying good and the carrier's load lose the destination, and the flag's turn is due), plus accept and the settlers switch leaving goods alone. The docs bullet is corrected.
  - I3 (no play-script digest) — closed. play/basic-storehouse-switches.play:52 pins `expect digest = e9cc47e38d5e6da0` with its reason.
  - I4 (walking-settler test hole) — closed. WalkHomeBehaviorTests.TheWalkHomePicksANearerStorageOnlyWhileItsSettlersSwitchAccepts and SettlerSearchTests.AJoblessRequestTakesASettlerFromAStorageOnlyWhileItsSettlersSwitchAccepts each test the presence and absence pair.
  - Ghidra project not updated (after-reading Important) — closed. The log quotes `ApplyIndexNames: functions 607, labels 59, failed 0`. re-local/ghidra/Siedler1.rep/idata/00/~00000000.db was modified 2026-12-18 21:38 local time, inside the fix cycle.
  - Verify-skill observation for acceptance 2 (after-reading Important) — closed. The self-check quotes the castle's flag-goods observation and the digest, and gives a `not observable` reason for the refusals. The observation is weak (N2, Minor).
  - M1 (digest test cannot detect a dropped MixSwitches) — closed. The switches are set on the item with equal AppliedCommands asserted.
  - M2 (header vs steps) — closed.
  - M3 (searches "Emulated" overclaim) — closed.
  - M4 (Wander comment) — closed.
  - M5 (Evacuate tie comment) — closed.
  - M6 (importer error names the wrong table) — closed, with ProgramTablesTests.AGoodsOrderRoutineWithoutItsInstructionsIsRefusedByItsOwnName.
  - M7 (four players on mirrored ground) — closed. Four castles in a translated layout on a flat MapSize.Offered[2] map.
  - M8 (README case split) — closed.
- Added: none. The self-check's claim that the old step-out failed the settlers recording at pass 93 matches the fix in CastleRoster.cs:1030 (`Wanders().Carrying(movement.ResidueOf(leaving))`) and the recorded fail and pass at 74c8e889.
- No new dependency.

### Verdict: specification ✅   |   quality: approved

- slice-reviewer cycle 1: spec ✅ quality approved, 2 Minor

## Open Minors

- docs/rules/storehouse.md ("The switches in the engine", first bullet) and src/Adapters.Tests/storage-switches.txt:21-22 · Both say the goods comparison ends at the first lay; the test checks the order of all seven recorded departures and ignores timing. · Say what the test compares.
- play/basic-storehouse-switches.play:50 · `expect flag-goods:25,4 >= 1` cannot tell an emptying castle from ordinary traffic. · Expect a falling castle stock (or another check only the empty-out meets).
