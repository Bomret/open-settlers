# Settlers and goods in a layout

A layout ([ADR 0009](../adr/0009-layouts-set-up-a-game-by-hand-drawn-map-and-commands.md)) may start settlers and put
goods on flags. The original has no such start. Every settler and good comes about in a run of its routines.

The engine therefore starts a settler only in a state that one of the original's routines writes. Such a state is an
**entry state** ([INV-0005](../invariants.md#inv-0005)). The engine puts a good as the original's put does. Addresses are
in the [Program index](program-index.md#simulation) and refer to the [reference build](AGENTS.md#reference-build). The
entries apply at tick 0 in the order the file lists them, after the castle, flags, roads, and buildings that the file
lists before them.

**Status:** the engine's own form, a stand-in for the layout's file keys. The fields each entry state sets are the
original's. The emulated worker walks ([Settlers](settlers.md#the-walk)) and carrier walks
([Carriers](carriers.md#the-carriers-walk)) confirm them.

## Where a settler comes from

A placed settler is one of the castle's settlers. He is one of the 20 first settlers of the [castle](castle.md), or one the
castle names ([The castle's settlers](#the-castles-settlers)). He waits in the castle in state 1 with the job the entry names.
The [walk](settlers.md#the-walk) lists the states. [Settlers](settlers.md#the-items) lists the
jobs.

The request that sends a worker (`0x42be63`) and the request that sends a carrier (`0x42b455`) empty the castle's entry
in its list of waiting settlers ([the request](settlers.md#the-request)). A placed settler empties it the same way
where it names him. The castle's counter of settlers sent out rises with the request and falls with the departure from
the castle (`0x43dd4a`). A placed settler therefore leaves the counter as it was.

A castle that holds no such settler refuses the entry. A second woodcutter or stonecutter is one the castle does not hold.

The original sends the settler its list names, the one that last took its turn in state 1. The engine takes that
settler where the list names one. **Stand-in:** where the list names none, the engine takes the lowest slot of the
job. This is the case at tick 0, because no turn has run. For a carrier the engine takes a settler of job 0. Else it
takes one of job 21, which is a jobless settler, and makes him a carrier, as `0x42b455` does.

## Entry states

| Entry | Key | Routine that writes it |
| --- | --- | --- |
| Woodcutter, stonecutter, forester, miller, fisher, farmer, butcher, baker, pig farmer, or boat builder in his building | the `buildings` entry of the type (below), the building's node | the entering of `Settler_Walk` (`0x4398ea`), which hands over to `Settler_PassDoor` (`0x43c96b`, then `0x43cf15`) |
| Carrier waiting on his road | `{"job": "carrier", "state": "waiting-on-road", "x", "y", "direction"}`, a flag of the road and the direction the road leaves it | `Carrier_WaitAtEnd` (`0x43bc52`), after the road's entering in `Settler_Walk` (`0x4398ea`) |
| Boatman waiting on his water road | `{"job": "boatman", "state": "waiting-on-road", "x", "y", "direction"}`, as for the carrier | the same routines |

The miller is a settler without a job that the castle makes the miller (the request names no tool). He is walked in as
the forester is, and his start routine `0x43d33d` then asks for grain ([Milling](milling.md)). The baker is made the
same way, and his start routine `0x43d3d9` asks for flour ([Baking](baking.md)). The pig farmer is made and walked in
the same way. His start routine `0x43d179` asks for grain too and sets the pigs the farm holds to one ([Pig
farming](pig-farming.md)). The boat builder is made of a settler without a job and a hammer where no boat builder waits.
He is walked in as the farmer is, and his start routine `0x43d475` then asks for planks ([The boat
builder](boat-builder.md)). The woodcutter is in state 4 at the hut's node, with the step through the door just taken.
The timer holds the step's time. The target holds the part of it that the door's speed leaves. The stamp holds the
clock, and the mode is 255.

The carrier is in state `0x42` on the node of the road next to the flag at the road's far end. The far end is the end
that the castle is not reached from first. The entry is refused for a road of one step, whose carrier never waits
([Carriers](carriers.md#the-carriers-walk)).

**The woodcutter and the stonecutter.** The mission start (`0x41f2d2`) creates a building's settlers inside the finished building, so a
woodcutter's or a stonecutter's finished-building entry stands his worker in the building and the `settlers` list has no entry for
either. The stonecutter's goes on at `0x43cfdd` into the search for a heap, state `0x15` ([Stonecutting](stonecutting.md)), and the
forester's, a settler without a job made the forester, at `0x43d009` into the search for a node, state `0x13` ([Forestry](forestry.md)). The
farmer's, a settler without a job made the farmer with a scythe, goes on at `0x43d311` into the search for a field, state `0x21` ([Farming](farming.md)). The
entry takes the settler through the entering of `0x4398ea`. The hut's status gets bit 6, which
means it has its worker, and loses bit 7, which means a worker is on the way. The hut's worker is the settler. The
settler stands on the hut's node, and the node's settler word names him. The hut asks for no second worker, because
`0x42d945` tests bits 6 and 7 of the status. The engine refuses the entry where a settler stands on the hut's door or on its flag.

At his next turn the door routine (`0x43c96b`) lets him out into the search for a tree
([Woodcutting](woodcutting.md#the-start-at-the-hut)), which is state `0x12`. The walk would leave some fields that no
later routine reads before it sets them, such as the heading. Those fields hold the castle's values.

**The carrier.** The entry names the road by one of its flags and the direction. The road is a land road with no
carrier or carrier on the way, and land roads join it to the castle. The settler takes these fields
([Carriers](carriers.md#the-carriers-walk)):

- Job 0, state `0x42`, and the node next to the far flag.
- The timer `0x3f` and the frame `0x6e` plus the direction the road leaves that flag.
- The low byte of the stamp, which is that direction less 6.
- The mode, which is that direction, and the target, which is that flag's slot.
- No settler word on the node.

**The boatman.** The entry names a water road, and the settler takes the carrier's fields with job 1. He is a waiting
boatman of the castle, else one of its settlers without a job together with one boat of its stock
([Carriers](carriers.md#the-boatman)). A boatman on a land road and a carrier on a water road are refused with the entry
named. So is a boatman the castle cannot give.

Both ends of the road count one carrier in the low nibble of their road bytes, and bit 7 is clear (`0x4398ea`). A good
at either end of the road then sends him on at his next turn (`0x42ff81`).

## The castle's start parameters

**Stand-in.** The `castle` entry takes two optional keys, each a whole number from 0 to 40: `stockLevel`, the start stock level of its
player, and `rate`, the player's settler rate. The original takes both from the player's start parameters, which the free-game screen's
bars set from 0 to 40 ([Castle](castle.md#the-start-stock), [New settlers](new-settlers.md)).

- `stockLevel` picks the goods the castle holds. For a computer player it also feeds the goal condition that reads the level
  ([Computer survey](computer-survey.md)). Where the entry also names its exact goods with `stock`, the castle holds those goods,
  and the goal condition still reads `stockLevel`.
- `rate` sets how often the player's settler supply makes a settler.

Each player has its own values. Without a key the player takes the value that the layout's seed draws. Any other value fails the read with
`<file>: <entry>: stockLevel must be a whole number from 0 to 40`, or the same for `rate`, and no game starts. The keys are taken on
the castle entry only. A flag entry that names one fails as an unknown key. `layouts/start-parameters.jsonc` and
`play/basic-start-parameters.play` show three players with their own values.

## The castle's goods

**Stand-in.** The `castle` entry takes an optional `stock` key. It is an object of good names and counts, such as
`{"scythe": 1, "butcher-knife": 1, "grain": 1}`. The castle then holds exactly those counts and 0 of every other good.

The start stock of the seed's level or of the entry's `stockLevel` plays no part in these goods. Nothing is taken from the named counts for the castle's
construction or for the tools of the first settlers. Later deliveries and takings of any good count as for a castle placed with
its start stock. An empty object leaves the castle with no goods. Without the key the castle holds its
[start stock](castle.md#the-start-stock). The original has no such start.

The names are the stable names of the goods of the game's content catalog (ADR 0020). The original's 26 goods have the same
stable names on the install and on the basic content set. A name that only an object, a job, or a building type has is not a
good. `stone` names both an object and a good, and under `stock` it is the good. The castle keeps its 20 first settlers. The key
is taken on the castle entry only. A flag entry that names it fails as an unknown key.

The name is checked when the layout is built, against the goods of the game's content catalog, since the catalog is unknown while
the file is read. A name the catalog lacks is refused with `<file>: castle: stock: the good <name> is no stable name of a good of
this content set, use <names>`, and no game starts.

The read fails with a problem that names the file and the castle entry, and no game starts. These cases fail it:

- a name given twice;
- a value that is not an object;
- a count that is not a whole number from 0 to 50000, the most a count of the castle's stock holds.

## The castle's settlers

**Stand-in.** The `castle` entry takes an optional `settlers` key. It is an object of job names and counts, such as
`{"jobless": 1}`. The castle then holds its castle settler and then exactly the named settlers. The castle settler is job 4 in
slot 0, and he builds the castle. The named settlers follow in the order the file names them, each job's together. They wait
in the castle in state 1, as the 20 first settlers do.

Without the key the castle holds the 20 first settlers. With `settlers` and no `stock`, the castle keeps the start stock as the
original leaves it after equipping its 20 first settlers. An empty object leaves the castle settler alone, and the castle is
still built. The original has no such start.

The names are the stable names of the jobs (`Job.Named`). They are the same on the install and on the basic content set. These
jobs have a name:

- `carrier`, `boatman`, `digger`, `builder`, and `woodcutter`
- `sawmiller`, `stonecutter`, `forester`, and `fisher`
- `pig-farmer`, `butcher`, `farmer`, and `miller`
- `baker`, `boat-builder`, and `jobless`
- `miner`, `smelter-worker`, `toolmaker`, and `weaponsmith`
- `geologist` and `converter-worker`
- the knights, `knight-level-0` to `knight-level-4`.

A building type's name is not a job's. `mill` and `sawmill` are no job's names, and `woodcutter` names the job. A job the engine
does not port has no stable name (`UnportedJob`), so no layout names it. The castle settler, `castle-settler`, cannot be named. The key is taken on the castle entry only. A flag entry that names it fails as an unknown key.

Requests take a named settler as they take a first settler ([Where a settler comes from](#where-a-settler-comes-from)). A
building takes a settler of its job first. Else it takes a settler without a job and the job's tool from the castle's goods. A
land road takes a named carrier before a settler without a job. A water road takes a named boatman first. Else it takes
a settler without a job and a boat.

A finished-building entry can name a worker that the named settlers and goods cannot give. The load then fails with the
problem "the castle holds no ... for the building".

`layouts/castle-contents.jsonc` and `play/castle-contents.play` show a castle of two carriers and one settler without a job.
The layout has two sawmills. The first takes the settler without a job, and the second finds no settler.

The settler table of a map holds a count of places that depends on its size (`SettlerTable.SizeOf`). The game keeps one place
free, so the table is full one place early (`SettlerTable.IsFull`). The castle settler and the named settlers together fit in
the places left.

The load fails with a problem that names the file and the castle entry, and no game starts. These cases fail it:

- a name that is no job's;
- `castle-settler`;
- a name given twice;
- a value that is not an object;
- a count that is not a whole number from 0;
- counts that, with the castle settler, are more than the places left in the settler table.

## Goods

`{"x", "y", "place": 0 to 7, "good": "grain"}` puts the good, given by its stable name, on the place of the flag at the node,
as `Flag_PutGood` (`0x436b46`) does. A number, or a name the game's content catalog lacks, is refused with a message that
lists the names the content set knows. Every one of the original's 26 goods loads, the shield included. The place's destination is cleared and the flag's goods bit is set. The next turn of the flag's
goods then gives the good a destination and a direction ([Goods at a flag](goods.md#the-turn-of-a-flags-goods)).

The original's put takes the first empty place and checks nothing. The layout names the place. The engine refuses a
node with no flag, a place outside the flag's 8 places, and a place that holds a good. A good of the list counts as no
[good made](statistics.md#the-goods-made): no worker made it.

## Finished buildings

`{"type": <stable name>, "x", "y"}` in the `buildings` list stands a finished building
of that type on the node. The original's types have these stable names: `woodcutter-hut`, `stonecutter-hut`,
`forester-hut`, `sawmill`, `fisher-hut`, `farm`, `baker`, `mill`, `pig-farm`, `butcher`, `guard-hut`, `watchtower`,
`large-castle`, `storehouse`, and `boat-builder`. The basic set names the same ones
(`content/basic/rules/buildings.jsonc`). The name is checked when the layout is built, against the building types of the
game's content catalog. The reason is that the catalog is unknown while the file is read. A name the catalog lacks, a
build-panel name, a number, or the name of the castle is refused with
`<file>: buildings[i]: the building type <as written> is no stable name of a building type of this content set, use <names>`.
The entry stands with its flag south-east of it. The entry state is the building the original's mission start leaves:
`0x41f2d2` places it through `Building_Place` (`0x449a63`, at `0x41f2f6`) and finishes it ([Build
sites](build-sites.md#the-building-types)). The placement and its refusals are those of the building site, since the
evaluator judges the node the same way. A node that holds no site for the type's size, or no room for the flag, fails
the load with the entry named. A type the placement does not build (the castle, any other name; the food types are in
[Food buildings](food-buildings.md), and a mill's miller, a fisher's fisher, a farm's farmer, a baker's baker, and a pig
farm's pig farmer are placed as below, the other food buildings' workers not yet) fails the build as above. An entry
with no type fails the read, naming the entry's shape. A storehouse entry stands the keeper in as the other workers are.
A carrier the castle gives walks in and steps through the door (`WalkBehavior.StandWorkerInHut`). Then the storehouse's
first turn at the first pass takes its item ([Storehouse](storehouse.md#in-the-engine)). **Stand-ins:** the finished
building has no status bit 4 and no pointer in its item. Its progress word is 0, so the digests of the M3 layouts stay
(`Game.PlaceFinishedBuilding`). Its object code is 2 for the small types, following the size-table caller `0x42cf9d` of
`Building_Place`. The mission start writes 2 only for type `0xb` and 3 for every other type. The woodcutter's worker is
the castle's woodcutter, and the stonecutter's the castle's stonecutter, walked in as above. The mission start creates a
new settler. The forester's worker is a settler without a job that the castle makes the forester (the request's second
way, no tool, [Forestry](forestry.md)), walked in the same way. The fisher's worker is the castle's settler of job 11,
walked in as the woodcutter's is ([Fishing](fishing.md)). The farmer's is a settler without a job and a scythe from the
castle's stock (the request's second way with its tool; a castle whose stock holds no scythe refuses the entry, so the
castle's start stock level must hold one: the seed of `layouts/farm.jsonc` draws 38). The butcher's is made the
same way with the butcher's knife (good 19). He is walked in as the farmer is. His start routine `0x43d275` then asks
for pigs ([Butchering](butchering.md)); `layouts/butcher.jsonc` uses the seed of the farm layout. The sawmill stands
with no worker inside: its worker comes through the building's worker request as the game runs
(`CastleRoster.HandleBuilding`, [Sawmilling](sawmilling.md#the-building-and-the-job)). A player's command places a
building site and never a finished building.

## Knights in a military building

A finished-building entry of a guard hut, a watchtower, or a large castle can name `knights`, shaped as the castle's `settlers`:
`{"knight-level-0": 2}`. The count runs from 1 up to the building's room. The knights are the castle's own (INV-0005); a [second
party's](#a-second-partys-buildings) are created in their building. They leave the castle's waiting
settlers, so the castle's count falls by as many.

Each knight stands inside the building in the state the mission start writes for an occupied building's settlers (`0x41f2d2`). The state is in
[Territory](territory.md#occupied-buildings-in-a-layout). The building is then occupied, and the territory update runs for it. So the layout's territory includes what it claims.

The load fails and names the limit for more knights than the room or than the castle holds. It also fails for `knights` on a type with no room for knights.
An entry without `knights` stands a building that claims nothing.

## Players

**Status:** the engine's own form for the keys, a stand-in. Each player has a storage of its own, so a layout can give
more than one player an economy (INV-0020).

The `castle`, `flags`, `roads`, and `buildings` entries take `"player"`, a whole number from 0 to 3 (0 by default). The
`castle` key also takes a list, one castle entry per player: `"castle": [{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": 1}]`.
A list entry takes the keys of the single entry. The file refuses with the entry named (`castle[1]`, `flags[0]`) and no
game starts:

- a `player` that is no whole number from 0 to 3;
- two castle entries of the list for one player. A file holds one `castle` key, so the list is the only way to name a player's castle twice (a second `castle` key is refused as given twice).

The layout reads the whole file before it applies an entry, and fills the game's setup ([Layout.Setup](#in-the-engine)) from it:
player 0, and every other player an entry names, is named in the setup. A player with building entries and no castle
entry is a second party ([below](#a-second-partys-buildings)), which is not in the game. Every other player is in the game
with an economy: its castle, flags, roads, and buildings are placed as player 0's are, and a finished building's worker
comes from the player's own castle. The setup decides this, not the place of an entry in the file, so a player's
buildings may come before its castle entry. A building entry placed before its player's castle stands refuses as player
0's does ("the castle must stand").
A castle entry of player 1, 2, or 3 also takes `"computer": {"character": 1 to 11, "intelligence": 0 to 40}`, which makes the
player a computer player ([Computer player](computer-player.md)). A computer player is in the game with an economy and runs the
49 phases of a game with a computer player. The file refuses with the entry named and no game starts. The refusals are a `character` or `intelligence`
outside its range, missing, or no whole number, an unknown key inside `computer`, a `computer` that is no object, and a `computer` on player 0's
castle, whether the castle is a single object or a list entry. A person plays player 0. Another entry (flags, roads,
buildings) takes no `computer` key, so the key is an unknown key there. A computer player and a second party may share a game. A layout
with no `computer` key loads and plays as before. The key is a stand-in of the engine's own form. The original takes both from the free game's settings.
`layouts/two-players.jsonc` gives two players the same woodcutter, sawmill, and roads on mirrored ground, 16 rows apart.
`layouts/computer-opponent.jsonc` makes player 1 a computer player of the character 3 and the intelligence 40, 10 columns from a guard hut of player 0.
`play/computer-opponent.play` checks, in the game view with the History Edition's art and rules, that it builds, grows its territory, and attacks player 0, and
`play/basic-computer-opponent.play` checks the same on the basic content set (the guard hut is captured).
`src/Launch.Tests/ComputerOpponentLayoutTests.cs` runs both headless to the tick bound each script ends at and pins the digest of each set.
`layouts/computer-storehouse.jsonc` is the same layout with a seed that lets the computer player build a storehouse on the basic content set
(`play/basic-computer-storehouse.play`).

## A second party's buildings

**Status:** the engine's own form for the key, a stand-in. The placement and the knights are the original's mission start
([Military buildings](military-buildings.md#a-second-partys-buildings)).

A finished-building entry of a player with no castle entry (`"player": 1`, for example) belongs to a second party, as the enemy of the training mission 6
does. The second party has no castle, no storage, and sends no commands: `Game.Apply` refuses a command whose player is not in the game, and a second party is not. Its buildings are
military buildings (`guard-hut`, `watchtower`, `large-castle`, or a type the content set gives room for knights).

The knights are created inside the building, not taken from the castle (INV-0005, as amended). With no `knights` object the building is filled
as the original fills it, to its full room with knights of level 0. With `knights` (the object of knight job names and counts, as above) it holds
those knights, the levels a stand-in, up to its room. The building is occupied and claims territory for player 1 through the territory update.
Where both parties' claims meet, the update gives the node to the party of the higher weight and to player 0 on a tie.

The entry names a node the placement judges for player 1 where the original's mission start has given the nodes round it to the party: a node that
nobody owns is the second party's, and a node of player 0 refuses the entry. The entries of one file refuse with the entry named and no change:

- a `player` outside 0 to 3 ([Players](#players));
- a type with no room for knights, the castle and the storehouse included;
- more knights than the building's room;
- more knights than the places left in the settler table (judged before the placement, so the building, its flag, and the nodes stay unplaced);
- a node the placement refuses, or that player 0 owns;
- the same node as an earlier building entry, whatever the player.

A building of player 1 that wants more knights than it holds asks for them and gets none: the castle is player 0's storage. Player 1 has the settings the
mission start writes (occupation 4 on every line), so its building wants its full room and sends no knight out
([Military buildings](military-buildings.md#the-knight-sent-out)).

## Not supported

Every other state of a settler and every other job has no entry state here. Examples are mid-walk and mid-cut. A settler
in a building has one only in these buildings: the woodcutter's hut, the stonecutter's, the forester's, the mill, the
fisher's, the farm, the butcher's shop, the bakery, the pig farm, and the boat builder's. A woodcutter, stonecutter,
forester, miller, fisher, farmer, butcher, baker, pig farmer, or boat builder has none apart from his finished-building
entry. The file reader refuses the entry.

## In the engine

`LayoutEntryReader.cs` reads the castle entry's `computer` key into `Layout.Setup` (`PlayerSetup.Computer`), which the game start carries to `PlayerBlocks`. The keys `stockLevel` and `rate` go into the same setup (`PlayerSetup.StockLevel` and `PlayerSetup.SettlerRate`), from which `GameFactory.Create` gives each player its own. `LayoutEntryReader.cs` reads the `buildings`, `settlers`, and `goods` keys. It reads the castle entry's `stock` and `settlers` too. They travel on the castle's command (`Command.Stock` and `Command.Settlers`) to `PlaceCastleHandler` and `CastleRoster.CreateCastleSettlers`. `Game.PlaceFinishedBuilding` stands the finished building
(`BuildingPlacement.PlaceFinished`). A job's rules module can declare `CanStandInHut` (a woodcutter, stonecutter,
forester, miller, fisher, farmer, butcher, baker, pig farmer, or boat builder, as `WalkBehavior.StandsWorker` answers).
For a building of such a job, the entry then calls `WalkBehavior.StandWorkerInHut` (`Game.Walks`), the entry state of
the settler in his hut. `CarrierBehavior.PlaceCarrierOnRoad` (the carrier and the boatman) and
`GoodsTransport.PlaceGood` are the road's settler's and the good's. A settler for a road that the layout has not built
before it fails the load with the entry named. A good on a flag that does not stand fails it the same way.
