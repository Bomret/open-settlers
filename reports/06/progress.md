# Slice 06 — M11 06: New settlers are split over the storages, and player totals count every storage (#657)

dispatch: superdev:implementer
- start: slice 06 builds the split of new settlers over the storages (pick, bar bit, knights) and the player totals over every storage.
- survey: grep of the test tree on SettlerSupply/SettlerSupplies/Census/SettingsTask/EmergencyCheck/RecruitHandler found SettlerSupplyTests, SettlerSupplyRecordingTests, ComputerCensusTests, EmergencyProgramTests, EmergencyStateTests, GameBench (builds the supply); extend them, delete none.
- REA: no MCP rea tools used; the routines were read from the dump (0x44333d, 0x428a75, 0x42abed) and from `emulate.py disasm:` (0x474a71, census loop over the storage table).
- failing run 1: compile error in my new test (Equal with because:); fixing the test.
- failing run 2: the 5 new tests fail on setup (a storehouse's item takes passes; freed castle item crashes Idle of its waiting settlers), fixing the test setup.
- failing run 4: new tests fail (setup nodes; supply makes a settler with storage -1 for a player with no storage = expected RED); probing nodes, using flags 19,9 and 14,10.
- decision: JoblessCount (+0x40) is written where this slice creates settlers (supply +1, knight -1, castle's first settlers +1 per jobless job); request decrements and job-21 entry increments stay with slice 04.
- failing runs 17-20: expected RED for census (one item read) and recruit (castle item read); recruit now uses the settler's own storage and wraps +0x40 as 16 bits.
- failing run 22: gold-storehouse mismatch at pass 32 (harness stands the first turn); compare from pass 97 on, documented in the test.

Self-check — build
- AC1 "New settlers and knights appear in the storages the emulator gives, over a run with a castle and two storehouses, a barred storehouse included": covered. Demand: the original's pick (0x44333d); work: `SettlerSupply.Pick`, replayed against `storehouse-supply.txt` (split-empty-first, split-fewest, split-barred, split-knights: settler bytes incl. byte 14 and node, timer, words +0x36/+0x38/+0x40 of every item) in `StorehouseSupplyRecordingTests`; logic tests in `SettlerSupplyTests`. Wrong implementation rejected: always picking the first item (split-fewest alternates), ignoring bit 2 (split-barred), picking by weapons without the fallback pass (owed stays 1/2, settlers still made in the no-weapon games).
- AC2 "A player with no storage gets no new settler, and the game runs on": covered. `SettlerSupplyTests.APlayerWithNoStorageMakesNoSettlerAndTheGameRunsOn` (before the change a settler was made with storage -1 and `Idle` threw). Wrong implementation rejected: dereferencing the castle or falling back to the empty item.
- AC3 "The census, the settings task, the emergency check, and the morale match the emulator with goods and gold in a storehouse": census covered (`census-mixed` has several items of one player, `ComputerCensusTests` allocates one item each; before the change it failed at the stock words), settings covered by the per-storage summaries (`SettingsTask`) and `recruit-*` recordings with two storages (`PlayerEconomyTests`); the recording `settings-recruit-two-storages` is replayed through `ComputerMilitary.Plan` as before, but no test runs the SettingsTask glue against several storages (concern); emergency covered (`warn-storehouse-*`: the original reads the castle's item only, +0x108); morale covered (`gold-storehouse`, compared from pass 97, see the stand-in in the test).
- Run trace: the increments' failing runs precede their commits (448fa139 after the SettlerSupplyTests failures; d928e16c after the census/recruit failures). The recording replay `StorehouseSupplyRecordingTests` passed on its first run (an oracle over code the previous increment committed), the emergency and gold scenarios were green at once for the emergency (the castle-only rule already held) and went red once for gold.
- implementer: DONE_WITH_CONCERNS, 68976664..38e95376
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues

#### Critical (must fix)

- src/Application/CastleRoster.cs:179-183 (with src/Adapters.Tests/StorehouseTests.cs:253-271) · The castle's first settlers now raise the castle item's `JoblessCount` once per jobless job. `ConstructionWorld.CastleJobs` holds 5 `Jobless`, and no engine path in this range lowers the word for them, so in `StorehouseTests.World(site: false)` the castle item keeps `JoblessCount == 5`. The tail's countdown (`CastleRoster.cs:272`, `building.WorkerInside && item.JoblessCount == 0`) then never moves. `TheTailCountsTheJoblessRequestDownAndStartsItAgainAtFive` asserts that `seen` contains 0, and `seen` stays `[5]`, so the test fails at the tip. No recorded run covers `StorehouseTests`: the final run filters to the changed test classes only. I worked this out from the code and did not run the test (reviewers run no tests). · Why it matters: the full verification command goes red, and the slice changes the observed behavior of the shared tail without a test that pins the new behavior. · Fix: run `StorehouseTests`. Then rewrite that test against the original's rule: the countdown falls only where the item holds no settler without a job. For example, use a world whose castle holds no jobless (`castleSettlers: ConstructionWorld.CastleJobsWithout(new Jobless())`), or a storehouse item with word 0. Add a case where a castle holding jobless settlers keeps its countdown, and give the reason in the commit.

#### Important (should fix)

- src/Application/CastleRoster.cs:405-430 (`PostDefender`, the castle handler `0x42e7e0`) · When the handler makes a knight of a settler without a job, it takes a sword and a shield but leaves `storage.JoblessCount` unchanged. In the dump of `0x42e7e0` (decompile lines 134-142), that branch takes 1 off the item's word `+0x40` along with `+0x36` and `+0x38`. This handler is part of the castle's own turn, so it is outside the request side that slice 04 owns. `SettlerSupply.Pick` now reads the word, so every defender the castle makes from a jobless settler leaves the castle overcounted by 1 for good, and new settlers drift to the storehouses where the original would put them in the castle. `docs/rules/new-settlers.md` (Departures) does not list this writer either. · Fix: lower the word by 1 as a 16-bit value where the knight is made, add a logic test (castle with a jobless settler, a sword, a shield, and a wanted defender: the word falls by 1), and name the handler among the writers in `docs/rules/new-settlers.md`.
- src/Application/SettingsTask.cs:133-147 · Test hole: no test runs the per-storage summaries of the settings task with more than one storage. `ComputerSettingsTaskTests` only changed its constructor call, and `ComputerSettingsTests` feeds `ComputerMilitary.Plan` directly. If `SettingsTask` read only the first storage, or put every jobless settler in every summary, no test would fail. That leaves the settings-task part of acceptance item 3 ("the settings task ... match the emulator with goods ... in a storehouse") unbacked at the engine level. · Fix: add a test that builds a game with a castle and a storehouse, puts weapons and waiting jobless settlers in each as the `settings-recruit-two-storages` recording gives them, runs the task, and checks the recruit count the task sends against the recording.

#### Minor (nice to have)

- src/Application/SettlerSupply.cs:182,189 and src/Application/CastleRoster.cs:182 · These writes change `JoblessCount` as a plain `int`, while `RecruitHandler.cs:55` wraps the same word to 16 bits. A word at `0xffff` that the supply or the roster raises reads 65536 and not 0 (the tail's `== 0` test at `CastleRoster.cs:272`, `Words` in the recording test). Only `Pick` casts to `ushort`. · Fix: wrap every write of the word to 16 bits, or make the property a `ushort`.
- src/Application/StorageItem.cs:35 · The `JoblessCount` setter went from `internal` to `public`. Every production writer is in Application, so the wider setter appears to serve only `StorehouseSupplyRecordingTests` in Adapters.Tests (line 135). That widens the public surface for a test (INV-0012 keeps internals to the library's own test project). · Fix: set the word through a test helper in Application, or say why the setter must be public.
- src/Application/EmergencyCheck.cs:11-12 · The original reads the item that player word `+0x108` names. The engine reads the player's first item (`StorageTable.Of`), which becomes a storehouse's item once the castle item is freed and a storehouse remains. The comment and `docs/rules/emergency-program.md` record this as an engine choice. The spec asked for planks, stones, and pay-back over every storage; the slice correctly found that the original counts the castle's item alone. That is a justified deviation, and this Minor covers only the freed-castle edge. · Fix: name the edge as a departure, or read the castle's item by its building.
- src/Adapters.Tests/SettlerSupplyTests.cs (`AStorageThatBarsNewSettlersGetsNoneAndKeepsItsOwn`) · The name claims the barred storage keeps its own settlers, but the storage holds none and the test asserts only `JoblessCount == 0`. · Fix: give it a waiting jobless settler and assert that it stays, or rename the test.
- docs/rules/new-settlers.md (bar status line) · The status cites `split-fewest` as confirming the bar, but that game has no barred item. Only `split-barred` sets bit 2. · Fix: cite `split-barred` alone.

### Simplicity
- SettlerSupply.cs:206: yagni: `item.BuildingSlot < 0` skip guards an item without a building, which no storage of a running game is (every item is placed with its building). Drop the clause; the original has no such condition.
net: -0 lines possible.

### After reading the progress log
- Added: Important, implementer's self-check for AC1 and AC2 (progress.md lines 15-16) · This is a `behavior` slice and a verify skill was handed (`.claude/skills/verify/SKILL.md`), but the self-check quotes no observation of the running game for the split of new settlers or for a player with no storage. It cites tests only. · Fix: run the verify skill on a game with a castle and a storehouse (and one with the storages removed), and quote what was observed, or give a `not observable` reason.
- The log's AC3 concern ("no test runs the SettingsTask glue against several storages") confirms the blind-pass test hole. It stays Important.
- The log's decision (line 10) assigns request-side decrements to slice 04. It does not cover the castle handler's knight change (`0x42e7e0`), which is not a request. The Important finding stands.
- No new dependency in the diff. Nothing to verify under Dependency verification.
- Notes: the tip `38e95376` has a passing run on a clean tree over every changed test class (`--since 68976664`). `GoldenTests` passed on a clean tree at `d928e16c`, and the later commit changes docs only. `StorehouseTests` and the play-script tests have no recorded run at the tip. ⚠️ Cannot verify from the diff: the request-side writes of `+0x40` (slice 04) and the entry of job 21 (`0x43cc5f`). Until those land, the castle's word only grows in a running game.

### Verdict: specification ❌   |   quality: changes-needed
- slice-reviewer cycle 0: spec ❌, 1 Critical, 3 Important, 5 Minor, 1 cut
- controller: Minor 5 (public JoblessCount setter) is kept public: slice 04 and the Adapters.Tests recording replays set the word across the assembly boundary (INV-0012 lets no other test project see internals); the fix only states the reason in the doc comment.
dispatch: superdev:implementer
- failing run (fix 1): TheTailCountsTheJoblessRequestDown... fails as the review says (castle word 5); rewriting it against the original's rule.
- failing run (fix 2): new defender test fails, no knight posted in 2000 ticks; reading HandleCastle for its gate.
- failing run (fix 3): the two new settings-task tests failed on the castle's own 5 settlers without a job counted; they take a job in the test setup now.

Self-check — fix cycle 1
- F1 (Critical, tail test): covered. Claim: "the castle item keeps JoblessCount == 5, so seen stays [5]". Now: `TheTailCountsTheJoblessRequestDownAndStartsItAgainAtFiveWhereTheItemHoldsNoSettlerWithoutAJob` runs on `castleSettlers: CastleJobsWithout(new Jobless())` (word 0, asserted) and `TheTailKeepsTheCountdownWhileTheItemHoldsASettlerWithoutAJob` asserts `seen == [5]` with the word positive; StorehouseTests 11/11 green in the final run. Wrong implementation rejected: a tail that counts down regardless of the word fails the second test.
- F2 (Important, PostDefender): covered. Claim: "the knight branch leaves +0x40 unchanged". Now `storage.JoblessCount--` after the weapons are taken; `ADefenderMadeOfASettlerWithoutAJobTakesItOffTheItemsCountOfThem` was RED (expected 2, found 3) before the fix. Wrong implementation rejected: no decrement (the RED), or a decrement on the waiting-knight branch (the test makes the defender of a jobless settler only; a waiting knight is none there). Docs: military-settings.md and new-settlers.md Departures name the handler.
- F3 (Important, settings-task hole): covered. Two tests in ComputerSettingsTaskTests: `...CountsOnlyTheStoragesOfTheComputerPlayer...` (recording settings-recruit-two-storages: castle 4/4/12 recruits 2, the other player's item 9/9/8 must not count; every-item-of-every-player would give 10) and `...SumsTheSettlersAndWeaponsOverEveryStorage...` (castle 1/1/8 + storehouse 5/5/4 gives 2; first storage only gives 0, every settler in every summary gives 6). Note: the recording's second item belongs to player 2, so the recorded case tests the player filter; the same-player case uses the original's rule with made-up numbers. These pin existing behavior and passed on their first run (no RED rule applies).
- F4 (Important, verify skill): `play/basic-storehouse-split.play` (committed), run through `mise run play`, exit 0. AC1 observed: after 40000 ticks the `list` shows 116 settlers without a job in state 0x01 on the castle's node 24,3 and 97 on the storehouse's node 25,1 (`jobless waits-in-castle`), and `expect-at 25 1 jobless` / `expect-at 24 3 jobless` held: new settlers are split over both storages. AC2 (a player with no storage): not observable, no play step removes a player's last storage (the castle's fall is slice 10's); `SettlerSupplyTests.APlayerWithNoStorageMakesNoSettlerAndTheGameRunsOn` covers it.
- F5 (Minor, 16-bit): covered. `StorageItem.JoblessCount` is a `ushort`; the `++`/`--` writers (SettlerSupply, CastleRoster, RecruitHandler, PostDefender) wrap, the cast in `Pick` is gone.
- F6: covered. The public setter's doc comment states why (other test projects and the request side set it; INV-0012).
- F7: covered. `docs/rules/emergency-program.md` names the freed-castle edge as a departure.
- F8: covered by the rename to `AStorageThatBarsNewSettlersGetsNone` (asserts what the body checks).
- F9: covered. The bar status cites `split-barred` alone.
- F10: covered. `item.BuildingSlot < 0` is gone from the pick.
- Trace: the RED runs (tail test, defender test) precede their commits a28e2477 and c76c03a6.
- implementer fix 1: DONE_WITH_CONCERNS, 38e95376..4a3daee8
dispatch: superdev:slice-reviewer

## Review — cycle 1

### Issues

#### Critical (must fix)

None.

#### Important (should fix)

None.

#### Minor (nice to have)

- play/basic-storehouse-split.play:1-8 · The header comment is copied from `play/basic-storehouse.play`. It describes the storehouse's keeper walking in and becoming its goods settler ("so the game holds a second one beside the castle's own"), but this script asserts nothing about the keeper and never checks `castle-settler = 2`. The script exists to show the split of new settlers. The header tells the reader what the script proves, so it overstates it. · Fix: cut the header to the split it checks (the site is built, then after 40000 ticks a settler without a job waits on each storage's node), or add `expect-count castle-settler = 2` if the keeper is meant to be part of the check.

### After reading the progress log
- Added: none.
- Raised: none.
- Earlier findings:
  - Critical, tail countdown test (`StorehouseTests`) — closed. `TheTailCountsTheJoblessRequestDownAndStartsItAgainAtFiveWhereTheItemHoldsNoSettlerWithoutAJob` runs on a castle with no settlers without a job and asserts the word is 0. `TheTailKeepsTheCountdownWhileTheItemHoldsASettlerWithoutAJob` asserts `seen == [5]` with a positive word. The dump of `0x42e7e0` line 207 reads `+0x40 == 0` as the gate. `StorehouseTests` is in the final run, which passed at 4a3daee8 on a clean tree.
  - Important, `PostDefender` leaves `+0x40` unchanged — closed. `CastleRoster.cs:432` sets `storage.JoblessCount--` only on the branch that makes a knight of a settler without a job. That matches dump `0x42e7e0` lines 140-142. `KnightOccupationTests.ADefenderMadeOfASettlerWithoutAJobTakesItOffTheItemsCountOfThem` asserts the word falls by 1 and the swords fall by 1. `docs/rules/military-settings.md` and the Departures in `docs/rules/new-settlers.md` name the handler.
  - Important, no test of the settings task over several storages — closed. `ComputerSettingsTaskTests` adds two tests. One uses the inputs of `settings-recruit-two-storages` (src/Application.Tests/computer-settings.txt:64) and checks the player filter. The other uses made-up values with two storages of one player, and its expected 2 rejects both a first-storage-only reading (0) and an every-settler-in-every-summary reading (6). Both tests are in the passing final run.
  - Important (added after reading), no verify observation for AC1/AC2 — closed. The self-check quotes a play run of `play/basic-storehouse-split.play` (116 settlers without a job on the castle's node, 97 on the storehouse's), and the script's `expect-at 25 1 jobless` and `expect-at 24 3 jobless` back that claim. AC2 carries a `not observable` reason (no play step removes a player's last storage) and is covered by `SettlerSupplyTests.APlayerWithNoStorageMakesNoSettlerAndTheGameRunsOn`. The script has one storehouse and no barred one, because no control sets the bar yet (slice 07). The recording `split-barred` covers the barred case.
  - Minor, 16-bit writes — closed. `StorageItem.JoblessCount` is now `ushort`, so every production writer wraps (`SettlerSupply.cs:182,189`, `CastleRoster.cs:182,432`, `RecruitHandler.cs:55`), and the cast in `Pick` is gone.
  - Minor, public setter — closed, as the controller decided. The doc comment at `StorageItem.cs:34-38` states the reason.
  - Minor, emergency check's freed-castle edge — closed. `docs/rules/emergency-program.md` names it as a departure.
  - Minor, misnamed bar test — closed. It is renamed `AStorageThatBarsNewSettlersGetsNone`.
  - Minor, `split-fewest` cited for the bar — closed. The status now cites `split-barred` alone.
  - Simplicity cut, `BuildingSlot < 0` — applied. Every production `Allocate` is followed at once by `Anchor` (`PlaceCastleHandler.cs:63/82`, `CastleRoster.cs:243`), so no item that the pick can reach lacks a building.
- Notes: the final run at the tip 4a3daee8 reads `pass` on a clean tree. It covers every changed test class, plus GoldenTests, PlayScriptTests, and RepositoryContentTests. ⚠️ Cannot verify from the diff: the request-side writes of `+0x40` and the countdown starting at 0 (slice 04). The merge reconciles them.

### Verdict: specification ✅   |   quality: approved

- slice-reviewer cycle 1: spec ✅ quality approved, 1 Minor

## Open Minors

- play/basic-storehouse-split.play:1-8 · The header comment is copied from `play/basic-storehouse.play`. It describes the storehouse's keeper walking in and becoming its goods settler ("so the game holds a second one beside the castle's own"), but this script asserts nothing about the keeper and never checks `castle-settler = 2`. The script exists to show the split of new settlers. The header tells the reader what the script proves, so it overstates it. · Fix: cut the header to the split it checks (the site is built, then after 40000 ticks a settler without a job waits on each storage's node), or add `expect-count castle-settler = 2` if the keeper is meant to be part of the check.
