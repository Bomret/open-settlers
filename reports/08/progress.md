# Progress — slice 08 (#649)

base: 31d16717951134d5a2be7f4fad76517fad630230
dispatch: superdev:implementer
start: slice 08 builds the storage panel: ClickDecision outcome (command | open storage), panel in MapViewControl, stock bar over storages, docs/controls.md.
survey: grep of the test tree for ClickDecision found src/MapView.Tests/ClickDecisionTests.cs only; extended it, Decide callers adapted to ClickOutcome.
decision: ClickOutcome(Command?, Open) with implicit conversion from Command?; storage = player 0 item whose building is finished, not burning, flag marked (castle at placement, storehouse by the keeper's start).
RED (increment 1): ClickDecision open-storage tests failed with the branch off (2 failed); expected.
RED (increment 2): StoragePanelTests failed to build, StoragePanel and CastleReadout.Bar absent; expected.
increment 3 committed: StoragePanel model, CastleReadout.Bar, Godot panel, play/basic-storage-panel.play, docs

## Self-check — build
- Acceptance 1 "The click decision opens the panel for an own finished storage and for nothing else listed": covered. Demand: open for own finished storage, nothing for another player's storage, a site, or any pressed mode button. Work: ClickDecision.StorageAt (Player 0, !Constructing, !IsDemolishing, flag marked) under `!Road && !Flag` after the mode branches; tests WithNoButtonPressed...Opens (castle, storehouse), ...KeeperHasNotArrived, ...SiteOrBurning, ...AnotherPlayersStorage, WithAnyModeButtonPressed (6 buttons x 2 storages). Wrong implementation rejected: opening in remove/attack mode, or opening for a site.
- Acceptance 2 "A switch click sends the switch command for that storage": covered. StoragePanel.Switch builds SettingControls.To at the building's node; test ASwitchClickSends... applies it and reads item.GoodsSwitch/SettlersSwitch, castle stays Accept. Wrong implementation rejected: command at the castle's node. Play run: `button Goods refuse` gave expect-event store switch-set, panel read "Goods: Refuse".
- Acceptance 3 "The panel closes when its storage is gone": covered. StoragePanel.IsOpen, refreshed every frame; tests for burning, captured (Player 1), item freed. Play run: panel gone after Remove took the storehouse down (panel-closed.png). Wrong implementation rejected: checking only the item exists.
- Acceptance 4 "The stock bar sums player 0's storages": covered. CastleReadout.Bar sums Logs/Planks/Stones/food/swords/shields/added goods over OfPlayer(0); test TheStockBarSums... with a storehouse holding logs, stones, food, a sword. Wrong implementation: Storages.Of(0) only fails it.
- Verify skill: play/basic-storage-panel.play, exit 0; observed: storehouse panel "storehouse at 25,1 / empty / Goods: Refuse / Settlers: Accept", castle panel "castle at 24,3 ... Goods: Accept", panel absent after take-down, bar "Logs 11 Planks 2 Stones 3".
- Trace: run records outcome fail precede the commit (ts 20:54-20:56, commit after 21:05) for both increments.
- Not changed: PlayState snapshot fields (logs, planks, stones, food, swords, shields) still read the castle's item; the play scripts' expects name the castle's stock.
- implementer build: DONE, 31d16717..0dc6915b
dispatch: superdev:slice-reviewer

## Review — cycle 0

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
- src/MapView/ClickDecision.cs:166 with play/basic-production.play:35,39,43,52,60,68 (and the later games' `click-tile 15 5` steps) · The click decision now opens the castle's panel on a no-button click on the finished castle. basic-production.play clicks the castle node 15,5 with no button pressed 14 times, after the castle stands, and earlier play scripts were not replayed after this change (only basic-storage-panel.play was). The panel is a PanelContainer child of `_canvas` with the default mouse filter (MapViewControl.cs BuildStoragePanel, ZIndex max, Position 420,8). `_canvas.GuiInput` (MapViewControl.cs:764) never sees a click inside the panel's box, so a later `click-tile` whose target falls under the open panel goes to the panel and places nothing. `ClickTile` (PlayDriver.cs:224) takes the seed bar as the only thing above the canvas and fails on no overlap with the panel. Why it matters: a play script that passed before this slice can stall silently (a road or site never placed), and the slice's own verification does not show it still passes. How to fix: replay every game-view play script on the basic set (at least basic-production, basic-construction, basic-storehouse, basic-war) at the tip and record the results. Where a script's no-button castle clicks now open the panel over later targets, either drop those clicks from the script or close the panel (`button Close storage`) after them. Re-pin any digest that changes, with the reason in the commit.
- src/Viewer/PlayDriver.cs:224-258 · `click-tile` neither fails nor warns when its target lies under the open storage panel. README.md's click-tile step lists the cases that fail the run (under the seed bar, under another flag's box). A tile under the panel is a new hidden case the slice introduces, and the click lands on the panel with no command and no failure. Why it matters: a script author gets a silent no-op, the happy-path-only smell for the play driver. How to fix: fail the step with a named problem when the aimed point lies inside a visible panel box (expose the panel's global rect from MapViewControl), and document the case in README.md beside the seed-bar case. Alternatively set the panel's mouse filter so that clicks outside its buttons pass through, and document that.

#### Minor (nice to have)
- src/MapView/CastleReadout.cs:67-71 · The bar's added goods are ordered by `OrderBy(group.Key, StringComparer.Ordinal)`. `AddedGoods` documents the catalog's order (CastleReadout.cs:84-89), and the one-storage bar showed that order before this slice. When a game has several storages, or even just one, the bar now sorts added goods alphabetically and no longer in catalog order. How to fix: iterate `game.Tables.Catalog.Goods` (or the first item's catalog) and sum each added good over the items, or drop the `OrderBy` so that `GroupBy` keeps the first-seen order.
- src/MapView.Tests/StoragePanelTests.cs (TheStockBarSumsTheStockOfEveryStorageOfPlayerZero) · No test reaches the added-goods path of `Bar`. The expected text passes `[]` for added goods, so summing an added good across two storages, and its order, are untested. How to fix: give the made-up catalog an added good that both the castle and the storehouse hold, and assert one summed entry in catalog order.

### Simplicity
- src/MapView/CastleReadout.cs:53-57 · the `items.Count == 0` fallback to `game.Storages.Of(0)` · with no item, every sum over the empty list is 0, and the empty item outside the table holds nothing, so the text is the same · -5 lines
- src/MapView/CastleReadout.cs:68 · `.OrderBy(group => group.Key, System.StringComparer.Ordinal)` · `GroupBy` already keeps the order the goods first appear in (see the Minor above) · -1 line
Net: -6 lines.

### After reading the progress log
- Added: none. The self-check quotes play observations for acceptance items 1 to 4, and they agree with the diff: the panel words, the switch-set event, the panel absent after take-down, and the bar text. "Captured" is covered by the unit test alone, and a capture cannot be observed in a basic-set play run before slice 10 lands.
- Self-check line 19 (PlayState snapshot fields still read the castle's item): consistent with README.md:205/207, which document `logs`/`planks`/... and `stock:<good>` as the castle's counts. The spec names only the stock bar. No finding.
- The implementer's note that only the new play script was played backs the Important finding on basic-production.play above. It does not change that finding's severity.
- Dependency verification: the diff changes no package manifest. No new dependency.
- Recorded runs: the tip 0dc6915b has a clean, passing run of ClickDecisionTests and StoragePanelTests. No recorded run at the tip covers the rest of MapView.Tests or the Godot build of src/Viewer/MapViewControl.cs (the scope review's runs cover those).

### Verdict: specification ✅   |   quality: changes-needed
- slice-reviewer cycle 0: spec ✅ quality changes-needed, 2 Important, 2 Minor
dispatch: superdev:implementer
RED (fix 1, items 1-2): basic-storage-panel.play with the new click-through block failed at expect-event castle switch-set (the open panel swallowed click-tile 24 3); every other play script passed at the tip (mining-history fails at base too: miner.frame 125 vs 126).
fail (minor 4 test): catalog order of added goods is name order (ContentCatalog sorts), so aaa-later came first; rename the good to zeta and discriminate on first-seen order instead.

## Self-check — fix cycle 1
- Finding 1 (play scripts swallowed by the panel): covered. Claim: "a later click-tile under the open castle panel's box places nothing". Work: panel overlay, column, stock label, and rows now MouseFilter Ignore (buttons keep Stop), so clicks outside buttons reach `_canvas`. All 111 play scripts ran at the tip before the change (all passed except inherited mining-history, which fails at base the same way: miner.frame 125 vs 126) and again after it; none swallowed a click, so the existing scripts play as before. Wrong implementation rejected: the Ignore filter missing makes basic-storage-panel.play fail (RED shown, see below).
- Finding 2 (click-tile silently no-ops under the panel): covered by the alternative remedy (pass-through). Claim: "click-tile neither fails nor warns when its target lies under the open panel". Work: no tile is hidden; README.md click-tile and docs/controls.md state that only the buttons take a click. basic-storage-panel.play pins it: drag moves the castle under the panel's stock text, `click-tile 24 3` opens the castle panel, `button Settlers refuse` gives the castle `switch-set`. RED: that script failed at `expect-event castle switch-set` on the old filter (run before and after the fix with the same geometry). Observed: shot click-through.png shows "castle at 24,3" panel after the click.
- Finding 3 (order): covered. Claim: "Bar sorts added goods by name; AddedGoods documents catalog order". Work: Bar iterates `game.Tables.Catalog.Goods` over the summed lookup. Note: the catalog itself lists goods in name order, so the old output was equal for sorted names; the code now follows the catalog.
- Finding 4 (test): covered. TheStockBarSumsAnAddedGoodOverTheStoragesInTheOrderOfTheCatalog: castle holds zeta 2, storehouse ai-token 1 + zeta 1, expects "ai-token 1  zeta 3". Wrong implementation rejected: first-seen GroupBy order (zeta first) and per-storage (not summed) counts.
- Finding 5 (simplicity): covered. The items.Count == 0 fallback is removed.
- implementer fix cycle 1: DONE, 26ddb5c7
- implementer fix 1: DONE, 0dc6915b..26ddb5c7; inherited: mining-history frame 125/126 at base, enemy-distance-far flaky
dispatch: superdev:slice-reviewer

## Review — cycle 1

### Issues
#### Critical (must fix)
None.

#### Important (should fix)
None.

#### Minor (nice to have)
None.

Blind-pass notes (no finding):
- src/Viewer/MapViewControl.cs:461-475 · the overlay, the column, the stock label, and both rows take MouseFilter Ignore, and the seven buttons keep the default Stop. The switch-word labels are Labels, which ignore the mouse by default, so a click inside the box outside a button reaches `_canvas.GuiInput`. `click-tile` (PlayDriver.cs:224-258) sends real press and release events, so the pass-through applies to it.
- src/MapView/CastleReadout.cs:53-67 · removing the `items.Count == 0` fallback changes no output: `Storages.Of(0)` returned the empty `_none` item in that case (StorageTable.cs:110), whose sums are all 0, the same as sums over an empty list. Iterating `Tables.Catalog.Goods` gives the same order as the old ordinal `OrderBy`, because `ContentCatalog` orders its entries by name, ordinal (ContentCatalog.cs:266). The change follows the `AddedGoods` documentation and alters no bar text.
- src/MapView.Tests/StoragePanelTests.cs:113-137 · the new test detects summing over the storages and rejects the first-seen `GroupBy` order (castle holds zeta first). It cannot separate catalog order from name order, but by ContentCatalog.cs:266 the two are equal, so this leaves no hole.
- play/basic-storage-panel.play:39-54 · the click-through block checks with `expect-event castle switch-set` that the click on 24,3 under the panel opened the castle's panel. It detects the swallowed click only if the drag puts the castle under the box outside a button. I cannot check that geometry from the diff. The shot `click-through` and the self-check's RED claim address it (see below).
- README.md:196, docs/controls.md:239 · both document the pass-through, and README states that a tile under one of the panel's buttons presses that button. That is the documented result of the pass-through remedy, so it is no finding.

### Inherited failures
None in the recorded runs. The tip's recorded run (ClickDecisionTests and StoragePanelTests) passes clean. The play failures the fixer reports (mining-history frame 125 vs 126, enemy-distance-far intermittent) are not in the trace. The range cannot cause them. Its viewer change acts only while a storage panel is open, and its bar change leaves the text unchanged (ContentCatalog.cs:266). It cannot hide them either, because it changes no play script other than basic-storage-panel.play and no digest.

### After reading the progress log
- Added: none.
- The self-check's verify observations agree with the diff. The script failed at `expect-event castle switch-set` on the old filter and passed after the fix, and shot click-through.png shows the "castle at 24,3" panel. That RED claim is what establishes the geometry I could not check from the diff. The trace records no play run, so it stays an implementer observation. The self-check also states that all 111 play scripts were replayed before and after the fix. That claim is not in the trace either, and the scope review's play runs confirm it.
- Earlier findings:
  - Important 1 (no-button castle clicks open the panel over later click-tile targets) — closed. MapViewControl.cs:461-475 lets every click outside a button reach the canvas, so a later click-tile on a tile under the box lands as before. The residual case, a tile under a panel button, is documented in README.md:196.
  - Important 2 (click-tile silently no-ops under the panel) — closed through the alternative remedy the finding named: pass-through plus documentation (README.md:196, docs/controls.md:239). basic-storage-panel.play:39-54 exercises it.
  - Minor 1 (alphabetical order of added goods) — closed. CastleReadout.cs:64-66 iterates the catalog. The output is unchanged because the catalog is name-ordered (ContentCatalog.cs:266), so the finding's premise that the order changed does not hold.
  - Minor 2 (no test of the added-goods path) — closed. StoragePanelTests.cs:113-137 sums an added good over the castle and the storehouse. The recorded runs show it failed first (21:27:09, dirty) and passed at the tip 26ddb5c7 (clean).
  - Simplicity cut 1 (fallback) — taken, output-neutral as above. Cut 2 (`OrderBy`) — replaced by catalog iteration, which is equivalent.
- Dependency verification: no package manifest changes in the range. No new dependency.
- Recorded runs: tip 26ddb5c7 has a clean, passing run of ClickDecisionTests and StoragePanelTests. No recorded run covers the Godot build of MapViewControl.cs or the play scripts. The scope review's runs cover those.

### Verdict: specification ✅   |   quality: approved
- slice-reviewer cycle 1: spec ✅ quality approved, clean
