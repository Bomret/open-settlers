# Build sites

This note records how the program judges a node of the map when the player points at it: whether a flag, a
building, or the first castle may be put there. The click handlers, the build marker on the screen, and the
computer players all ask the same routine. Addresses and routine names are in the
[Program index](program-index.md#castle-and-build-sites); the castle itself is in [Castle](castle.md).

## The evaluator

**Status:** confirmed for the routine and its results, **inferred** for the names of the result values.

`BuildSite_Evaluate` at `0x44b6e6` takes the node in the player block (column at `+0xfc`, row at `+0xfe`),
clears the two result bytes at `+0x100` and `+0x101`, and leaves its judgment there, with a height at `+0x102`.
The engine calls the three values the node state, the site, and the height (`BuildSiteResult`). The node state is a
`NodeStanding`. Its values are 0 not judged, 4 on a road, 5 flag south-east, 6 road south-east, and 7 free. The site is a `SiteClass`.
Its values are 0 none, 1 flag, 2 mine, 3 small, 4 large, and 5 castle. **Inferred:** every `NodeStanding` name and every `SiteClass` name
but the mine. The program confirms the values and the tests that write them. The comparisons of the verdict's numbers are named predicates: `BuildSiteKinds`, `BuildSiteResult.IsSite`, and `AllowsFlag`. The original's numbers appear only
at the edge, in `BuildSiteEncoder`, for the emulator captures. Two helpers hold
copies of the middle of the routine (`0x44ba52`, `0x44bd72`); they give the same results, entered from other
callers, and the engine ports the one routine.

It reads the 37 nodes that lie within three steps of the node, in the order of the spiral table: the node
itself, its six neighbors (east, south-east, south, west, north-west, north), the 12 nodes of the second ring,
and the 18 of the third. The routine at `0x41f6a5` turns the spiral table into the offsets of those nodes once
at the start of a game. **Emulated:** the harness (`site:N:S0,S1,S2`) ran the evaluator on every node of nine
maps, the sizes 1 to 3 for three seeds each, and the engine's results match on every node
(`src/Adapters.Tests/Buildings/build-sites.txt`). The command `castle:N:S0,S1,S2:L:x,y:sites` places a castle and
runs the evaluator again on every node for the player who now owns territory; five such maps match as well
(`castle-sites.txt`). The nodes of the castle and of its flag are left out of both comparisons, because their
objects take the flag and building branch that the engine does not hold. A `# <name> <command>` line above each block
of the two files names the command that prints it; a run of that command again, reduced as the file's preamble states,
gives the block (checked on the reference build).

Each node holds, among others, these bytes: the flag byte (record A byte 0), the height byte (byte 1: the low 5
bits are the height, the top 3 the owner), the terrain byte (byte 2: the upper triangle in the high nibble, the
lower in the low nibble), and the object byte (byte 3: the low 7 bits are the object code). The owner of a node
is the player's number plus 4, or 0 for a node nobody owns. The class of an object code is the size byte of
the program's table (`0x41e640`; `ProgramTablesImporter` reads it from `Siedler1.exe` at run time, and the rules read it through `RuleTables.ClassOf`): the code 1 is a flag (class 3), the codes 2 to 4 are buildings (classes 4, 5,
and 6, the castle), the generated trees and stones are classes 1 and 2, and no other object is a class 3 or more.

## The node state

**Status:** confirmed.

The node must be owned by the asking player. The castle bit is byte 2 bit 0 of the player's block, and `Castle_Place` sets it.
If it is set, the owner bits of the node equal the player's number plus 4. If it is not, they equal 0. Otherwise nothing is judged and all three values stay 0. A node whose
object is a flag or a building is judged from the flag and building tables; the engine holds none yet and gives
0 for those nodes.

For a node with no such object, the node state is:

- 4 if the node has any of its low six flag bits set, unless those bits are exactly 2 or exactly 0x10, in which
  case nothing is judged;
- else 5 if a flag stands on the south-east node (its object class is 3);
- else 7 if the flag byte of the south-east node has no low six bits set;
- else 6.

A node whose own object is a tree or a stone (class 1 or 2) ends here with the site 0.

## The site

**Status:** confirmed for the conditions; the meaning of the site values is **inferred** from where they are
used (the site 2 is **confirmed** as the mine's: `0x42d207` of `Building_Free` asks for it where the size table says mine, [Mining buildings](mining-buildings.md#the-mine-site)) (`0x442244` puts a flag where the site is not 0 and the node state is 4, 6, or 7: **emulated** by the harness verbs
`flag` and `castle` with sites on the pairs 6.0, 6.1, 7.0, 7.1 to 7.5 and 0.0, none of the node states 4 and 5 occurs
on those maps, so those two are read from the routine only; `0x442630` puts the first
castle where the node state is 7 and the site is 5).

The conditions follow one another, and the judgment ends, with the values reached so far, at the first one that
fails. A terrain code is water when its low two bits above bit 1 are clear (codes 0 to 3). The triangles named
are those of the node's own tile (upper and lower), the lower of the west tile, both of the north-west tile, and
the upper of the north tile: the six triangles around the node.

1. The node's own object has class 0 (otherwise the judgment ended with the node state, site 0).
2. At least one of the tested triangles is not water: both of the node's own tile, the lower of the west tile,
   both of the north-west tile, and the upper of the north tile.
3. A flag on a node of the first ring ends the judgment for node state 4. With no flag there and a player with
   a castle, the site becomes 1, and a node of state 4 ends the judgment here.
4. No node of the first ring holds a building (class above 3). Unless the node state is 5, the south-east node
   holds no object at all.
5. None of five nodes holds a flag: the east and south neighbors and the second-ring entries 7, 8, and 14 of
   the spiral.
6. The upper triangle of the east tile, the lower of the south tile, and both triangles of the south-east
   tile are not water, and all six neighbors have the node's owner.
7. The six triangles around the node are each plain land (codes 4 to 7), or at least one is mountain (codes 11
   to 14), or at least one is another kind (water, shore, snow). Another kind ends the judgment. Mountain ends it
   with the site 2 for a player with a castle (the decompiler's listing of this store shows 0; **Emulated:** the
   harness reads 2 on every such node). Plain land only lets the site rise to 3 for a player with a castle.
8. Each neighbor of the first ring has the class 0, 1, or 3, and each of the 12 nodes of the second ring has a
   class of 4 or less.
9. The node's own tile and the north-west tile hold code 5 in both triangles, the west tile's lower triangle and
   the north tile's upper triangle hold code 5 (the plain meadow of the generator).
10. The heights of the 12 nodes of the second ring differ by less than 9 (the largest minus the smallest).

If every condition holds the site is 4, or 5 for a player without a castle, and the height is the weighted mean
of the node (counted twice) and its six neighbors, divided by 8 and then kept between the second ring's largest
height less 4 (not below 0) and its smallest plus 4, and at least 1.

A large building site can wait for its digger. It has the map object code 3, it is under construction, and its progress word is 0. Where such a site lies within the third ring of the node, its target height widens the range of condition 10. [The digger](digging.md#a-site-that-waits-in-the-build-site-evaluator) has the rule and its run. The evaluator also
sets bit 1 of the player block's byte `+3` when it starts, and on some of its paths clears bit 1 or sets or clears bit 0; the bits change no
result. No drawing routine reads them. Bit 1 is read by `View_HandleClick` (`0x440c24`), `Road_ClickStep` (`0x443f62`), and
the computer player (`Ai_UpdatePlayer`, `0x474da3`). Bit 0, which marks a building of type 11, 21, 22, or 24 nearby, is read
by `Building_Free` (`0x42cf9d`) and the computer player. The build-site overlay (below) keeps byte `+3` as it found it. The engine keeps both bits for a computer player: `BuildSite.Evaluate`, handed the player's `OpponentFields` (`opponent`), writes them into `OpponentFields.SiteBits`, and the survey reads them ([Computer survey](computer-survey.md#the-survey)). A call that hands none, such as a person's placement or the overlay, writes no byte.

## The build-site overlay

**Status:** confirmed for the nodes, the markers, the toggle, the drawing, and the draw order of the markers.
Confirmed also: two sprite lists come above the markers. The first is the road cursor; what the second shows is open. The
meaning of the four images is **inferred** from what they show.

The overlay shows, on the nodes of a view, what the evaluator allows there. `Render_DrawViewOverlay` (`0x450a35`) runs
`Render_DrawViewLayers` (`0x450a56`) for each view. That routine draws the build markers through `BuildHelp_DrawMarkers`
(`0x450ae7`) only while bit 6 of the view's byte 0 is set. It draws them before the view's other sprite lists. Those lists
come above the markers.

**The draw order.** `Main_Loop` (`0x425a10`) runs `Render_DrawMapView` (`0x44d38d`) and then `Render_DrawViewOverlay`.
`Render_DrawMapView` draws each row's tiles and objects and then the row's settlers (`Render_DrawViewRows` at `0x44d3ae`,
`Render_DrawRowSettlers` at `0x44ffe7`). So the markers lie above the terrain, the map objects, the buildings, and the
settlers. Two sprite lists come above the markers. `Render_DrawCursorList` (`0x450f6e`) draws up to seven entries of the list at
view `+0xa4`: the road markers of road mode ([Roads](roads.md#the-road-markers)). `0x450a8f` draws the list at view `+0x1aa`, with its
count at `+0x1ae`. What the second list shows is **open**. The engine draws only the road
markers above the build markers (see "In the engine").

**The nodes.** `BuildHelp_DrawMarkers` walks the view's whole window of nodes, row by row, each row in two halves of
alternate nodes, and runs `BuildHelp_DrawRowMarkers` (`0x450d85`) for each half. The node position wraps at the map size.
It judges each node for the view's player (the player block at view `+0x82`), with that player's castle state, as a click
of that player would. It saves the player's node and result (`+0xfc` to `+0x102`) before the walk and puts them back after
it, and `BuildHelp_DrawRowMarkers` keeps the player's byte `+3` across each call of the evaluator. So the overlay changes no
state that the game reads.

**The marker for each judgment** (`BuildHelp_DrawRowMarkers`):

| Node state | Site | Marker |
| --- | --- | --- |
| 0 to 3 | any | none |
| 4 | 0 | none |
| 4 | 1 to 5 | 47, a flag |
| 5 to 7 | 0 | none |
| 5 to 7 | 1 | 47, a flag |
| 5 to 7 | 2 | 48, a mine |
| 5 to 7 | 3 | 49, a small building |
| 5 to 7 | 4 or 5 | 50, a large building |

The site 5, the castle site of a player without a castle, draws the large-building marker. A node that nobody judges, such as
a node of another owner, keeps the evaluator's cleared result and draws nothing.

**A node that holds a flag or a building.** The evaluator's flag branch ends with the node state 1 or 2, and its building
branch (`BuildSite_EvaluateBuilding`, `0x44bd72`) starts with the node state 3. The castle (class 6) leaves the node state 0. So
the overlay draws no marker on a node that holds a flag, a building, or the castle. The engine's 0, 0, 0 for those nodes
gives the same picture.

**The drawing.** A marker is drawn through `Gfx_DrawSpriteBase320` (`0x44de9a`), the entry number 320 plus the marker:
367 to 370 of `loca/SPAD.PA`. The position is the node's screen position, raised by the node's height (the low 5 bits of
the height byte) times 4 pixels. A marker whose raised position lies above the view or below its bottom edge is skipped.
`Gfx_DrawSpriteBase320` draws the sprite through `Gfx_DrawSpriteTransparent` (`0x4062e0`) and nothing else, so the original
draws **no shadow** under a marker. REA shows that the only callees of `BuildHelp_DrawRowMarkers` are `BuildSite_Evaluate`
and `Gfx_DrawSpriteBase320`. The only callee of `Gfx_DrawSpriteBase320` is `Gfx_DrawSpriteTransparent`. The four entries
show:

- 367: a small flag on a pole, 6 by 11 pixels.
- 368: a mine, a small pit head with a dark entrance, 9 by 14 pixels.
- 369: a small house with a pointed roof, 11 by 11 pixels.
- 370: a large building with two towers, 16 by 10 pixels.

**The toggle.** `View_Setup` (`0x41f86b`) clears view byte 0 at the start of a game, so the overlay starts off. The
engine's Build help button turns off at the start of each game, a new seed or size included.
`View_RunButtonAction` (`0x440d23`) flips bit 6 and asks for sound 8 on the second-button gesture over a road, flag, or
building button, where the view shows its button bar (byte 1 bit 1) and road mode (byte 1 bit 7) is off. `View_HandleClick`
(`0x440c24`) holds the same toggle on a path not traced. Opening a panel clears the bit (`View_HandleClick`,
`View_RunButtonAction`, `Castle_PlaceFromClick` at `0x442630`).

**The cache.** `BuildHelp_DrawMarkers` sets view byte 0 bit 7 after a walk. `BuildHelp_DrawRowMarkers` stores each node's
marker in the buffer at view `+0xda`. While bit 7 is set, the next frames read the stored markers. They judge no node.
`Render_RedrawViewBase` (`0x427133`) clears bit 7. It redraws the view's base after the view moves. `Flag_PlaceFromButton`
(`0x442244`) also clears bit 7. The engine does not hold this cache.

**A flag marker where a flag click refuses.** The node state 5 with the site 1 draws the flag marker. That state means a flag
stands on the south-east node, and the flag button places a flag only where the node state is 4, 6, or 7.
`Flag_PlaceFromButton` holds that rule. `BuildSiteResult.AllowsFlag` holds it in the engine. So the marker promises a flag that a click refuses. The
engine shows the original's marker.

## Placing a building

**Status:** confirmed for what `Building_Place` (`0x449a63`) writes and for the node states it takes. The click of a building panel that reaches it is a **stand-in**, because the original's click is not recovered (below).

A building comes with its flag. `0x449a63` takes a slot of the building table and, unless the node state is 5, a slot
of the flag table. Where the node state is 5, a flag stands on the south-east node and the building takes it. Otherwise
the routine writes a new flag on the south-east node as the flag placement does ([Flags](flags.md)): the flag object,
the flag bit, the deposit moved to the neighbors, and the new slot as the node's link. The player then joins that flag
to the others with a road.

**The node states.** `0x449a63` has two callers, and no player's click is one of them: the placement at the start of a
mission (`0x41f2d2`), which takes the node as the evaluator leaves it, and the end of a building's timer (`0x42cf9d`),
which judges the node again and places a building only where the node state is 5, 6, or 7. So the program places a
building on a node of state 5, 6, or 7. The building buttons of the game view (actions 2, 3, 4, `0x11`, `0x12`, and
`0x17` of `0x440d23`) only open the building panels. The click on a panel's building is not recovered. The engine's build panel is a **stand-in**. It asks for the building that the toggle names on the node. Its judgment is that of `0x42cf9d` (below).

**What `0x449a63` writes.** The routine reads the building's type from the word at `+0x27a` of the game state. It reads the object code, 2 or 3, from its caller. It takes a building slot and writes the item of a building site. The item's bytes are:

- The node's offset, 4 bytes.
- Byte 4: the type shifted left by 2, with bit 7 set. Bit 7 is the mark of a building under construction.
- The word at 6: the slot of its flag plus one.
- The progress word at 12: 1 for the object code 2 and 0 for the object code 3.
- The word at 14: the height the evaluator left at `+0x102`.
- Bytes 16 and 17: the planks and the stones the type needs. They come from the table `0x449f18`, which holds two bytes for each type 0 to 0x17.
- No worker, no fill, and a status of 0.

On the map, the routine does these steps in order:

1. It moves the deposit of the building's node to the nodes around it (`Flag_MoveDeposit`, `0x449f58`, as for a flag).
2. It writes the object code, 2 or 3, the flag byte bits `0x42`, and the building's slot as the node's link.
3. The flag's node takes the flag, or the road split, as above. Its flag byte takes the building's mark `0x10`.

The routine also notes the slot of the first woodcutter, sawmill, and stonecutter of a player in the player block, at `+0x166`, `+0x168`, and `+0x16a`. It does so where the player block's byte at `+0x163` has bit 0 clear. That byte holds the flags of the emergency program, which `Player_CheckWarnings` (`0x42abed`) runs for every player, and the slots are its bookkeeping of the first three sites ([The emergency program](emergency-program.md)). The engine notes them for a player whose program is on, and the take-down of a building clears the slot that names it (`0x462ad5`).

**Confirmed, emulated:** the harness placed a sawmill, a woodcutter, a stonecutter, and a forester on four nodes of one game. It used `b@x,y,T` of the verb `remove` and `building-sites.txt`. The map bytes, the flag items, and the building items match the engine's (`BuildingSitePlacementTests`).

## The building types

**Status:** confirmed for the table values and the handlers' jobs. The names are **inferred** (INV-0006).

The size table (`0x42d307`) holds one byte for each type 0 to 0x17. The byte says what a type needs of the site: 0 is a mine (site 2), 1 is a small building (a small, large, or castle site, 3 to 5), and 2 is a large building (a large site, 4). `Building_Free` (`0x42cf9d`) reads it to judge a node again. The needs table (`0x449f18`) gives the planks and the stones.

The jump table of the type handlers is at `0x42cd1d`. It holds 8 bytes for each type. The bit `0x20` is set while the building is under construction. It sends the building to `0x42d55f` instead of the type's handler. The table names the work of each type. The handler asks for a settler of a job (`0x42be63`) with the tool of a good.

| Type | Name | Size | Planks, stones | Handler | Job, tool | Finished sprite (object) |
| --- | --- | --- | --- | --- | --- | --- |
| 2 | woodcutter | small | 2, 0 | `0x42d945` | job 5, tool stock word `0x2a` (good 21) | 168 |
| 4 | stonecutter | small | 2, 0 | `0x42d987` | job 7, tool stock word `0x2e` (good 23) | 169 |
| 9 | forester | small | 2, 0 | `0x42d9c9` | job 8, no tool | 170 |
| 0x11 | sawmill | large | 3, 2 | `0x42da0b` | job 6, tool stock word `0x2c` (good 22) | 160 |

The six food types (1, 0xc, 0xd, 0xe, 0xf, and 0x10) are in [Food buildings](food-buildings.md#the-six-types); the same two tables give
their sizes and needs, and `BuildingPlacement` places each by the rules of its size.

The names of types 4, 9, and 0x11 are **inferred** from the sizes, the needs, the jobs, and the game's manual. A stonecutter needs a pick, a sawmill worker needs a saw, and a forester needs no tool. The slices that build each type's work confirm the name from the goods it puts down:

- Type 4 is **confirmed**. His worker lays the stone, good 10, on the flag ([Stonecutting](stonecutting.md#the-building-and-the-job)).
- Type 9 is **confirmed**. His worker puts the saplings `0x67` and `0x68` on nodes of meadow ([Forestry](forestry.md#the-building-and-the-job)).
- Type 0x11 is **confirmed**. His worker takes the logs the building holds and lays the plank, good 8, on the flag ([Sawmilling](sawmilling.md#the-building-and-the-job)).

The object numbers are the first instruction of each type's draw stub (`0x44e329`, the jump table `0x44e3aa`). The engine draws a finished building with it.

**The site that has not started** (emulated: `site-draws.txt`). A building under construction other than the castle goes through the common part of the draw routine, from `0x44fa79`. The castle under construction does not ([The castle under construction](construction.md#the-castle-under-construction)). The routine tests the progress word. A word of 0 draws the object 144 and nothing else (`0x44fa69`). That is a large site waiting to be levelled. Any other word first draws the piles of goods delivered, of which there are none yet. It then draws the object 145 (`0x44fbf9`). That holds for a small site, and for a large one once its ground is levelled. The stages that follow are in [The builder](construction.md#drawing-a-site).

**The start of a mission** places a building through the same routine. The caller is `0x41f2d2`, which calls it at `0x41f2f6`. The type is the one at `+0x27a`. The object code is 2 for type 0xb and 3 for any other. The evaluator result is the same.

The start then finishes the building:

- Byte 5 gets bit 4, and byte 4 loses bit 7.
- The item's word at 14 takes the pointer of the flag item.
- The building's settlers are created inside it. There are 3, 6, or 12 of them, by type.

That is the entry state a layout's finished-building entry stands on ([Layouts](layouts.md)). The types 0xb, 0x15, and 0x16 are the start's buildings. No type of M4 is one.

**Node state 6: the flag node holds a road.** The state means the south-east node (the building's flag node) has road
bits and no flag. `0x449a63` writes the flag there like any other, then, where the node state is 6, calls the split of
the road on that node (`Road_SplitAtFlag`, `0x4662e2`), as `Flag_Place` does for a node state of 4
([Roads](roads.md#a-flag-on-a-road)). The building's flag therefore stands on the road and cuts it into two roads. The flag's item also takes bit `0x40`
at `+4`, which a placement of any building sets. **Confirmed, emulated:** `building-state6` in `road-splits.txt`
places a building of type 2 on the node 17,5 whose flag node 18,6 is the middle of a road of 4 steps: the road splits as
a flag put there by the button would split it, the node's flag byte takes the building's bit `0x10`, and the new flag
is slot 3.

## In the engine

`BuildMarkers` and `BuildMarkerDraws` (`src/MapView/Drawing/BuildMarker.cs`) turn the evaluator's judgment into a marker and a draw for each node of the player's territory. The game view's Build help button (`src/Viewer/MapViewControl.cs`) toggles them. The view draws the markers above the terrain, the objects, the buildings, the settlers, the work-area tint, and the white line of a road being drawn. The reach markers of the work-area overlay ([Controls](../controls.md#work-areas)) and the road markers of a road being drawn lie above them ([Roads](roads.md#the-road-markers)). `ReachMarkerDraws` (`src/MapView/Drawing/ReachMarkerDraws.cs`) takes a gatherer's fit from the same markers.

`OpenSettlers.Application.Buildings.BuildSite.Evaluate` (`src/Application/Buildings/BuildSite.cs`) is the evaluator. The engine departs from the program in one place. A node with a flag or a building object gives 0, 0, 0 (above). The code 3 height term reads the building table. The flag button and the building placement hand that table to `BuildSite.Evaluate`. `BuildSiteResult.AllowsFlag` is the flag button's rule. The flag placement is in [Flags](flags.md).

`BuildingPlacement` (`src/Application/Buildings/BuildingPlacement.cs`) is `Building_Place`. The command `PlaceBuilding` carries a `BuildingType` and places a building site (`BuildingPlacement.PlaceSite`). No command places a finished building. A small type is placed on a small, large, or castle site, which are the sites 3 to 5. A large type is placed on a large site, which is the site 4. The node state must be one of three. State 5 is a flag south-east with no building. State 6 is a road south-east. State 7 is a free node. `BuildingPlacement.Types` lists the original's types it places; the storehouse comes after the large castle. `BuildingPlacement.PlaceableOf` returns the types it places for a catalog. These are the original's types, then every other building type of the catalog but the castle, sorted by stable name. A command that names another type, or none, is refused. The size and the needs come from `RuleTables.SizeOf` and `RuleTables.NeedsOf`. `ProgramTablesImporter` reads `0x42d307` and `0x449f18`.

The engine puts the flag down where the node stands with a road south-east or free (6 and 7). For a road south-east it splits the road under the flag (`Removal.SplitRoad`) before it sets the building's mark (bit `0x10`) at the flag. So the mark is never read as a road bit.

A building site is a `Building` whose `Site` is set and whose `Constructing` is true. `BuildingSite` holds the planks, the stones, and the target height. The progress word is 1 or 0. A finished building has no `Site`. The click's map bytes and the items are those of `building-state6` (`RoadSplitTests`) and `building-sites.txt` (`BuildingSitePlacementTests`).

A building site asks for its builder, not its type's worker. The type's handler (`CastleRoster.HandleBuilding`) runs for a finished building only. The pass of the building table sends a building under construction to `0x42d55f` (`SitePass.Turn`). That routine asks for job 3 ([The builder](construction.md#the-request-for-a-builder)).

**Stand-in:** a layout's finished-building entry calls `Game.PlaceFinishedBuilding`. It places the same building finished, with no site and the progress word 0. It logs the placement among the applied commands as the placement command that the M3 layouts used, so their digests are unchanged. The original's finished building also has status bit 4, the progress word as placed, and the pointer of its flag item at byte 14. The engine's building has none of these.
