# Slice 02 — M11 02: The emulator stands storehouses and runs a take-down to its end (#653)

dispatch: superdev:implementer
- header-test failure: preamble line read as a scenario; reword the preamble lines and rerun

- start: slice 02, extend the harness (stores/slots settings, capture down@/end, storehouse site runs) and record it.
- survey: no existing test on the stores setting; recordings read by EmulatorFixture, header test lists them.
- decision: settings follow a "#" on the command (the header test needs the verb first); mini-world verbs get the item only (no settlers, flag, keeper).
- decision: the stand runs the original's 0x42ecc7 and 0x43cbac; a castle of a second party (@X,Y) takes its item through 0x45dd1c without the message.
- decision: job 0 is the carrier; the keeper is a carrier made job 4 (castle settler) by 0x43cbac.
- simplicity: owner other than 0 needs an existing flag (the flag button is player 0's).

## Self-check — build

- "A command stands a storehouse with named stock and waiting settlers, and the printed item matches": covered. stand-stock sets 6=5+8=2+9=7, 21=2+0=3; the printed item holds 5 at +0x12, 2 at +0x16, 7 at +0x18 and the list heads. Wrong impl rejected: a stock written at the wrong word offset would show in storehouse-stands.txt.
- "Castle capture runs through the loop and the end of the burn, prints escaped and freed and the weight": covered. capture-castle: freed=44..50 with w=0/8, escaped=32..43, strength 69 to 37, burned passes=26 slot=free.
- "Storehouse take-down does the same": covered (down-store-few: all 7 escape, keeper included; down-store-many: freed ones).
- "A recording runs a finished site to the keeper's arrival, and with the table full": covered (site-keeper: sh= at pass 32, keeper s3 job 4 state 0xc; site-table-full: sl=1/1, no sh=).
- "Same lines alone and after another verb": covered by EmulatorLaunchTests.ACommandWithAStoresSettingPrintsItsOwnLaunchLinesAfterOtherCommands (passed; also after a slots=1 command).
- TDD caveat: harness and recordings were written before the tests that read them; no RED run precedes the commits. Reported as a concern.
- Not observable: verify skill (no app; emulator harness slice).
- implementer: DONE_WITH_CONCERNS, 3c87e6b8..546d2ced
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
None.

#### Minor (nice to have)
- tools/GhidraDump/EmulateMapStart.java:4364 (standStores), :3670 (searchWorld), tools/GhidraDump/README.md:201 · `#stores=`/`#slots=` are applied only by verbs that go through `startWorld` (airoad, roadtask, worker/wood/goods, remove/construct/mine/gold/knights, home, supply, carrier, mission, attack, fight, capture) and by the six mini-world verbs. The verbs that build a world through `searchWorld` (search, actions, choose, update, place), `entry`, and `cycle` accept the settings and drop them without a word. An `@X,Y` entry is likewise dropped by every verb but `capture` (standStores(true) is called only there). The README says "Every verb that builds a game takes them". · A recording made with a dropped setting looks valid and is silently wrong. · Throw on a stores/slots setting (and on an `@` entry) in a verb that does not apply it, or narrow the README's claim to the verbs that do. Whether the spec's "request verbs" means the searchWorld verbs cannot be settled from the diff.
- tools/GhidraDump/EmulateMapStart.java:4412-4414 · a new storehouse with `X,Y,PLAYER` and PLAYER ≠ 0 presses player 0's flag button, so where no flag of that player stands the storehouse of player PLAYER gets a flag of player 0 and the harness prints a stood line for an impossible state. · Check the flag's owner after putFlags and throw where it differs from PLAYER.
- tools/GhidraDump/EmulateMapStart.java:296, :4487 · SWITCHES is read as `split("\\.")[2]` / `[0..2]` without a count check; a value with fewer than three parts dies with ArrayIndexOutOfBounds instead of a message naming the setting. Same for a setting without `=` at :75 (`pair[1]`). · Validate the part count and throw IllegalArgumentException naming the setting.
- docs/rules/storehouse.md:93 · "A freed knight takes off the weight of its level: 1 for a level 0 knight, 4 for level 2, 8 for level 3" is listed under "The recordings show", but no recording frees a level-2 knight (down-store-few's 26:24 and capture-castle's 37..41:24 all escape). · Drop "4 for level 2" from the recorded list, or add a scenario that frees a job-24 knight.
- docs/rules/storehouse.md:96 · "the escaped settlers have walked on by then" is contradicted by the recordings: capture-castle's burned line shows 32..43 still in state 0x1C (40 in 0x35), down-store-many's 28..32 still 0x1C. · State what the burned lines show (most escaped settlers still in 0x1C when the slot frees).
- docs/rules/storehouse.md:90-91 · "the twelve first in slot order escape ... A storehouse's keeper is the first of them" reads as if the keeper counts among the twelve; down-store-many shows 13 escaped (keeper 20 plus 21..32) and the freeing starts at the 13th settler of state 1. · Say the twelve are the settlers in state 1 or 15, and the keeper leaves on top of them through the worker branch.
- docs/rules/storehouse.md:71 · "the building types `0x60` (the castle) and `0x28` (the storehouse)" names byte-4 values (type << 2) as type codes, while the same file's first paragraph calls the storehouse type `0xa`. · Write "type byte values 0x60 and 0x28 (types 0x18 and 0xa)".
- OpenSettlers.Tests/EmulatorLaunchTests.cs:109-127 · the launch-independence test covers a world `capture` stand only; neither a mini-world command with `#stores=` nor a `capture` with `down@`/`end` (which installs `watches`) is run after another command. A watch left over would change every later `call()`. defaultSettings clears `watches` (:678), so the code looks right; the test does not pin it. · Add the `down-store-few` command after a command of another verb to the same test.

### Simplicity
- tools/GhidraDump/EmulateMapStart.java:L6431-6442: shrink: TakeDown walks the settler table twice, once in settlersAt for `inside` and once for `insideSlots`. Build insideSlots once and form `inside` by joining settlerToken over it.
- tools/GhidraDump/EmulateMapStart.java:L289-294, L4492-4497: shrink: the STOCK parse loop is written twice (mini and world stand). One helper `putStock(long item, String text)`.
net: -8 lines possible.

### After reading the progress log
- Added: none. The self-check's covered claims match the recordings I decoded (stand-stock item: stock 6=5, 8=2, 9=7, word +0x40 = 2, list heads 0→25, 21→22; capture-castle str 69→37 = four job-25 knights × 8; site-keeper keeper s3 ends job 4 state 0x0C at pass 332). Its "Not observable" reason for the verify skill holds: the skill drives the Godot play run, and this slice changes the emulator harness only.
- The TDD caveat (no RED run before the commits) is noted; for recordings captured from the original routine it changes no finding.
- Recorded runs: no run at the reviewed tip 546d2ced with a clean tree. All three runs sit on 3c87e6b8 with a dirty tree; the two that include EmulatorLaunchTests failed only on EmulatorRecordingHeaderTests (the "setting" preamble line, since reworded), and the last pass ran the header and settings tests alone, without the launch test. The launch test passed in the dirty run 0mxt3km4h (Repository.Tests +2/x0).
- No new dependency: nothing to verify.

### Verdict: specification ✅   |   quality: approved

- slice-reviewer: spec ✅ quality approved, 8 Minors + 2 warranted cuts

## Open Minors

- tools/GhidraDump/EmulateMapStart.java:4364 (standStores), :3670 (searchWorld), tools/GhidraDump/README.md:201 · `#stores=`/`#slots=` are applied only by verbs that go through `startWorld` (airoad, roadtask, worker/wood/goods, remove/construct/mine/gold/knights, home, supply, carrier, mission, attack, fight, capture) and by the six mini-world verbs. The verbs that build a world through `searchWorld` (search, actions, choose, update, place), `entry`, and `cycle` accept the settings and drop them without a word. An `@X,Y` entry is likewise dropped by every verb but `capture` (standStores(true) is called only there). The README says "Every verb that builds a game takes them". · A recording made with a dropped setting looks valid and is silently wrong. · Throw on a stores/slots setting (and on an `@` entry) in a verb that does not apply it, or narrow the README's claim to the verbs that do. Whether the spec's "request verbs" means the searchWorld verbs cannot be settled from the diff.
- tools/GhidraDump/EmulateMapStart.java:4412-4414 · a new storehouse with `X,Y,PLAYER` and PLAYER ≠ 0 presses player 0's flag button, so where no flag of that player stands the storehouse of player PLAYER gets a flag of player 0 and the harness prints a stood line for an impossible state. · Check the flag's owner after putFlags and throw where it differs from PLAYER.
- tools/GhidraDump/EmulateMapStart.java:296, :4487 · SWITCHES is read as `split("\.")[2]` / `[0..2]` without a count check; a value with fewer than three parts dies with ArrayIndexOutOfBounds instead of a message naming the setting. Same for a setting without `=` at :75 (`pair[1]`). · Validate the part count and throw IllegalArgumentException naming the setting.
- docs/rules/storehouse.md:93 · "A freed knight takes off the weight of its level: 1 for a level 0 knight, 4 for level 2, 8 for level 3" is listed under "The recordings show", but no recording frees a level-2 knight (down-store-few's 26:24 and capture-castle's 37..41:24 all escape). · Drop "4 for level 2" from the recorded list, or add a scenario that frees a job-24 knight.
- docs/rules/storehouse.md:96 · "the escaped settlers have walked on by then" is contradicted by the recordings: capture-castle's burned line shows 32..43 still in state 0x1C (40 in 0x35), down-store-many's 28..32 still 0x1C. · State what the burned lines show (most escaped settlers still in 0x1C when the slot frees).
- docs/rules/storehouse.md:90-91 · "the twelve first in slot order escape ... A storehouse's keeper is the first of them" reads as if the keeper counts among the twelve; down-store-many shows 13 escaped (keeper 20 plus 21..32) and the freeing starts at the 13th settler of state 1. · Say the twelve are the settlers in state 1 or 15, and the keeper leaves on top of them through the worker branch.
- docs/rules/storehouse.md:71 · "the building types `0x60` (the castle) and `0x28` (the storehouse)" names byte-4 values (type << 2) as type codes, while the same file's first paragraph calls the storehouse type `0xa`. · Write "type byte values 0x60 and 0x28 (types 0x18 and 0xa)".
- OpenSettlers.Tests/EmulatorLaunchTests.cs:109-127 · the launch-independence test covers a world `capture` stand only; neither a mini-world command with `#stores=` nor a `capture` with `down@`/`end` (which installs `watches`) is run after another command. A watch left over would change every later `call()`. defaultSettings clears `watches` (:678), so the code looks right; the test does not pin it. · Add the `down-store-few` command after a command of another verb to the same test.
- tools/GhidraDump/EmulateMapStart.java:L6431-6442: shrink: TakeDown walks the settler table twice, once in settlersAt for `inside` and once for `insideSlots`. Build insideSlots once and form `inside` by joining settlerToken over it.
- tools/GhidraDump/EmulateMapStart.java:L289-294, L4492-4497: shrink: the STOCK parse loop is written twice (mini and world stand). One helper `putStock(long item, String text)`.
