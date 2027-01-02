# Controls

This page describes how to use the map view (`--map`) and the game view (`--game-view`). The game view has every
control of the map view, plus a game on the shown map and the build buttons. `README.md` gives the launch lines and
the exit codes.

## Map view

### Move the view

- Drag with the left mouse button.
- Hold an arrow key. The view moves at the same screen speed at every zoom.
- Swipe with two fingers on a touchpad.

The view wraps at the map's edges, so it never ends.

### Zoom

- Turn the mouse wheel, or pinch on a touchpad. The zoom keeps the map point under the pointer in place.
- Press `+` or `-`. The zoom keeps the middle of the view in place.

The zoom goes from 1/4 to 4 times. A view never shows more than two maps across, so a large window can stop the
zoom before 1/4.

### Seed and size

- The seed field takes 16 digits from 1 to 8, as the original's screen shows the seed. Press Enter to apply it.
- The size picker offers the eight map sizes, from 1 (32 x 32 tiles) to 8 (512 x 256). A new size applies at once and keeps the last applied seed.

A valid seed or a new size makes a new map. An invalid seed shows its reason and keeps the last map. Text typed in
the seed field and not applied with Enter stays unapplied. The arrow keys do not move the view while the seed field
has the focus.

## Game view

The seed bar shows the game time and the tick count, as `Time 1:20.00 (tick 1000)`. It then shows the log, plank, stone, and food counts of your storages, summed over the castle and every storehouse. Each good that the content set's start stock does not list and the storages hold follows, by its stable name. A second line shows the knights that wait in your storages, then the swords and the shields in the storages' stock. A new seed or size starts a new game on the new map.

You play player 0. The launch flag `--opponents` adds one to three computer players ([README](../README.md#run-the-asset-check-the-asset-browser-and-the-map-view)), and every new game
of the view holds them. With `--opponents seed` each new game holds the computer players that its own seed gives. Each computer player places its own castle after a while, whether yours stands or not. A computer player that finds no
castle site builds nothing, and the game goes on.

A click is a press and release of the left mouse button, or a tap on a touchpad, that does not move the view. A
press that moves the view by more than a few pixels is a drag and places nothing. A click goes to the node whose
point is nearest to it. A click on a flag's picture goes to that flag's node. Where two flag pictures overlap, the click goes to the southern flag. If both flags are in one row, it goes to the eastern one.

The game view's buttons stand in one column right of the map, top to bottom in the order named here, but for the building buttons (Woodcutter to the last added type), which fill two columns of a grid, row by row. These are on/off buttons: Flag, Road, Woodcutter, Forester, Stonecutter, Sawmill, Fisher, Farm, Pig farm, Butcher, Mill, Baker, Guard hut, Watchtower, Large castle, Storehouse, Granite mine, Coal mine, Iron mine, Gold mine, Iron smelter, Gold smelter, Toolmaker, Weaponsmith, Boat builder, the button of each building type the content set adds, Remove, Geologist, and Attack. At most one is on: pressing one turns the others
off. The Remove and Geologist buttons share a row, and the Attack button shares the next with the Knights count. The Build help, Work areas, and Settings buttons are on/off buttons apart from them (below). The Speed button stands last (below).

### No button on

- A click places the castle on the node, if the node is a castle site. The castle's flag stands south-east of it.
- A click on your finished storage opens its panel ([The storage panel](#the-storage-panel)). A castle under construction, a storehouse
  site, and a storehouse whose keeper has not arrived open no panel.
- Any other click does nothing once the castle stands.

### Flag

A click puts a flag on the node. The node must lie in the castle's territory and allow a flag. For example, a flag does not go on a tree or a stone. It goes
next to another flag only where a building could stand. A flag on a node of a road splits the road into two roads
that meet at the new flag. The carrier of the old road keeps one half, and the other half waits for a carrier
to come from a storage.

A node of a water road takes a flag only at the shore. A node with water all around takes none. The flag splits the water
road into two water roads. The boatman stays with one half, and the other half asks for a boatman of its own.

### Road

A road goes from a flag to a flag, one node per click.

1. Click a flag. The castle's flag counts. A white line shows the road while you draw it.
   The road markers show what the next step does. A mark stands on the end of the road. A sign stands on each of the
   six nodes next to it. A blocked sign marks a node the step may not go to. A way-back sign marks the node the road
   came from. Every other node shows a slope sign for the height difference of that step. The sign's color and tilt
   show the difference. With the basic content set, the color is green up to 1 either way, yellow for 2, and red for
   3 and 4. A road node where a flag could stand shows a slope sign, although the click on it is refused.
   A click on a sign is a click on its node.
2. Click a node next to the end of the road. The road grows by that node. A node outside the territory is refused.
   A node with a stone, a rock, or a building is refused. A node with a road and no flag is refused.
   A tree does not refuse the step. A road may cross a tree node.
3. Click the node before the end to take the last step back.
4. Click a flag next to the end. The road is built, and the drawing ends. The flag may be the one the road started
   from: the road is then a loop, and it gets a carrier.

A road cannot end on a node of another road that holds no flag. Put a flag on that road first, which splits it, and end
the new road at the flag.

Escape, a right click, a click on the Road button, another button, or a new map drops a road that is not finished.
Nothing of it is left on the map. Escape also turns the Road button off.

### Water roads

The Road button also draws a water road. Click a flag at a shore, then one node per step over the water, then a flag at a
shore. Every step of a water road has water on both sides. A road that runs partly over land and partly over water is
refused. Only a boatman walks and rows a water road, and only goods travel over it. Settlers reach the far shore by land.

A water road needs a boatman, and a boatman needs a boat ([The boatman](rules/carriers.md#the-boatman)). The road asks for
him as a land road asks for a carrier. A boatman who waits in a storage comes first. Otherwise a storage that holds a boat
and a settler without a job makes him one, and it holds one boat less. A water road stays without a boatman while one of
these is true:

- No road on land leads from either of its two flags to a storage.
- No storage that the search reaches has a waiting boatman, and none of them holds both a boat and a settler without a job.
  A boat in one storage and the settler in another do not count.

The road asks again from time to time. The game runs on, and goods take another way or wait.

When a water road is taken down, its boatman rows to the shore, walks to a storage, and waits there as a boatman. The boat
does not return to the stock. His next water road takes no boat.

#### From a new game to a water road

The steps work on the History Edition set and on the basic set.

1. Start the game view. Enter the seed `1554513368166385` in the seed field and press Enter. Keep the size `1: 32 x 32`.
   A lake lies at the left edge of the view. The view wraps, so its other part shows at the right edge.
2. With no button on, place the castle on the meadow north of that lake, with its flag six rows above the north shore. In
   the view the new game opens with, that site is near the left edge, about a third of the way down. Drag the map so that
   the castle is near the middle.
3. Press Boat builder and click the fourth node left of the castle. Press Road, click the castle's flag, then the four
   nodes to its left, up to the boat builder's flag.
4. On the History Edition set, press Settings and scroll the list down to `boat-builder-planks`. Press its "+" button
   twice, then press Settings again to close the list. On the basic set, skip this step.
5. Press Flag. Put a flag on the north shore, six rows down and left of the castle's flag. Put a second flag on the shore,
   three nodes to the right of the first.
6. Press Road. Click the castle's flag, then each node on the way down and left, up to the first shore flag.
7. Click the first shore flag, then the two nodes over the water to its right, then the second shore flag. This road is the
   water road.
8. Press Speed to make the game run faster, and wait until the boat builder's house stands and it has made a boat. The
   boat goes to the castle. A boatman then comes out of the castle, walks to the shore, and takes his boat onto the water
   road. While no water road asks for a boatman, the boats stay in stock, and the castle's panel lists them.

Build help shows where a flag fits, on the shore too.

### Woodcutter, Forester, Stonecutter, Sawmill, Fisher, Farm, Pig farm, Butcher, Mill, Baker, Guard hut, Watchtower, Large castle, Storehouse, the mining buttons, and Boat builder

These buttons are the stand-in for the original's build panel. A click puts a building site of the button's type on the
node and its flag on the node south-east of it. Where a flag with no building stands there already, the site takes that flag.
Where a road runs through the node south-east of the site, the flag splits that road like the Flag button does. The node must
be a site for the type's size. The woodcutter, the forester, the stonecutter, the fisher, the mill, the guard hut, and the boat builder are small buildings.
They need a site for a small or a large building. The sawmill, the farm, the pig farm, the butcher, the baker, the watchtower, the large castle, and the storehouse are large
buildings. They need a site for a large building. Such a site has, for example, no tree or stone on it,
and nothing on or around the node south-east of it but such a flag. Connect the site's flag to the castle with a road on land. A
building site has no worker. A finished guard hut, watchtower, or large castle asks your storages for knights. The first knight
that arrives occupies it, and its territory grows ([Military buildings](rules/military-buildings.md#the-knights-arrival)). An occupied building
then asks your storages for gold up to the room of its type and keeps what arrives ([Gold and morale](rules/military-gold.md)). The list of the things names each
military building's `gold` and `gold-coming`. The game's dump also has these fields:

- the player's `morale`, `gold-total`, and `strength`
- `phases` (33, or 49 in a game with a computer player)
- a `computer-N` line for each computer player, with its character, intelligence, and executor state
- `winner`.

The guard hut is refused on mountain land, which only a mine fits. The site shows as the original draws a site that has not started.

The History Edition set has the 23 building buttons above, in that order. A content set that adds building types has one more
button for each. The added buttons follow Boat builder, sorted among themselves by stable name. A button's text is the stable
name with its hyphens as spaces and its first letter capital. The Charcoal burner button is an example. A play script presses
a button by that text. The button puts a site of its type by the rules of the type's size above. The game view still fits the
window. The original's 23 labels set the panel's width. A longer added label is trimmed with an ellipsis and shows whole as
the button's tooltip, so an added type leaves the map's width as it is.

The mine buttons put a mine on a mountain site. The build help marks such a site as a mine. A mine button refuses any other node.
A mine site needs no digger.

The smelter, Toolmaker, and Weaponsmith buttons put a large building on a site for a large building. They refuse a mountain site.
A finished mine, smelter, toolmaker, or weaponsmith asks your storages for its worker ([Mining buildings](rules/mining-buildings.md)).
A finished storehouse asks your storages for a carrier, who becomes its keeper ([Storehouse](rules/storehouse.md#the-keeper)).
A finished boat builder asks your storages for a boat builder, else makes one of a settler without a job with a hammer
([The boat builder](rules/boat-builder.md)).
It then asks for planks and makes one boat of each, which travels to your storages. On the History Edition set, the
planks of a new game rank too low for a storage to send one. Raise `boat-builder-planks` in the Settings list by two steps.
On the basic set, a storage sends them at once.
A miner eats the food the mine is sent and digs its deposit ([Mining](rules/mining.md)). The smelter workers make iron or gold from coal and ore
([Smelting](rules/smelting.md)). The toolmaker makes a tool from a plank and iron ([Toolmaking](rules/toolmaking.md)). The weaponsmith makes swords and shields from coal and iron
([Weaponsmithing](rules/weaponsmithing.md)).

### Remove

A click takes down what stands on the node: a flag, a building, or the road through the node. A flag with a water road
cannot be taken down. Take the water road down with a click on one of its nodes. The castle and its
flag cannot be taken down. A building or a building site that is taken down burns: it stays drawn with flames over it until
the burn frees its node.

### Attack

The Attack button stands below Remove and Geologist, with a Knights count beside it. A click on a military building or the castle of another player
sends your knights against it ([The attack](rules/military-attack.md)).

The target must be finished and occupied. It must stand at the enemy distance 3. Its catalog entry must state an attack.

The knights are those of your buildings within the reach of that entry that stand above each line's kept minimum. The reach is 32 rings in
the History Edition and 16 in the basic set, where an attack on a castle reaches 9. The Attackers setting picks the lowest levels or the highest.

The count is the Knights number. Where it is 0, the count is the number the window opens with: the knights found, at most the entry's
offer. The offer is 3, 6, 12, or 20 in the History Edition and 2, 5, 10, or 12 in the basic set, by the target's type. A count above the
knights available sends all of them.

A click sends nobody and changes nothing where the node holds no such building, where no knight stands above a kept minimum, and with
any other click. The Attack button never places a castle, a flag, or a building.

The knights step out, walk to the target's flag, and call out the defenders there. Each fight ends with the death of the loser. The last
attacker takes a building left without defenders. A castle left without defenders burns down, and its owner plays on with its
storehouses. The attackers that remain walk on or home ([The fight](rules/military-fight.md)).

A cross stands over an attackable building. The History Edition set shows the flag mark of the enemy distance 3, which the original draws
on a military building there. The basic set draws a cross of its own.

### Geologist

The Geologist button stands beside Remove. A click on a flag of yours sends a geologist to it
([The geologist](rules/geologist.md)).
A geologist who waits in a storage goes first. Otherwise a settler without a job and a hammer becomes one.

The geologist tests the mountain nodes around the flag and puts a sign on each. The sign's color shows the deposit's type.
A tall sign shows a large amount and a short sign a small one. A blank sign shows that he found nothing.
He walks home after two signs he meets or after eight nodes that give no test. The signs fade by themselves.
A flag or a building takes the node over a sign. The event history of the settler and of the flag records what he found.

A click sends nobody and changes nothing in these cases:

- The node holds no flag of yours.
- No road on land joins the flag to a storage.
- No geologist waits, and no settler without a job and a hammer is there.

### Build help

Use Build help to see where a flag, a mine, or a building fits before you click. The button turns the build-site overlay on
and off. It starts off. It turns off again when a new seed or size starts a new game.

Pressing Build help leaves the other buttons as they are. Pressing another button leaves Build help as it is. Build help
changes nothing in the game.

While it is on, every node of your territory shows what may be put there. A click on that node with your player would be
accepted for the same thing.

- A flag marker: a flag.
- A mine marker: a mine.
- A small house: a small building.
- A large house: a large or a small building.

Before the castle stands, no territory exists yet. The markers then show the sites where the castle may be placed.

A node with no marker allows none of these. Land outside your territory has no marker. A node that holds a flag or a
building has none, and neither does a node with no site.

Where a flag stands south-east of a node, the node can show a flag marker. A click puts no flag there. The original does the
same. The markers follow every change of the game in the frame that shows it. The map view has no Build help button.

### Work areas

Use Work areas to see the nodes your gatherers' workers search. The button turns the work-area overlay on and off. It starts
off. It turns off again when a new seed or size starts a new game. The original has no such button.

Pressing Work areas leaves the other buttons as they are, Build help included. Pressing another button leaves Work areas as it
is. Work areas changes nothing in the game.

While it is on, a node in the work area of one of your gatherer buildings shows a translucent yellow tint. The gatherer
buildings are the woodcutter's, stonecutter's, forester's, fisher's, and farm. A building site counts as its building. The
overlay draws one tint mark per node, so a node in two work areas shows one tint. The tint covers the nodes the worker draws
from when he looks for a target. That is the 128 nodes nearest a woodcutter's, stonecutter's, or forester's hut, the 64
nearest a fisher's, and the 7th to the 38th nearest a farm. The nodes lie across the map's edge where the search crosses it.
The castle, the other buildings, and a building taken down and burning show no area. The tint draws over the trees and
figures and under the build markers. It follows every change of the game in the frame that shows it. The map view has no
Work areas button.

While Work areas is on, the Woodcutter, Stonecutter, Forester, Fisher, or Farm button can be pressed. Then every node where
that building fits shows a reach marker. A building fits where Build help would show its marker: the large-building marker
for the farm, the small- or large-building marker for the others. A filled green disc means the worker would find a target
from there: a tree, a node beside a stone heap, ground he may plant on, a free node at a shore, or a field he may harvest
or sow. A red ring means he would find none. The marker judges the ground as it stands, before the building, its flag, and
its road exist. So a target that the building's own site would cover still counts. The reach markers show with Build help on
or off. They draw over Build help's markers. Before the castle stands, no gatherer fits, so no marker shows. Another build
button, or none, shows no reach marker. The markers change with the pressed button and follow every change of the game in
the frame that shows it.

### Settings

Use Settings to change the player's distribution settings ([Distribution](rules/distribution.md)). The button shows and hides
a list over the top left of the map. It starts hidden and hides again when a new seed or size starts a new game. The original
shows the settings as sliders on four panels; the list is a stand-in.

Each setting has a row with its stable name, its word, and its slider step, as in `coal-mine-food: 45850 (step 35)`.
A "-" button and a "+" button follow the row. A press queues the command that sets the setting one step lower or higher.
The step starts from the step the word divides to. While a press of the setting still waits, it starts from the step that press queued.
The step stays between 0 and 50. A press at either end changes nothing.

The list ends with the military settings ([Military settings](rules/military-settings.md)), each a row with its stable name and its value and a "-" and a "+"
button: `attackers` (`weak` or `strong`), the occupation and the kept minimum of each of the four lines (`hinterland-occupation`,
`hinterland-kept`, and so on to `front-line-kept`, 0 to 4), and `castle-defenders` (1 to 99, shown with the knights standing in the castle, as in
`castle-defenders: 3 (standing 3)`). A press moves the value by 1 and stays inside the range. A press that the setting refuses changes nothing: an
occupation below the kept minimum of its line, or a kept minimum above its occupation. In the play script `press-setting` and `set-setting` take
these names too, and `expect setting:<name> = <value>` reads the value (the attackers as 0 or 1).

The command applies at the next tick, and the row shows the new word after it.
Presses before the next tick all count and apply at that tick, in the order you made them. A military press that the other value of its line
holds back (an occupation press and a kept press of one line) counts the value the last press of that other value queued.
Pressing Settings leaves the other buttons as they are. Settings changes nothing in the game itself. The map view has no Settings button.

### The storage panel

With no button on, a click on your castle opens the storage panel over the top of the map. So does a click on your
storehouse whose keeper has arrived. It
shows the storage's type and node, the goods it holds with their counts (`empty` for none), and the two switches of the storage
([The storage switches](rules/storehouse.md)). Each switch has a row with its word (`Goods: Accept`, `Settlers: Refuse`) and three buttons:
`Goods accept`, `Goods refuse`, `Goods empty out`, and `Settlers accept`, `Settlers refuse`, `Settlers empty out`. A press queues the command
that sets that switch of that storage. The panel shows the new word after the command applies at the next tick. A "Close storage" button
closes the panel. Only the buttons take a click. A click on the rest of the panel's box reaches the map under it. The panel closes by itself when its storage burns, is captured, or is gone. It also closes when a new game starts. A click on another player's
storage, on a site, or with any button on (Flag, Road, a building, Remove, Geologist, Attack) opens no panel. The panel is a stand-in for the
original's storage window. The map view has no storage panel. In the play script the `button` step presses the six switch buttons and
Close storage by these labels while the panel is open.

### Winning and losing

You win when you hold more than 75% of the land that all players own and more than 75% of the strength of all knights. The game checks this every 15 seconds
of game time. Nobody wins before the finished buildings of all players reach a minimum together. Another player wins in the same way, and then you lose
([Statistics and the winner](rules/statistics.md)). A line under the seed bar then shows `You have won the game.` or `You have lost the game.` for 10 seconds, once, also
while the game is paused. You can play on, and the winner stays the same. In a game without an opponent the line never shows.

### Pause

Press `P` to pause the game, and press it again to resume. The seed bar shows `Paused` after the tick count while the game is
paused. The key does nothing while the seed field has the focus. A new game starts unpaused. The map view has no game to pause.

While the game is paused, no tick runs. You can move the view, zoom, open panels, and give orders. An order takes effect when the
game resumes, so the map, the Settings list, and the storage panel show its result after the pause. For example, a road can end
at a flag you placed in the pause only after you resume. All your orders apply in the order you gave them, and each repeat
counts. The game runs on from the tick it stopped at and does not catch up on the time of the pause.

### Save and load

Press `F5` to save the game. It goes to the first empty one of ten save slots, and its name is the seed with the game time,
as in `1234567812345678, 1:20.00`. A line under the seed bar shows the slot and the name for 10 seconds. When all ten slots
hold a save, the line says so, and no save is replaced. Delete a slot's file to empty the slot. The line says why when the file cannot be written, or when no load would take the game's
state. The earlier saves stay. Saving changes nothing in the game. It works in a pause too, and the orders you gave in the pause are saved with the
game. The key does nothing while the seed field has the focus. The map view has no game to save.

Start the game view with `--load <1..10>` to go on with the game of a slot. The game goes on exactly as the saved one would have. Its fights,
boats, waiting orders, computer players, statistics, settings, and winner are as they were. It starts unpaused and at 1x, with the view on
your castle, or on the middle of the map if you have none. Its seed and size cannot change, as on a layout. A save needs a content set with the
same rules as the one it was made with. [README](../README.md#save-slots) says where the slots lie and which saves are refused.

### Speed

The Speed button sets how fast the game runs. It shows the speed factor and starts at 1x, the original's normal speed
of 12.5 ticks a second. Each press doubles the speed: 1x, 2x, 4x, 8x, and back to 1x. These are the factors of the
History Edition's game-speed switch; the order of the presses is a stand-in. A frame runs at most 4 ticks times the
factor, so after a long frame the game falls behind the clock and does not catch up. The speed stays when a new seed or size starts a new game. The map view has no
Speed button.

### Refused clicks

A click that is refused changes nothing, and the view shows nothing for it. The game keeps running.
