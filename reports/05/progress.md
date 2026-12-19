# Slice 05 — M11 05: Goods go to and come from every storage (#655)

dispatch: superdev:implementer
- RequestSearchTests: 2 goods-to-storage tests fail (castle flag unmarked in bench); mark bench flag 0 as storage.
- StorageSearchTests site-* failed: recording lacked click state; regenerated, rerun.
- GoodsTransportTests.AGoodLaid...CastlesFlag failed: Chain bench flag 0 unmarked; mark it and add storehouse tests.

Slice 05 start: goods to the nearest storage and the hand-out over every storage (#655).
Survey of the test tree (grep on StorageSearch, StorageDistribution, Destine): StorageDistributionTests, RequestSearchTests, GoodsTransportTests, ExchangeTests, ConstructionMaterialsTests (Install). Extended, none deleted.
Decision: the search for a storage reads the flag's storage mark (Flag.IsStorage, original +0x44 bit 7); the castle's placement now sets it (0x442704 writes 0xc0/0x80). GoodsTransport lost its StorageTable parameter (unused).
Decision: hand-out = player 3..0 per step, side-by-side race labelled by first reacher, hand out from last listed to first (0x42965c). simplicity: lay at once on the storage's own flag, no outstanding slots (existing stand-in); upgrade path is the storage settler's states 12/11.
Decision: recordings use #stores=19,4,0 (harness keeper, no castle carrier) because the castle holds too few carriers for 3 roads plus a keeper; the engine stands the item and mark by hand.
REA not used: the dump held 0x42965c and 0x45d3ea. No dependency added.

## Self-check — build
- Acceptance 1 "Surplus goods go to the storage the emulator's search picks": storage-searches.txt surplus-storehouse (log on flag 18,6 gets destination flag 4 = storehouse flag at pass 527, engine matches every pass 495..899); StorageSearchTests + GoodsTransportTests.AGoodWithNoRequestGoesToTheNearestStoragesFlag... covered. Wrong implementation rejected: the old castle-only search gives destination 1.
- Acceptance 2 "A building site is served from the storages in the order the emulator's hand-out gives, best rank per storage and outstanding slots included": site-tie (castle serves flag 18,6, st 53->52->51) and site-storehouse (castle planks 0: st1 3->2->1, castle stock unchanged) match request words, site fill and both stocks per pass; StorageDistributionTests cover race, last-listed-first, rank growth across levels, unlisted empty storage. Outstanding slots are NOT modelled (stand-in, the checks stop before the first lay): partly covered, reported as concern. Wrong implementation rejected: per-storage independent search (the old Run) would let the storehouse also take flag 1.
- Acceptance 3 "A good on a storage's own flag with no request finds another storage": surplus-storehouse puts a log on the storehouse flag (pass 640, no destination, takes the road) and on the castle's flag (pass 780); GoodsTransportTests.AGoodOnAStoragesOwnFlag... covered. Wrong implementation rejected: an unmarked-start search would route it back to a storage at once.
- Run trace: fail records at 16:10 (RequestSearchTests), 16:33 and 16:38 (StorageSearchTests), 16:40 (GoodsTransportTests), 16:41 (build) precede the commit 17:45; passes follow.
- Verify skill: Stop (no lock, no process), committed tree, play basic-storehouse exit 0 (every expect held), tree clean after.
- implementer: DONE_WITH_CONCERNS, 68976664..2ebb4358b886cde67d96eda7cf86ffd60f22d741
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
- src/Application/StorageDistribution.cs:73-80 · Acceptance 2 names "the outstanding slots included", and the slice does not model them. The original lists a storage only while its second outstanding slot `+0x3b` is 0 (dump `0x0042965c.c` line 79), and each hand-out fills `+0x3a`, then `+0x3b` (lines 526-533). The engine substitutes "its flag holds an empty place" and keeps no slots. So a storage with stock stays listed for up to eight hand-outs, where the original lists it for two until its settler carries a good out. This is the existing castle stand-in, now extended to every storehouse. It is documented, and the acceptance criterion is still unmet. · The spec makes it part of the hand-out order the slice must reproduce. · Fix: model the two outstanding slots on `StorageItem` (fill at hand-out, keep the storage out of the listing while the second is full, and free one where the stand-in lays the good). If laying at once makes the slots meaningless, the controller must strike that clause from the acceptance explicitly. Either way, record a scenario long enough to show a storage held out of the listing.
- src/Adapters.Tests/storage-searches.txt:27-38, src/Adapters.Tests/StorageSearchTests.cs:101-176 · Test hole against acceptance 2 ("in the order the emulator's hand-out gives, the best rank per storage"). Both recorded hand-out scenarios have one site, and only one storage finds it (site-tie: the castle labels the site's flag first; site-storehouse: the castle is unlisted). No recording has two storages that each find a request. That case would exercise a per-storage best rank, last-listed-first hand-out, the growth of every storage's rank after each level, and the 255 cutoff. Only made-up-table tests cover those (StorageDistributionTests.EachStorageServesTheSiteItsOwnSearchReachedFirst...). The race's ordering rules are confirmed in the dump (0x42a0ad loop from +0x278 down; line 249 skip at 0xff), and nothing compares them to the original's output. · Fix: record a construct scenario with two sites, one nearer each storage, both storages holding planks, and compare both stocks and both sites' request words per pass.

#### Minor (nice to have)
- src/Adapters/Simulation/FlagEncoder.cs:44-45 · The `StorageMark` doc says the mark stands "on the flag of a storage whose keeper has started". After this slice the castle's placement also sets it (PlaceCastleHandler.cs:81), so the doc is stale. · Fix: name the castle's placement (0x442704) beside the keeper's start.
- src/Application/GoodsTransport.cs:31 · The storage-mark sentence sits on the `roads` parameter. The mark is read from `flags`. · Fix: move it to the `flags` param doc.
- src/Application.Tests/StorageDistributionTests.cs (ASearchDoesNotPassTheFlagOfAnotherStorage...) · The test name says the storehouse's search does not pass another storage's flag. The mechanism under test is that flag 1 already carries the castle's label. The name misdescribes the rule. · Fix: rename it after the label (first reacher owns the flag).

### Simplicity (first review only)
- src/Application/StorageDistribution.cs:L76: delete: `storage.FlagSlot >= 0` guard. Every item is anchored before the hand-out can run (PlaceCastleHandler allocates and anchors in one command, CastleRoster.HandleStorehouse in one call). Nothing replaces it.
- src/Application/FlagRequestSearch.cs:L17-64: shrink: `Find` is `StorageDistribution.Race` with one start (same level walk, label check, rank test, growth, stop at 0xff). `Find(flags, roads, start, cls, floor)` becomes a one-start call of a shared race, about 40 lines fewer. Only take this if the floor parameter is kept.
net: -41 lines possible.

### After reading the progress log
- Added: Important, progress.md:20 (self-check, Verify skill line) · On this behavior slice the self-check quotes one play run (`basic-storehouse`, exit 0). That script (play/basic-storehouse.play) builds a storehouse and checks its keeper. It sends no surplus good to the storehouse, hands nothing out from it, and lays no good on a storage's own flag, so it observes none of acceptance 1-3. It does not give a `not observable` reason either. · Fix: extend or add a play script whose expects observe a surplus good reaching the storehouse's stock and a site served from the storehouse (or state per item why it is not observable in a play run), and quote the observation per acceptance item.
- Confirmed (no change to findings): the log's own line 17 admits "Outstanding slots are NOT modelled". The Important finding on acceptance 2 stands as written.
- Run-trace note: every `run` record has sha 68976664 (the base) and state `dirty`. None was taken at the reviewed tip 2ebb4358 on a clean tree. No run covers src/Launch.Tests, OpenSettlers.Tests (play digests), or MapView.Tests, though marking the castle's flag and sending surplus goods to keeper-marked storehouses changes every game with a storehouse (e.g. BasicContentSetPlayTests.cs:440, the basic-set play scripts). The scope review's runs must cover them.
- No dependency added (log line 13; the csproj change only adds the fixture). Nothing to verify under Dependency verification.

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 0: spec ❌, 3 Important, 3 Minor, 2 cuts
dispatch: superdev:implementer
- Fix cycle 1: StorageSearchTests sites-both failed three times while building the scenario (flag 14,6 site refused in the engine; later the check ran past the first lay at pass 730); fixed by the sites at 18,6 and 21,8 and passes 700.
- Fix cycle 1 decision: finding 1 (outstanding slots, carry-out) not ported: BLOCKED, see Self-check. REA not used; dump and program index held what the hand-out needs, the carry-out states 11/12 are unrecovered.

## Self-check — fix cycle 1
- Finding 1 (outstanding slots `+0x3a/+0x3b`, acceptance 2 "outstanding slots included"): NOT covered. The slots are emptied only by the storage's goods settler (job 4, states 11/12) carrying the good out. The engine has no such behaviour: storehouse.md says "The keeper's turns in state 12 are not ported", and the routines for states 11/12 are not in the program index. Porting needs the settler states (recover, port, record ~130-pass timings), in WalkBehavior/WalkHomeBehavior/CastleRoster, which this dispatch excludes. Modelling the slots without the carry-out would hold a storage out forever or free it at once, both wrong against the original. Acceptance clause left standing; BLOCKED.
- Finding 2 (no recording with two storages that each find a request): covered. Quote: "record a construct scenario with two sites... compare both stocks and both sites' request words per pass". `sites-both` in storage-searches.txt (castle serves the site at flag 18,6, storehouse the site at 21,8; pass 493: st=52,28 st1=2,3, f2/f4 both 02001000, b3/b4 0100; pass 526 again), compared per pass by `EachStorageServesTheSiteItsOwnSearchReachedFirstAsTheOriginalsHandOutDoes` (request words of both flags, both buildings' fill, castle and storehouse stock). Wrong implementation rejected: a per-storage independent search or first-listed-first hand-out changes which storage's stock falls at 493. RED rule: no failing behaviour (a test hole), no RED test; the new test passes against the existing code.
- Finding 3 (play observes none of acceptance 1-3): covered for 1 and 2, not observable for 3. play/storehouse-goods.play on layouts/storehouse-goods.jsonc, run committed with --fresh, exit 0: acceptance 1 "expect stones = 5" after the stonecutter's stones left flags 14,11 and 11,11 (castle stones stay 5, the old castle-only search would give 6+); acceptance 2 "expect-event store-flag handout cause goods", observed `tick=724 type=handout cause=goods other=flag#3.1 good stone x=11 y=11` (a site at 10,13 served from the storehouse, castle's search cannot pass its flag). Acceptance 3 (a good with no request on a storage's own flag) not observable in a play run: it arises only from a hand-out laid on the flag with a destination or from layout goods at tick 0 before the keeper marks the storehouse flag, so no play step reaches it; StorageSearchTests surplus-storehouse and GoodsTransportTests cover it. basic-storehouse also run --fresh, exit 0. Tree clean before and after (git status --porcelain empty). Wrong implementation rejected: the old castle-only search raises the castle's stones.
- Finding 4 (StorageMark doc): covered. FlagEncoder.cs now reads "on the flag of a storage whose keeper has started and on the castle's flag from the castle's placement (0x442704)". No RED rule (doc).
- Finding 5 (storage-mark sentence on `roads`): covered, moved onto the `flags` param of GoodsTransport. No RED rule.
- Finding 6 (test name): covered, renamed TheFirstSearchToReachAFlagLabelsItSoTheStorehouseFindsNoSiteTheCastleReachedFirst. No RED rule.
- Finding 7 (`FlagSlot >= 0` guard): covered, deleted. No RED rule (cut).
- Finding 8 (shrink Find): covered. `FlagRequestSearch.Find` is `Race(..., [start], ...)[0]`, the floor parameter kept (floor 0 for the good, 0xf for the hand-out); StorageDistribution lost its own Race. Unit tests green unchanged.
- Run trace: the sites-both test failed (fail records at 17:30 and 17:35 before commit c08265c7); the final listed run at c08265c7 passes on a clean tree.
- Final run at c08265c7, clean tree: Adapters.Tests (5 changed classes) 135 passed, Application.Tests (2 changed classes) 25 passed, Launch.Tests 280 passed, MapView.Tests 1107 passed, OpenSettlers.Tests 553 passed 1 skipped, exit 0.
- implementer fix 1: BLOCKED on finding 1 (outstanding slots need the goods settler carry-out, states 11/12); findings 2-8 fixed, 2ebb4358..c08265c7
- controller: operator decided (finding 1, BLOCKED): strike "the outstanding slots included" from #655 and port the goods settler carry-out (states 11/12, +0x3a/+0x3b) in a new slice after 04, before 07. #655 acceptance reworded. 05 re-reviews without finding 1.
dispatch: superdev:slice-reviewer

## Review — cycle 1

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
None.

#### Minor (nice to have)
- play/storehouse-goods.play:15 · The comment says "so the castle's stones stay 0". The castle holds 5 stones, and the next line expects 5. · Fix: "stay 5".
- play/storehouse-goods.play:18-22 · The `expect stones = 5` under "surplus" does not show that the stone reached the storehouse. `flag-goods:11,11 = 0` is already true while the carrier is still on the road from 14,11, so the expect can run before the stone arrives anywhere. The final `expect-event store-flag handout cause goods` is the check that tells the two searches apart: under a castle-only search the storehouse holds no stone and the hand-out is recorded on the castle's flag. · Fix: wait for the arrival before the expect, for example `fast-forward until` an event on store-flag, or a fixed tick past the carry. Otherwise drop the intermediate expect and leave acceptance 1 to the final event.

### After reading the progress log
- Earlier findings:
  - 1 (outstanding slots `+0x3a`/`+0x3b`, Important): closed by the operator's decision, which moves the slots and the carry-out to a later slice and rewords #655's acceptance 2. The docs state the immediate lay as a stand-in and claim no slots: StorageDistribution.cs:23-27 ("The original's two outstanding slots ... are not kept"), construction-materials.md:117, storehouse.md:163-166. The `+0x3b` mentions at storehouse.md:122 and construction-materials.md:96,107 describe the original's rule and are no engine claim.
  - 2 (no recording with two storages that each find a request, Important): closed. storage-searches.txt:42-47 add `sites-both` with two sites, where the castle serves 18,6 and the storehouse serves 21,8 in each cycle (st 53→52→51, st1 →2,3→1,3). StorageSearchTests.cs:107-109 compare both flags' request words, both sites' fill, and both stocks per pass. A shared best rank or a castle search that passes the storehouse's flag would serve only one site and fails the pass-493 line. The hand-out order (last listed first) does not show in this recording, because the two storages serve different sites. The dump confirms it, and a made-up-table test covers it.
  - 3 (self-check quoted no observation of acceptance 1-3, Important): closed. The new play/storehouse-goods.play observes acceptance 2 through `expect-event store-flag handout cause goods`, quoted as `tick=724 type=handout ... good stone x=11 y=11`. It also observes acceptance 1, because that same event fails under a castle-only search (see the Minor above about the weak intermediate expect). For acceptance 3 the self-check gives a `not observable` reason, and the emulator recording `surplus-storehouse` covers it.
  - 4 (StorageMark doc): closed. FlagEncoder.cs:45 names the castle's placement `0x442704` (castle.md:16 cites it).
  - 5 (mark sentence on `roads`): closed (GoodsTransport.cs:30-31).
  - 6 (test name): closed. The test is renamed TheFirstSearchToReachAFlagLabelsIt...
  - 7 (cut: `FlagSlot >= 0` guard): taken (StorageDistribution.cs:73-77).
  - 8 (cut: shrink Find): taken. `Find` is `Race(..., [start], ...)[0]`, and the floor is kept. With one start the per-flag `best == 0xff` skip stops at the same point as the old `while (best != 0xff)`: a rank of 255 found mid-level cannot be beaten by the rest of the level. The result is the same.
- Run trace: run 0mxtax789 at c08265c7, clean tree, pass. It covers the changed test classes, Launch.Tests, MapView.Tests, and OpenSettlers.Tests. GoldenTests is not in the run, and the shared race now carries every good's request search. I traced the logic above and find it equivalent. The scope review's full run must confirm it.
- No dependency added in the range.

### Verdict: specification ✅   |   quality: approved

- slice-reviewer cycle 1: spec ✅ quality approved, 2 Minor

## Open Minors

- play/storehouse-goods.play:15 · The comment says "so the castle's stones stay 0". The castle holds 5 stones, and the next line expects 5. · Fix: "stay 5".
- play/storehouse-goods.play:18-22 · The `expect stones = 5` under "surplus" does not show that the stone reached the storehouse. `flag-goods:11,11 = 0` is already true while the carrier is still on the road from 14,11, so the expect can run before the stone arrives anywhere. The final `expect-event store-flag handout cause goods` is the check that tells the two searches apart: under a castle-only search the storehouse holds no stone and the hand-out is recorded on the castle's flag. · Fix: wait for the arrival before the expect, for example `fast-forward until` an event on store-flag, or a fixed tick past the carry. Otherwise drop the intermediate expect and leave acceptance 1 to the final event.
