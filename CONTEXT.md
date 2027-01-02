# Open Settlers glossary

## Game data

**Install**
A copy of Die Siedler that the player owns, on disk: the folder that holds the game's program and its
data files. The engine reads all game data from it and ships none of its own. The reference install is
The Settlers History Edition, whose program is `Siedler1.exe`.
_Avoid_: game folder, game directory, assets folder

**Import port**
An interface through which the engine reads one kind of game data, such as the rule tables, the walk
steps, the assets, or the graphics source, as dedicated types (`OpenSettlers.Import`, ADR 0017). A source
assembly implements the ports it can fill: the History Edition source the rule tables, the walk steps, the
assets, and the graphics source, and the Open Settlers source all of these but the assets.
_Avoid_: loader, reader (a reader decodes one file format inside a source assembly)

**Asset**
One loadable piece of game data in an install, such as a palette, sprite, sound, or map.
_Avoid_: resource, game file

**Archive**
A graphics file of an install, such as `loca/SPAD.PA`, that holds numbered entries. Each entry present
in it is one asset.
_Avoid_: pack, container, PA file

**Entry**
One numbered record in an archive of an install. A draw term never holds its number (INV-0010).
_Avoid_: record, slot

**Asset kind**
What an asset is, such as a palette, a sprite, a sound, or rule data. The routine of the program that
reads an asset decides its kind; nothing in the asset itself states it.
_Avoid_: asset type, format

**Rule data**
An asset whose meaning only a rule explains, such as a table the simulation reads. The milestone that
recovers the rule decodes its meaning.
_Avoid_: game data, tables

**Asset check**
The engine's headless mode that reads every asset of an install and reports each one it cannot read.
_Avoid_: validator, scan

**Asset browser**
The engine's interactive mode for picking any asset of an install and inspecting its preview.
_Avoid_: sprite viewer, asset viewer

**Preview**
The asset browser's rendering of one asset, showing that its meaning was understood: a palette as its
colors, a sprite as the game draws it, a sound as playback.
_Avoid_: thumbnail, view

**Stand-in**
A value or check that the engine supplies itself because the install does not define it or the program does not
confirm it.
_Avoid_: default, placeholder

**Seed info**
The engine's headless mode that generates the map of one seed and size and prints its layer digests and
its counts of terrain, objects, and deposits. It reads which objects are large from the rule data of the content set
that `--content` names: the install's program tables, or the rule files of a set in the content format.
_Avoid_: map summary, map dump

**Play script**
A text file of steps, one per line, that drive the map view or the game view through its own input
handlers (keys, the mouse, a click on a tile by `click-tile`, a click on a button by `button`), take
screenshots, and check its state (in the game view also the tick count, the log, plank, and stone counts in player 0's first storage, and the goods on a
flag).
_Avoid_: test script, macro

**Play run**
One run of the map view or the game view under Godot's Movie Maker that executes a play script on a fixed frame rate and
quits after its last step.
_Avoid_: replay, recording

**Layout**
A JSONC file in `layouts/` that sets up a game for the game view: a hand-drawn map (heights, terrain per
triangle, objects), a seed for the game's random generator, the castle, flags, roads, and buildings as
commands, and settlers and goods in entry states.
_Avoid_: scenario, save, fixture

**Castle contents**
The goods and settlers the castle holds when it is placed. By default these are the goods and the 20 settlers the original's castle
starts with, as `docs/rules/castle.md` records. A layout can name goods and settlers in their place.
_Avoid_: castle inventory, start roster

**Graphics source**
Where the map view gets the image for each draw term: the History Edition source, which reads the install's
archives, or the images of a content set in the content format. The content set a run uses brings its graphics
source. A source answers a term with an RGBA image and its anchor point, or with nothing for an effect it does
not draw (ADR 0014).
_Avoid_: skin, theme, renderer, asset pack

**Draw term**
What the map view asks a graphics source to draw, named in game terms: a terrain triangle, a map object, a
settler, a road, a border post, a build marker, or a road marker, with the data that picks its image, such as a settler's job, activity, heading, and
animation step. A draw term never holds an entry number (INV-0010).
_Avoid_: sprite ID, entry, frame number

**Flame**
One image of the fire drawn over a burning building: small or large, at an offset from the building, at a phase of 0
to 7. The graphics source gives a building's flames, and the burn's countdown gives their phase (ADR 0021).
_Avoid_: fire sprite, burn mark

**Build-site overlay**
The markers the game view draws on every visible node of its player's territory, or before the castle stands, of every
castle site, to show what may be put there: a
flag, a mine, a small building, or a large building. Each marker is a build marker; the build-site evaluator's
judgment of the node picks it. It is switched on and off as a whole. Build help is the label of the game view's button
that toggles it.
_Avoid_: where-to-build overlay, placement overlay

**Job search**
What a gatherer's job rules declare about the search its worker runs from the building: the range of spiral entries
it draws from and the target test a node of that range must pass. The woodcutter, stonecutter, forester, fisher, and
farmer each have one. The worker's search and every view that shows the search read this one declaration.
_Avoid_: search radius, search config

**Work area**
The nodes a gatherer's worker searches: the spiral entries of its job search, counted from the node of its building or
building site.
_Avoid_: work radius, range, catchment

**Work-area overlay**
The marks the game view draws while its Work areas button is on. One tint mark lies on every node in the work area of at
least one of its player's gatherer buildings or building sites. While a gatherer's build button is pressed, a reach marker
lies on every node where that building fits. The view draws it as plain shapes, not through the graphics source. It
changes nothing in the game.
_Avoid_: range overlay, heat map

**Reach marker**
The mark of the work-area overlay on a node where the gatherer building of the pressed build button fits. A filled disc
shows where its target test accepts at least one node of the work area that building would have there. A ring shows where
it accepts none.
_Avoid_: in-range marker, resource marker

**Content set**
Where a run gets its game data: its graphics source, its rule data, and its walk steps. The launch flag `--content`
names its folder, and the folder's marker says which source reads it: `Siedler1.exe` marks the History Edition set,
the install read through the History Edition source; a content descriptor marks a set in the content format, read
through the Open Settlers source. A folder with neither marker or with both is no content set. The repository ships
one set in the content format, the basic set in `content/basic/`, with stand-in rules (ADR 0015, ADR 0018, ADR 0025).
_Avoid_: mod, pack, theme, graphics set

**Content format**
The versioned contract of a content set that the Open Settlers source reads: its content descriptor, its manifest of
draw terms to images, and its rule files (`docs/content-format.md`, ADR 0025). A change that an older set no longer
meets raises the format version.
_Avoid_: open format, mod format, pack format

**Content descriptor**
The `content.json` of a content set in the content format. It names the content format, the format version, and the
set's name. The engine opens no set whose format version it does not read (ADR 0025).
_Avoid_: manifest (it maps draw terms to images), metadata file

**Stand-in rules**
The rule data and walk steps of the basic content set: values of the project's own making that let the
engine run a game without an install. They are not the original's rules, so a seed gives another map and
another game than under the History Edition set (ADR 0018).
_Avoid_: custom rules, rule mod, fake tables

**Entry state**
A state of a settler or a good that a routine of the original writes at the start of a behaviour, such as a
woodcutter inside his hut, a carrier on his road, or a good put on a flag. A layout places settlers and
goods only in these (INV-0005).
_Avoid_: start state, initial state

**Thing**
Anything that stands on a map node: a map object, a settler, a building, a flag, or a node of a road. A thing
has a kind, a node, the raw values the engine holds for it, and a name where the name table has one.
_Avoid_: entity, item, object (a map object is one kind of thing)

**Name table**
A table of Open Settlers' own names for the original's bare codes of map objects and settler states. Each entry
cites its evidence. A code with no entry shows raw. Goods, building types, and jobs take their names from the
content catalog instead. The object names read the
loaded class table, so `stone` names a code only where the table says class 2.
_Avoid_: lookup, code map

**Thing ID**
The name a settler, building, or flag keeps for its whole life: its kind, its slot, and a count of how often
that slot was filled, as in `settler#12.3`. A slot filled again gives the new thing a new ID. A map object
does not move, so its node serves as its ID, as in `tree@12,4`.
_Avoid_: handle, key, index

**Event**
A record of one change a rule made to a settler, building, or flag: the tick, the rule that made it, the
thing's state after the change, and its cause. An event names another thing by its ID. The game's history keeps
the newest events in one event store. The state of a thing at an earlier tick is the state in its last event up to
that tick.
_Avoid_: log entry, change, history item

**Game history**
The part of a game that holds the thing IDs, the causes, and the event store (`Game.History`,
`src/Application/History/GameHistory.cs`). It sits beside the game state, takes no part in the digest, and no rule
reads it. It asks the snapshot exporter for a thing's state when a rule records an event.
_Avoid_: event log, journal

**Snapshot exporter**
The adapter that writes the state of a settler, building, or flag as the original's named raw values, the
form each event holds (`SnapshotExporter`, `src/Adapters/Simulation/SnapshotExporter.cs`). The history calls it
through the `IThingSnapshots` port.
_Avoid_: serializer, dumper

**Cause**
Why a change happened: the player's command that started the chain of changes (`placed` or `razed`, with
the ID of the thing commanded), or, where no command started it, the rule area that acted on its own, such
as `woodcutting`. A layout's entries give the cause `layout`.
_Avoid_: reason, trigger, source

## Game rules

**Rule**
A behavior of the original game that the engine reproduces, recovered from the game code of `Siedler1.exe`
(`docs/rules/AGENTS.md`).
_Avoid_: mechanic, logic

**Player**
One of the four parties of a game, numbered 0 to 3. A player is in the game when its player block marks it so
(byte 2 bit 6, set by the player setup `0x42055e`). Every player in the game runs by the same rules, and changes
the game only through commands. A person plays player 0.
_Avoid_: faction, team, side

**Second party**
A player that has buildings but no castle and is not in the game, as a mission's enemy starts (`0x41eeeb`): its
start parameters name no player, so the player setup leaves its block unmarked, and the mission start marks only
the castle bit. Its military buildings fill with knights at the start and get none later, since it has no storage.
It makes no new settlers and counts in no share of the players in the game.
_Avoid_: dummy player, enemy (an enemy is any other player)

**Computer player**
A player in the game, 1 to 3, whose commands the computer opponent sends. A layout marks it on its castle entry. In a seeded game the launch flag `--opponents` names it or takes it from
the seed. The layout entry and the flag each
give its character and its intelligence. A game with a computer player runs 49 phases instead of 33.
_Avoid_: AI player, bot, CPU

**Computer opponent**
The part of the simulation that decides a computer player's commands: the survey, which scores sites and attack
targets for each goal (`Ai_UpdatePlayer`, `0x474da3`), and the executor, which runs one opponent task in turn
(`0x46986d`). It changes the game only through commands, as a person does (ADR 0024).
_Avoid_: AI, bot, controller

**Character**
The kind of a computer player, 1 to 11. It picks the six words that cap its military level, weigh its attacks, mask
the attack targets it may choose, and cap its drive to expand (`0x420ba0`).
_Avoid_: personality, difficulty

**Intelligence**
How often a computer player's executor runs, 0 to 40 (`0x42055e`): the higher it is, the likelier its turn in the
phases of the computer players.
_Avoid_: difficulty, level, skill

**Goal**
What the computer opponent scores sites or targets for: a building type, a flag, the castle, a geologist's mine
site, or one of the nine kinds of attack target. Each goal keeps the eight best sites or targets the survey found.
_Avoid_: objective, intent

**Opponent task**
One of the executor's seven routines (build, census, attack, roads and flags, settings, building review, site-list
pruning), run in a fixed rotation.
_Avoid_: job (a job is a settler's), action

**Emergency program**
The flags of a player's byte `+0x163`, which the player check `Player_CheckWarnings` (`0x42abed`) sets for every
player, and the changes the building pass, the digger, the toolmaker, and the mines make while they are set. Only
its random take-down of building sites is a computer player's alone (`0x42d6bc`).
_Avoid_: crisis mode, plank mode

**Storage**
A building that holds a player's goods and the settlers who wait in it: the castle or a storehouse. Each storage
belongs to one player, holds one storage item, and the player's carriers, deliveries, and requests reach it at its
flag.
_Avoid_: warehouse, depot

**Storehouse**
The storage type a player builds beside the castle (building type `0xa`). It becomes a storage once its keeper has
arrived.
_Avoid_: warehouse, depot

**Storage switch**
One of a storage's two three-way settings, one for goods and one for settlers: accept, refuse, or empty out.
_Avoid_: storage mode, storage flag

**RuleTables**
The tables of the program data that the rules read, as typed values (`src/Domain/RuleTables.cs`). The importer
builds them from the bytes of `Siedler1.exe`. A test builds its own.
_Avoid_: program tables

**Content catalog**
The engine's list of the goods, building types, and jobs a game knows, one catalog entry each, ordered by stable
name (ADR 0020). A content set's source builds it: the History Edition importer builds the original's entries, the
basic set's reader its own.
_Avoid_: registry, content database, mod list

**Catalog entry**
One good, building type, or job of the content catalog: its stable name, its original code where it has one, and
the facts the rules read about it, such as a good's request class or a building type's size.
_Avoid_: definition, prototype, template

**Stable name**
The name that is a catalog entry's identity, such as `log`, `castle`, or `woodcutter`. It does not change between
runs or releases, and the catalog orders its entries by it.
_Avoid_: id, key, slug

**Original code**
The number the original game gives a good, building type, or job, kept as an optional attribute of its catalog
entry. Only the History Edition importer and the exporters read it. The map view's readout reads whether an
entry has one, to decide whether it shows a raw value beside the name.
The computer opponent's census reads the job's code to count the waiting settlers by job (INV-0014). No other rule of the opponent reads an original code. An entry the original lacks has none.
_Avoid_: id, type code (as identity)

**ObjectClass**
The class the rules give an object code (0 nothing, 3 a flag, 4 to 6 buildings), read with `RuleTables.ClassOf`.
_Avoid_: object size, kind

**FillCounter**
The counter of a building's stock that a good counts against: low, high, or none (`RuleTables.FillCounterOf`).
_Avoid_: good kind

**Game code**
The part of `Siedler1.exe` that the History Edition carries over from the original DOS program: the
game's rules, its state, and its drawing.
_Avoid_: core, original code

**Domain**
The assembly of the typed model and the random generator. It references no other project assembly
(`src/Domain/`, ADR 0013).
_Avoid_: core, model layer

**Adapter**
The assembly that converts the original's packed bytes, map layers, and bare codes to and from the typed
model (`src/Adapters/`, ADR 0013). It references the domain, the application, the ports assembly, and the History
Edition source assembly, of which it names only `JobTableNames`, for the state names (INV-0011).
_Avoid_: converter layer, edge

**Platform layer**
The part of `Siedler1.exe` that the History Edition adds for Windows: graphics and sound output, timing,
and input. It is new code, so a rule found only there is marked as such.
_Avoid_: wrapper, port layer

**Simulation**
The game state and the rules that advance it, independent of rendering, input devices, and frame rate.
_Avoid_: game logic, model, world

**Game state**
Everything the simulation needs to go on from a moment between two ticks. It holds:

- the map, the random generator, and the clock
- the settlers, buildings, flags, and roads
- the players, the waiting commands, and the statistics
- what the game was started with.

A game gives its state as values (`GameState`), and a game restored from them goes on exactly as the first one. Of the
game history, the state holds the fill counts of the thing IDs. It does not hold the events or their causes
(INV-0007). A save is the file that holds the game state of one game.
_Avoid_: capture (an attacker captures a military building), snapshot (a snapshot shows one thing for inspection)

**Tick**
One fixed step of the simulation: one pass of the original's main loop at its shortest length, that is,
4 timer calls, 8 units of its game clock, 80 milliseconds at normal speed (`docs/rules/timing.md`,
ADR 0005).
_Avoid_: frame, update, turn

**Game time**
A moment or span on the simulation's own timeline, counted in ticks of 80 milliseconds from the start of the game
and written `m:ss.ss`, or `h:mm:ss.ss` from one hour. It advances only with the ticks, so speed and pause change how
fast it passes in real time and never the game time of a moment.
_Avoid_: real time, wall-clock time, timestamp

**Game clock**
The original's 16-bit count of clock units, 8 for each tick. The rules' timers and stamps count in it. It wraps
every 8,192 ticks, about 10 minutes 55 seconds of game time (`docs/rules/timing.md`, ADR 0005).
_Avoid_: game time, timer

**Command**
A player's action that the simulation takes at a given tick, such as placing a flag or building a road.
The same seed and the same commands at the same ticks, each player's in the same order, give the same game (INV-0002, ADR 0032).
_Avoid_: input, event, order

**Emulator command**
One argument of a call of the emulator harness (`tools/GhidraDump/emulate.py`), such as `rng:0000,0000,0000`: a verb and its
values, run in the original's code under Ghidra's emulator. One call runs its emulator commands in one Ghidra launch
(INV-0018). It is not a **Command** of the simulation.
_Avoid_: command (alone, where a Command of the simulation could be meant)

**Emulator recording**
A checked-in text file of the lines that emulator commands printed, each block under a `# name command` line that names
its emulator command. A recording may be reduced to what its tests check, and then its preamble or its test states
how. A test checks the engine against it, and a rule note quotes it as evidence.
_Avoid_: golden file, fixture, dump

**Flag**
A point on the map where roads meet and where goods wait to be carried on. A building stands at a flag.
_Avoid_: node, waypoint

**Flag side**
One of the six directions along which a road leaves a flag. It holds what the flag knows of that road: its length class, its
carriers, and the good that waits for it.
_Avoid_: port, slot

**Waiting good**
A good that lies on one of the eight places of a flag until a carrier takes it along a road. It has a destination flag and,
once given, the direction of the first road toward it.
_Avoid_: item, cargo

**Road**
A path between two flags, built one of six directions at a time. One carrier serves a land road, and one boatman serves
a water road. A busy road gets more, up to the number its [length class](docs/rules/roads.md#drawing-a-road) holds
([the numbers](docs/rules/carriers.md#a-busy-road)).
_Avoid_: edge, path, street

**Water road**
A road whose every step crosses water, between two flags on the shore. A road runs on land or on water, never both. Boatmen
serve it. Goods travel over it, and no other settler does.
_Avoid_: waterway, canal, sea route

**Busy road**
A road with three or more waiting goods at one of its flags that head along it. Its flag asks for another carrier for it
while the road's carriers differ from the number its [length class](docs/rules/roads.md#drawing-a-road) holds
([the numbers](docs/rules/carriers.md#a-busy-road)). A carrier or boatman of a road with two or more walks the road back
and forth instead of waiting. It leaves the road for a storage after four turns at a flag with nothing to take.
_Avoid_: congested road, crowded road, jam

**Road marker**
A sign the game view shows in road mode on the end of the road being drawn and on each of its six neighbors: the end
mark on the end itself, and on each neighbor a blocked mark where no step may go, a way-back mark on the node the road
came from, or otherwise a slope mark for the height difference of that step. The original's road cursor picks each
neighbor's mark. A click on a neighbor's mark is a click on that node.
_Avoid_: cursor symbol, pointer sprite, slope icon

**Border post**
One piece of the territory border that the views draw between two neighbor nodes whose owners differ and where no road
lies: a pole on land, a post in water. The views draw it in the pass that draws the roads, so trees and buildings cover it.
_Avoid_: border marker, pole, boundary line

**Territory**
The nodes a player owns: each node carries one owner, a player or nobody. A player places flags, roads, and buildings
only on its own territory, and the castle and the occupied military buildings decide which player owns each node.
_Avoid_: land, realm, area, property

**Military building**
A building type with room for knights that claims territory for its player once a knight occupies it. The History
Edition's are the guard hut, the watchtower, and the large castle, and a content set may add one. Each has its own number of
knights. The castle claims territory in the same way.
_Avoid_: barracks, fort, garrison building, soldier building

**Occupied**
The state of a military building that a knight has entered. It stays so while the building's knights are out, for example
defenders at a fight, and ends when the building is taken down. Only an occupied military building claims territory.
_Avoid_: manned, garrisoned, staffed

**Fight**
The contest of two knights of different players, to the death of one. An attacker on the flag of a building calls its
defenders out one at a time, and two knights of different players that meet on a walk fight where they stand. The game's
random draw picks the winner in proportion to the knights' strength, which the level and the player's morale set. The
loser dies and leaves its player's count of knights, and the winner goes on.
_Avoid_: battle, duel, combat

**Capture**
An attacker takes a military building of another player that holds no knight. The building changes owner and stays
standing with its flag, the attacker goes in as its knight, and the territory is claimed anew. The other player's
buildings on the land it lost fall.
_Avoid_: conquest, occupation (for the taking), takeover

**Enemy distance**
The number 0 to 3 that a military building or castle holds for how near a node of another player lies: 3 where one lies in
the nearest ring, 2 in the middle ring, 1 in the outer ring, 0 where none does. The building's line (hinterland, third
line, second line, front line) is its enemy distance, and the player's occupation of that line sets the knights it wants.
_Avoid_: border distance, threat level, danger

**Morale**
A player's fighting spirit, which weighs in its knights' attacks. The gold the player holds in its storages and its
military buildings sets it, as a share of all the gold in the game. Taking or losing a castle also moves it. It changes no
knight's level.
_Avoid_: motivation, moral, fighting strength, gold bonus

**Share**
A player's part, in percent, of what all players hold of one category: the land, the strength, the buildings, or the
overall value that joins the three. It is a whole number from 0 to 99, and a player with exactly three quarters has
74 (`docs/rules/statistics.md`).
_Avoid_: score, percentage, ranking

**Share check**
The moment every 1500 clock units (15 seconds) when the game takes each player's shares. The game writes them into
the share rings and looks for a winner.
_Avoid_: statistics tick, snapshot, evaluation

**Share ring**
The history of one player's share of one category. It holds 112 entries, and a new entry takes the place of the oldest.
Each category has four share rings, with 15 seconds, 1 minute, 5 minutes, and 25 minutes between two entries.
_Avoid_: graph, curve, log

**Winner**
The player who won the game. It is the player with a share of 75 or more of the land and of the strength at the same
share check. Only one player can hold both shares. Each building type has a weight ([The
weight counter](docs/rules/computer-executor.md#the-weight-counter)), and the buildings of all players must weigh 50
or more in total first.
A winner stays the winner, and the game goes on. In a game
without an opponent, player 0 is the winner from the start.
_Avoid_: victor, champion, leader

**Goods made**
The number of goods of one kind that a player's workers made. A good counts once, when its maker steps out with it or
lays it on a flag. A good that a storage hands out does not count.
_Avoid_: output, yield, stock (the goods a storage holds)

**Goods turn**
The moment, every 6000 clock units (1 minute), when each count of goods made moves into its production ring and starts
again at 0.
_Avoid_: production tick, goods check

**Production ring**
The history of one player's goods made of one kind: 120 entries of one minute each.
_Avoid_: graph, curve, log

**Deposit**
What a mountain node holds in the ground: its type (gold, iron ore, coal, or stone) and an amount that a mine's digging
takes down. The map generator lays the deposits, and a geologist reads them.
_Avoid_: resource, ore field, vein

**Geologist sign**
The object a geologist puts on a node he tested: one sign per deposit type and amount, or the sign that nothing was found.
It fades after a time.
_Avoid_: resource marker, flag (for the sign)

**Distribution setting**
A value of a player that steers where goods go and what is made. It is either the rank base of a building's request for a
good or the weight of a tool the toolmaker picks. A coal mine's request for food has such a rank base. Each player starts
with the original's values, and a command changes one.
_Avoid_: priority, preference, slider

**Carrier**
A settler who walks one road and carries goods between its two flags.
_Avoid_: porter, transporter, worker

**Boatman**
A settler who works one water road in a boat as a carrier works a land road. A settler without a job becomes one by taking a
boat from a storage, and that boat never returns to stock.
_Avoid_: sailor, ferryman, water carrier

**Job**
What a settler is employed as, such as carrier, woodcutter, or builder, with the number the original gives it.
A settler keeps its identity when its job changes. A settler without a job takes up the carrier's job when it
takes a land road, and the boatman's job when it takes a water road. A number the engine does not port yet is an
unported job.
_Avoid_: role, profession, class

**Job module**
The code one layer holds for one job, found by that layer without a list. The domain holds the job and its data, and
the application holds its rules. The History Edition source holds its tables and state names. Each import source holds
its look.
_Avoid_: plugin, handler, job class

**Converter**
A building type whose worker turns one or two input goods, taken from its fill, into one output good that he lays on
its flag, such as the sawmill or the mill. The original's converters each have a job module of their own.
A converter that a content set adds has a recipe and the converter worker (ADR 0022).
_Avoid_: processing building, workshop, factory

**Recipe**
The data of an added converter on its building type's catalog entry: its input goods, its output good, the rank each
input's request starts from, and the stretches of its work. A stretch is one span of the work with its own time.
_Avoid_: conversion, production rule, blueprint

**Converter worker**
The one job that works in every added converter, its rules reading the recipe of the building it works in.
_Avoid_: generic worker, converter job

**Activity**
What a settler does at one moment, with exactly the data that doing it needs: waiting in a storage, walking
along a road, searching for a tree, walking home. A settler has one activity at a time and leaves it for the
next. Each activity keeps the code of the original's settler state it stands for; the converter worker's work
stands for the state its recipe names, and a recipe of an added converter names none.
_Avoid_: settler state, mode, action

**Settler**
One of the player's people, one object for its whole life: its place on the map, its player, its timer, a job, and
one activity. Its slot in the settler table is its number and the slot of its thing ID.
_Avoid_: worker, unit, figure

**Settler supply**
A player's timer that makes one settler without a job in a storage for each period that passes. The player's settler
rate, a start setting from 0 to 40, sets the period: the higher the rate, the shorter the period. About 31 % of the new
settlers are owed as knights, and the new settler becomes one where its storage holds a sword and a shield
(`docs/rules/new-settlers.md`).
_Avoid_: reproduction, spawning, birth, population growth

**Settler cap**
The most settlers a player may hold before its settler supply stops making new ones: an eighth of the settler table,
plus the player's share of the rest by the land it owns. A player alone in a game holds the whole table.
_Avoid_: population limit, settler limit

**Building**
A building of the player's, finished or a building site: its type, its node and flag, whether its worker is inside
or on the way, and the counters of the goods it takes in. Its slot in the building table is its number. The castle
is slot 0.
_Avoid_: house, structure

**Building site**
A building that a person placed and that is not finished yet. It waits for a digger to level it (large buildings
only), for the planks and stones its type needs, and for a builder who builds it from them.
_Avoid_: construction site, site (alone), unfinished building

**Castle under construction**
The castle from its placement until it stands, while its first settler raises its progress word. It is no building
site: no digger, no builder, and no planks or stones come to it. The engine draws it through the site drawing types
(`BuildingDraw.SiteProgress`, `SitePart`, `SiteLayer`, `SiteDrawings`).
_Avoid_: castle site (a node where the castle may be placed), unfinished castle

**Request**
A building's standing ask, held at its flag, for one kind of good, with a rank that falls as goods of that kind
arrive or are on their way. A good without a destination goes to a building that the request search finds asking
for it; with no request, it goes to storage.
_Avoid_: order, demand, need

**Transport priority**
A player's rank for each kind of good. Where several goods at one flag wait for the same road, the good
with the highest rank goes next. A new game starts every player with the same default order.
_Avoid_: goods priority, transport order

## Ui

This section also names parts of the interface that the engine does not have. These are the original's
start menu, frame, panels, minimap, messages, and reminders, and the developer bar for the engine's own tools.
[ADR 0029](docs/adr/0029-the-game-shows-the-original-s-interface-and-opens-on-its-start-menu.md)
decides that the game takes the original's interface and puts those tools in the developer bar. The engine
has the world number, the result message, the save, and the save slot.

**Start menu**
The screen a person sets up or loads a game on, before any game runs: world number, map size, and computer opponents.
_Avoid_: start screen, main menu, launcher

**World number**
The seed of a game: the 16 digits from 1 to 8 that fix the map. A person types them on the start
menu, and in the seed field of the map view and the game view.
_Avoid_: map code, seed number

**Frame**
The wooden border and the button bar around the map.
_Avoid_: window chrome, HUD

**Panel**
One page of the original's interface that opens over the map, such as the statistics or a building's window.
_Avoid_: dialog, popup, window

**Developer bar**
The hidden row of tools that only the engine has, such as the tick display and the work-area overlay.
_Avoid_: debug menu, toolbar

**Minimap**
The panel that shows the whole map at once, with layers a person switches.
_Avoid_: overview, radar

**Message**
A notice to one player that something happened in the game, with its kind, place, and time.
_Avoid_: notification, alert, event (an event is a record of the game history)

**Result message**
The line of text in the game view that tells the person once that the game is won or lost. It shows for 10 seconds of
real time.
_Avoid_: end screen, game over, message (a message is a notice about one happening in the game)

**Reminder**
A call back to a place, a panel, or a building that a person sets for a chosen time.
_Avoid_: timer, alarm, watch

**Save**
A file that holds the full state of one game, in the engine's own format (ADR 0030).
_Avoid_: savegame, snapshot (a snapshot shows one thing for inspection)

**Save slot**
One of the ten named places a person saves a game to.
_Avoid_: archive, file

## Code layout

**Library**
An assembly of the engine other than the Godot host: a project `src/<Name>/OpenSettlers.<Name>.csproj`.
Its public types are its API; everything else stays internal (ADR 0019).
_Avoid_: module, layer (a layer is a role in the architecture, such as the domain or the adapters)

**Test pair**
A library and the test project beside it, `src/<Name>.Tests/OpenSettlers.<Name>.Tests.csproj`, the only
assembly that sees the library's internals (ADR 0019). The Godot host pairs with `OpenSettlers.Tests/` at
the repository root, which also holds the tests of the repository itself. Test helpers are no part of a
pair: they live in `src/Testing/` and in a helper project `src/<Name>.Testing/` beside each library.
_Avoid_: test suite, test assembly

## Roadmap

**Free-play release**
The first goal of the roadmap: a free game against the computer opponent on a generated map. A person
plays the game to a win or a loss. The release includes saving, loading, and sound effects.
_Avoid_: MVP, version 1.0
