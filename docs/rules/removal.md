# Removal

This note records what the player's clicks that take a flag, a road, or a building down do in the program, and how
the engine reproduces it. Addresses and routine names are in the [Program index](program-index.md#roads); the walk
home that the settlers take is in [Settlers](settlers.md#walking-home), the goods in [Goods at a flag](goods.md), and
the roads' items in [Roads](roads.md) and [Carriers](carriers.md).

## The clicks and the check

**Status:** confirmed, emulated.

The click handler (`0x440d23`) has two routines for a removal. The remove click (`Click_Remove`, `0x4615cf`) runs the
build-site evaluator (`0x44b6e6`) on the node under the cursor and branches on the class it leaves at `+0x100` of the
player block: class 2 takes a flag down (`Flag_TakeDown`, `0x462153`), class 3 takes a building down (`Building_Remove`,
`0x4617fd`), and anything else asks for the error sound and changes nothing. The road click (`Click_RemoveRoad`,
`0x462d88`) takes a road down (`Road_TakeDown`, `0x462e1d`) where the class is 4. The classes the removal acts on:

| Class | The node | Click |
| --- | --- | --- |
| 1 | A flag the click refuses: a flag with a building at its north-west (the flag byte's bit 4 and a building class there), with a road of water, with a road count other than two, or with two roads to the same flag. | refused |
| 2 | A flag with no road, or with exactly two roads of land to different flags. | takes the flag down |
| 3 | A building that stands (the item's bit 5, the mark of a building that is taken down, is clear). | takes the building down |
| 4 | A node of a road that holds no flag: its flag byte's road bits are not 0, not exactly `0x02`, and not exactly `0x10` (the marks of a building and of the flag of a building). | takes the road down |

The node must belong to the player (the owner bits of the height byte). The castle's node gets class 0: its object's
class in the program's table is one the check passes over, so a click on the castle is refused. The castle's flag has
the castle at its north-west, so it is class 1 and refused. **Emulated:** the verb `remove` with the click `c@x,y` (the
check alone) and `s@0,0` (the check on every node) gives the classes of two games, and the engine's `Game.ClickClass`
gives the same class 1 to 4 for every node; the nodes with another class the check gives (5 to 7: nodes where
something may be built) are not judged. The flag button's and the road button's stand-ins in the engine ask the game which
command a click on a node means (`Removal.CommandAt`).

## Taking a road down

**Status:** confirmed, emulated.

`Road_TakeDown` takes the first two road bits of the clicked node (the lowest, then the next one above; a second bit
of 4 with bit 5 also set is taken for 5) and runs `0x463204` for each. That walk clears the bit of the direction at the node
and then, node after node, the bit that points back and the bit that leads on, until it reaches the flag at the end of the road. A road
that returns to its start flag is taken down the same way: the two walks from the click each end at the flag. **Emulated:** the game `road-long` (a road of six steps from 14,8 to 20,8, clicked at 17,8 with two nodes on each side, `removals.txt`) clears the flag byte of every node of the road, the bit back and the bit forward alike (`0x09` becomes `0x00` at 15,8 to 19,8), and the engine holds the same bytes. On the way:

- The carriers that wait on a node next to a flag (the states `0x42`, `0x43`, and `0x45`) are told to go home
  (`0x463ef9`): they take state `0x44`.
- A settler that stands on a node of the road in state 2 or 3 is sent home (`0x46385b`) with no regard to its heading; at the
  first node and at the flag at the end it must have come along the road (its heading, the direction back, is the direction of the
  walk).
- A settler dismissed this way takes state `0x19`, the search for the nearest flag with a land road, with the mode 0. A boatman
  (job 1) in another state than 2 takes state `0x1a` and keeps his mode ([The boatman](carriers.md#a-road-that-goes)).
  Before that, the state decides what else goes. In state 2 with the mode `0xff` (a worker or a knight on its way to a
  building at a flag) the building's mark of a worker on the way goes. Where the mark was clear, its request counter
  (byte 8) goes down. In state 2 with a road direction as its mode (a carrier on its way to a road) the
  carrier-on-the-way bit of the road's byte at both ends goes. In any other state a good it carries (its mode byte) is
  counted lost (below).
- At the flag at the end the flag's item loses the road's bit in the status byte, the road's byte loses the bit 7 (a carrier on the
  way) and keeps its length class and carrier count (the next road built there overwrites them), settlers on their way to the
  end of this road (state 1, 2, 15, or 5 or 7 on their way to state 2, with the flag as target and the road's direction as mode)
  take the mode `0xfe` and target 0 where the bit 7 had been set, the road's direction byte loses its good and place bits, and
  each good on a place with that direction loses it and gets the flag its turn again.

State `0x44` (`0x43007b`): the carrier takes the node it stands on where the node's settler word is 0. It takes the
clock as its stamp, the timer 0, state `0x19`, and the mode 0. The boatman, job 1, takes state `0x1a` with his mode
kept. Else it tries again at its next turn.

A capture takes down roads by the same walk: `0x430c5b` and `0x430985` call `Road_TakeDown` (`0x462e1d`), so its settlers are
dismissed as here. **Emulated** with a water road. In the games `capture-carrying` and `capture-waiting` a knight of
another player captures the guard hut whose flag holds two water roads. Their boatmen take state `0x1a`, come ashore,
and walk to the castle. The good a boatman carries is counted lost once
(`src/Adapters.Tests/Transport/boatman-removals.txt`).

**Emulated:** the games `road-with-log` and `road-waiting` match the settlers' 16 bytes, the flag items, and the map
bytes. They match after the click and after every pass until the carriers reach the castle's flag. In `road-with-log` a
carrier waits next to the flag at the pass 785 of the chain game. It goes home through the states `0x44`, `0x19`,
`0x10`, and 2 with the mode `0xfe` (`src/Adapters.Tests/Buildings/removals.txt`). **Emulated** with a boatman
(`src/Adapters.Tests/Transport/boatman-removals.txt`): a good carried at the click is counted lost (`click-carrying`,
the sawmill's fill byte). A settler in state 2 with a road direction is dismissed (`castle-coming`). **Emulated** with a
knight on his way to a guard hut: he is dismissed and the hut's byte 8 goes down by one (`knight-road-gone`,
`src/Adapters.Tests/Buildings/military-removals.txt`). **Emulated** with a worker on his way to a hut, in state 2 with
the mode `0xff`: he is dismissed and takes state `0x19`, and the hut's worker mark (byte 5 bit 7) is cleared. The hut's
byte 8 stays (`worker-on-road` and `worker-on-road-late`, `src/Adapters.Tests/Transport/land-road-walks.txt`).

## Taking a flag down

**Status:** confirmed, emulated for a flag with two roads and for a flag with no road.

`Flag_TakeDown` first deals with the settler that stands on the flag's node: in state 5, 7, or `0x4a` its next state (byte 15) becomes
`0x19`; in state 2, where the node has no road bit, it takes state `0x19`. A flag with road bits then joins its two roads:

1. The program walks the first and the last road bit's road to the flag at its end (`Road_GatherSettlers`, `0x463a40`), counting the
   steps and listing the settlers on the road: a carrier in state 3 that is not marked to go (the next state is not `0xff`) takes
   the next state 0 and joins the list; at the flag where the walk starts and at the flag at the end it must have come along the
   road; at the flag at the end a carrier in state `0xe` also joins; a carrier that waits next to a flag (state `0x42` or `0x43`)
   takes state `0x45` and joins.
2. The two far flags' items are joined: each far flag's direction byte for the road keeps its good bits and takes the other far
   flag's direction in bits 3 to 5, each is marked as the road's other end, and the carrier-on-the-road bits of the two ends
   are cleared. The new road's length is the sum of the two, its class (`0x4454e7`) goes into the road bytes of both ends. The join writes
neither the road bits nor the land bits (`+3`, `+4`) of the far flags. Each keeps the kind it had for its road, so
taking down a flag between two water roads leaves a water road (read in `0x462153`, not run;
[Roads](roads.md#water-roads)).
3. With settlers on the old roads the status bit of the road is set at both ends, and the road byte's low nibble takes their
   number, up to the number its class holds (the table at `0x462acd`, read from the program at run time). Past that, the
   settlers of the lists are marked to go from the first: a waiting carrier (state `0x45`) takes state `0x44`, any other settler
   takes the next state `0xff` and a good it carries is counted lost.
4. Settlers on their way to either far flag by this road (the target and the mode are the far flag and its direction) take the
   mode `0xfe` and target 0.

The flag then goes as a flag with no road does: its flag bit is cleared (the road bits stay: they are the new road's), the
settlers on their way to the flag take the mode `0xfe` and target 0, the object byte keeps its top bit only, the link is 0, each good
that lies on its places is counted lost, and the slot is freed (`0x45d974`: the slot's bit in the bitmap goes, and the table's count falls
past the free slots at its end; the item keeps its bytes). A flag with no road skips the join. The player blocks' request words that name the flag
(`0x462bbc`) are cleared; the engine keeps none (not ported).

A carrier in state 3 that is not on the list walks on through the node that was a flag as along one road. The joined road
may hold two carriers at once, and a carrier that comes to its end then counts its turns before it may wait
([Carriers](carriers.md#the-carriers-walk)).

**Emulated:** the game `join` (the through flag at 18,6 of the chain game at the pass 600, with two waiting carriers that go to state
`0x45`, take state `0x43`, and go on along the joined road) and the game `hut-flag-freed` (a flag with a log, a log destined for it,
and a hut, each taken down) match the same bytes. **Not run (inferred):** the case of more settlers than the class holds (the road
byte's low nibble, the mark `0xff`); `RemovalLogicTests` holds a test of the engine's own logic for it on made-up tables.

## Taking a building down

**Status:** confirmed for the woodcutter's hut (the type 2), emulated.

`Building_Remove` marks the building with bit 5 of its status byte, the mark of a building that is taken down. The attack count `0x444954` and the launch `0x44ad82` skip a marked building ([the attack](military-attack.md)). The castle and the storehouse have a branch of their own ([the take-down](storehouse.md#the-take-down)), and so have the military buildings ([below](#taking-a-military-building-down)). The click does not reach the castle's, because its node has the class 0. The routine also clears the bit `0x02` of the node's flag byte and the bit `0x10` of the
flag's. It clears the building's fill bytes, clears the class bytes at `0x42` and `0x44` of its flag (a building site's requests, whose ranks stay,
[Materials for a building site](construction-materials.md#the-request-words)), takes the status bits 3 and 4 off, puts `0x7ff` in the word that held the worker's slot
and the clock in the word at 14. If the worker is inside (bit 6) the bit goes and the worker walks home: a settler of the job 4
loses its job and mode, its timer is 0, and it takes state `0x19` where its node's settler word is its own slot, else `0x1c` (the
claim of the node, then `0x19`). Bit 6 stays set while the worker is out at his work, so he is sent home in the same way, from where he
stands (**emulated**: `forester-out`, `stonecutter-out`, `farmer-tending`, and `fisher-fishing` of `removals.txt`). A worker on his way to the
building has not set bit 6 yet. This routine does not touch him, and the release below sends him home (**emulated**: `builder-on-the-way` of
`construction-removal.txt`). A building site is taken down by the same
routine ([below](#taking-a-building-site-down)).

Then what waits for the building at its flag is released (`Flag_ReleaseGoods`, `0x4312ed`): a settler on its way to the flag with the
mode `0xff` or `0xfe` takes the mode `0xfe` and target 0; a carrier that carries a good to the flag has the destination 0; each good on a
place of any flag whose destination is the flag loses it and gets the flag its turn again, and where the good had a direction the
direction goes and the byte of that direction is made again (the good of the greatest transport priority that holds it, as
[Goods at a flag](goods.md#the-carrier-told-to-fetch) states). Last, if no road leaves the flag (its road bits, after the bit `0x10` is
cleared, are 0) and it holds a flag, the flag is taken down as above, with the goods that lie on it counted lost.

The building burns: the building pass (`0x42cb2d`) takes the clock since its last turn off the countdown at each of its turns (once per phase cycle,
[Settlers](settlers.md#the-pass)), and when the word wraps `Building_Free` (`0x42cf9d`) clears the node's mark `0x40`, object, and link, and frees the slot (the table's count
falls past the free slots at its end). It takes about 8 turns, 264 passes.

**Emulated:** the games `hut-inside` (the worker is inside at the pass 571; it takes state `0x19` and walks home to the castle; the building
burns until its slot is free at the pass 857) and `hut-flag-freed` match. **Inferred, not ported:** the counts of buildings by type in
the player block, and a good whose destination flag holds no building (the program reads a null pointer there; the engine leaves it).

### The goods a storage has handed out

**Status:** confirmed (`0x4617fd`, `0x4312ed`), **emulated** (`src/Adapters.Tests/Storage/slot-releases.txt`).

A good that a storage has handed out lies in one of the two [outstanding slots](storehouse.md#the-outstanding-slots) of the storage's item, or in
the hands of the storage's keeper, until he lays it on the flag. The fill byte of the site that it is bound for counts it.

**The storage goes.** `Building_Remove` counts the good of the first slot lost toward the slot's destination (`Good_CountLost`, `0x462c8d`,
[A good that is lost](#a-good-that-is-lost)), then the good of the second slot, which it reads only where the first slot holds a good (`0x461a42` to
`0x461a78`). After that it takes the stock's gold off the total and frees the item. A fill byte that counts one less lets its site ask again.

**The keeper is outside.** The branch that sends the worker home sets byte 11 of a settler of the job 4 to 0 (`0x461f8a`). A keeper with a good in his hands loses it with
his job and walks home. His word 12 is not read, so the site is not told, and its fill byte stays one too high.

**The flag a good is bound for is released.** `Flag_ReleaseGoods` runs for the flag of a building that goes, and changes nothing else about the
storage:

- A keeper with a good for the flag in his hands (state 3 or `0xd`, or state 5 or `0xb` with the next state `0xd`) keeps the good, and its destination becomes 0.
  He lays it as a good with no destination.
- The last loop (`0x431882` to `0x431924`) looks at each storage item in use, of every player. Where the second slot's word `+0x3e` names the flag, its good `+0x3b` becomes 0 and
  the word stays. Then, where the first slot's word `+0x3c` names it, the second slot moves up as in the
  [carry-out](storehouse.md#the-keeper). The loop does not test whether a slot holds a good, so a free first slot whose word still names the flag takes the
  second slot's good.

A good taken out of a slot is gone. It does not return to the stock, and nothing counts it lost.

**The goods switch.** The refuse and the empty-out button of the goods switch run the goods part of the release (`0x4311e6`) for the storage's own flag. Its tail
(`0x43144f`) runs through the same loop. It empties the slots of every storage that name the storage's flag. Goods that the storage's own slots hold for other flags stay, and
its keeper goes on carrying them out.

**Emulated:** a storehouse serves two sites, and the castle has nothing to hand out.

- `storehouse-down`: the storehouse goes with a plank for each site in its slots. The fill bytes of both sites fall by one at once. The castle, which has planks
  again, hands out for both sites from the seventh pass after the take-down on.
- `flag-first-slot`, `flag-second-slot`, `flag-both-slots`: a site goes, and the slots with a plank for it are emptied. The slot that stays moves up where it
  was the second one.
- `keeper-outside`: the storehouse goes while its keeper stands on the flag. The two goods of the slots count lost, and the plank in his hands does not.
- `keeper-outside-site-down`: the site that the keeper's plank is bound for goes. He lays the plank with no destination.
- `goods-refused`: a refuse press sets bit 0 of the item's byte 1 and leaves both slots as they are.

The loop's use of a word that a free slot keeps is confirmed by address and tested on made-up tables.
`play/storehouse-slot-goods.play` and `play/storehouse-keeper-outside.play` play the take-down, the refuse press, and the release on the basic set.

### The burning draw

**Status:** confirmed from the code of `Building_Draw` (`0x44e329`) and the data `Gfx_SpriteLists` (`0x44e114`). Not emulated.

`Building_Draw` tests the mark of a building that is taken down (bit 5 of the status byte) and jumps to its burning branch at
`0x44dedc` where the mark is set (`0x44e37f`); a building without the mark is drawn by its type through the jump table at `0x44e3aa`.
The branch does this, in order:

- **The sound.** The countdown is the word that held the worker's slot. Where bits 3 and 4 of it are both set, the branch asks once
  for sound `0x54` through `0x44fe05` (`0x44df40`) and sets bit 3 of the status byte. Otherwise it clears that bit. The sound plays
  while the countdown passes through those values. **Not ported:** the map view plays no sound.
- **The countdown.** It reads the game clock at state `+0x206` and stores it in the word at 14. It takes the clock since the old word
  off the countdown, as the building pass does. Where that borrows, it sets the countdown to 0 and draws neither the building nor its
  flames. The draw thus writes the countdown and the stamp back into the building every frame the building is on screen.
  **Not ported:** the engine's view derives the countdown at the clock and writes nothing (INV-0016). The burn's own pass keeps the
  count off screen.
- **The building.** It draws the building as usual through `Building_DrawByType` (`0x44e385`, called at `0x44dfc2`), the tail of
  `Building_Draw` that dispatches by the type, a site's stage included.
- **The list.** It picks a flame list by the building's type. That is the list of the type's number, or list 0 for a building site
  whose progress word at 12 is below 16000. A site has bit 7 of the type byte set. `Gfx_SpriteLists` starts with 25 word offsets
  from its own start, one per list. A list holds 3 bytes for each flame. The first is a size byte, 0 for a small flame and 8 for a
  large one. The others are a signed x and y offset in pixels from the building's draw position. A byte of `0x80` or more ends the
  list. The types 7 and 8 share one list.
- **The flames.** The phase of the first flame is the countdown shifted right by 3, masked to 0 to 7, and inverted (`^ 7`), so it runs
  from 0 at the start of the burn. Each flame draws the entry of its size byte, plus the phase, plus 136 through
  `Gfx_DrawSpriteBase320` (`0x44e0d1`), so the entries 456 to 471 ([Graphics images](graphics-images.md)). Each further flame of the
  list adds 3 to the phase, modulo 8.

**Inferred:** the flames' alignment to the building is that of the building's own draw position, as for the objects
([Map objects](map-objects.md)).

### The butcher's shop

**Status:** confirmed, emulated.

The same routine takes a finished butcher's shop (type 0xd, a large building) down. The five games of `butcher-removals.txt` match the engine byte for byte: the
butcher inside waiting for a pig, at work with the node held, out on the flag with the meat, and a pig on its way to the shop or held on site. The butcher inside
loses his job and walks home as the miller does; the meat in his hand is lost, and the fill byte is cleared with the building, so no good stays counted as on its way
([Butchering](butchering.md#removal)).

### The farm

**Status:** confirmed, emulated.

The same routine takes a finished farm (type 0xc, a large building) down. The games `farmer-inside` (the farmer searches for a node at the
pass 600) and `farmer-tending` (he is out on the fields at the pass 1200) of `removals.txt` match the engine byte for byte. The farmer inside
loses his job and walks home as the woodcutter does. The farmer out on the fields takes state `0x19` where he stands and walks home. The fields are
objects of the map and the routine does not read them: the field he sowed, and any other, stands on and goes on growing and decaying in
the object pass ([Farming](farming.md#the-fields-in-the-object-pass)).

Grain in play at the click is emulated in two games that set ripe fields in the farmer's reach (the verb's SETS field, as `goods:` sets
them) and match the engine byte for byte. In `farmer-grain-walking` (the click at pass 1260) the farmer walks back from a harvest with
the grain in hand (state `0x10`, byte 14 is 1). The click leaves the flag's goods alone, the farmer walks on to the castle as a settler
sent home does, the building burns until its slot is free (pass 1517), and no line of the flag's goods follows the click: the grain in his hand is not put down. In `farmer-grain-on-flag` (the
click at pass 1330) the farm's flag holds the harvested grain: the grain goes where the flag's goods go, the carriers take it on
(the flag lines at passes 1352 and 1421), and the flag goes on carrying after the farm is gone.

## Taking a building site down

**Status:** confirmed, emulated for the forester's site (small) and the sawmill's (large).

A building site is a building with the construction bit, and `Building_Remove` (`0x4617fd`) has no branch of its own for it: the
take-down above runs unchanged, and the remove click reaches the site as it reaches a hut (the check gives the node class 3). A finished building's weight leaves the player's weight counter `+0x116` ([The weight counter](computer-executor.md#the-weight-counter)); a site has the construction mark and takes none off.
What the routine does to the parts of a site:

- **The worker at work.** The builder at work (job 3, state 9) and the digger at work (job 2, state 8) hold the status byte's worker bit
  (bit 6, set while the worker is inside or at work). The routine clears the bit and sends the worker home as it does a woodcutter: where its node's
  settler word is its own slot it takes state `0x19` with mode 0, else `0x1c`; the job stays. **Emulated:** the games `builder-at-work` (the
  builder at the pass 400, state 9, takes state `0x19` at once and walks home) and `digger-at-work` (the digger in state 8 at the pass 600) match
  the settlers' 16 bytes and the site's bytes after every pass.
- **The worker on the way.** The routine does not touch a worker that has not yet come in (its bit is clear), but the release of what waits for the
  site's flag (`Flag_ReleaseGoods`, `0x4312ed`, [above](#taking-a-building-down)) does: a settler on its way to the flag with the mode `0xff` takes the mode `0xfe` and
  the target 0, and walks home by its own walk. The request-failed bit (`0x80`) of the site's status stays. **Emulated:** `builder-on-the-way` and `digger-on-the-way`.
- **The site's bytes.** The fill bytes (`+8`, `+9`: the planks and stones on site, each as the count on site times 16 plus the count on the way), the byte of the planks the site needs
  (`+0x10`), and status bits 3 and 4 are cleared; the byte of the stones it needs (`+0x11`) stays and nothing reads it; the word at 14, which held the target height,
  takes the clock; the worker word takes `0x7ff` and counts down as the burn of a hut does. The planks and stones on site therefore end with the site, and no count of
  the player's goods rises or falls (a good counted lost is one that lay on a flag or on a carrier, [below](#a-good-that-is-lost)). **Emulated:** the verb `construct`
  (the castle hands goods out) with the remove click before the pass 300 (`fill-on-the-way`: byte 8 reads `02`, two goods counted on the way) and before the pass 470
  (`fill-on-site`: `11`, one delivered and one on the way): byte 8 reads `00` after the click, and the site's bytes, the builder's walk home to the pass of its first wait, the map
  bytes, the counts of the tables, the castle's keeper, its outstanding slots, and the generator match to the end of the burn. The goods the
  click releases are compared in `goods-waiting`, `goods-carried`, and `goods-at-the-flag`, which lay them by hand.
- **The request classes.** The class bytes at `+0x42` and `+0x44` of the site's flag are cleared, their ranks stay ([Materials](construction-materials.md#the-request-words)), so no
  flag's turn serves the site any more.
- **The goods on the way.** A carrier that carries a good for the flag has the destination 0, and each good that waits on any flag with the flag as its destination loses
  it and its direction (`Flag_ReleaseGoods`). The goods then get their turn at their flag: a good with no destination is searched a storage ([Goods at a flag](goods.md)),
  and where the storage is the flag's own (a good that lies on the castle's flag) with a road holding a carrier, it takes that road's direction at once and keeps no
  destination (`0x464539`). **Emulated:** `goods-waiting` (a plank and a stone on the castle's flag, destined for the site, at the pass 110), `goods-carried` (the plank on
  its carrier, the pass 140), and `goods-at-the-flag` (the pass 180, the goods past the castle's flag on their way to the site's, the builder still on the way): each matches
  the flags' items (goods, destinations, directions), the carriers, the site, and the generator after every pass.
- **A site nobody has reached.** The flag of a site with no road is taken down with it, as a hut's flag is (`0x462153`): `site-unreached` (a forester's site with a flag of its own, taken down at
  the pass 45) frees the flag's slot and the node, and the burn frees the site's slot after 264 passes.
- **The burning large site.** The evaluator's third-ring term (`0x44c151` to `0x44c204`, [the digger](digging.md#a-site-that-waits-in-the-build-site-evaluator)) tests only the
  construction bit and the progress word 0, so a large site taken down before its digger finished still counts, and it reads the word at 14, which now holds the clock of the
  take-down, by its low byte as a height. **Emulated:** `sweep-removed-site` (the sawmill's site taken down at the pass 100): the four nodes that read the site 4 with the heights 12 to 15 while it waited
  read the site 3 with the height 0, and the engine's evaluator matches every node of the verdict.
- **The heights a digger changed** stay as the digger left them: nothing in the routine writes a height.

**Not ported:** the player block's counts of buildings by type and the request words that name the building (as for a hut, above).

## Taking a military building down

**Status:** confirmed, emulated for the guard hut, the watchtower, and the large castle (`src/Adapters.Tests/Buildings/military-removals.txt`).

A building of the types 0xb, 0x15, and 0x16 takes a branch of `Building_Remove` (`0x4617fd`). The type byte with its two player bits dropped is `0x2c`, `0x54`, or `0x58`.
A site has bit 7 and is no military building yet. The branch runs after the routine has marked the building (bit 5 of its status
byte) and cleared the marks of its node and its flag, as [above](#taking-a-building-down):

- **The player's count.** The count at state `+0x4c` falls by the high nibble of byte 9 of the item. A finished military building holds 0 there.
  The gold a finished military building holds is lost the same way: [Gold and morale](military-gold.md#the-gold-a-building-loses).
- **The territory.** The word at 10 of the item is the head of the list of knights inside. Where it is not 0, the routine calls `Territory_Update`
  (`0x45e375`) for the building's node. The building is marked, so the update counts it among the buildings that claim nothing. Each node that
  only its claim held loses its owner ([Territory](territory.md#the-owner-assignment)). Where the word is 0, the knights are still on their way or
  one stands at the door. The routine then makes no call, and no node changes its owner. The building's occupied bit (bit 4 of byte 5) goes after the call.
- **What the building keeps.** The common part of the routine then clears bytes 8 and 9, so the knights on the way and inside go with them. It also clears byte `0x10` and
  bit 3 of the status byte. It puts `0x7ff` in the word at 10 and the clock in the word at 14, as for a hut. The building burns as a hut does.
- **The knights inside.** Bit 6 of the status byte is set when a knight reaches the door, so it marks a building whose first knight has arrived.
  Only where it is set, the routine clears the bit and walks the list of knights from the head it held, which is the knight that came last. It reaches each next knight
  through the word at 14 of the settler's item. A knight whose node's settler word is its own slot takes state `0x19` with mode 0.
  Any other knight takes state `0x1c`, which claims the node and goes on as `0x19` ([Settlers](settlers.md#walking-home)). The knight keeps its job, its timer, and
  the rest of its item. So a knight inside waits out the timer it had (6000 and what its promotion draws added) before its search for a flag begins.
  A layout can stand a knight in a building (`0x41f2d2` sets only the occupied bit). Such a knight stays inside, because the loop does not run for it. This is **inferred**
  from the code and not emulated. The engine keeps such a knight inside, in its inside state on the building's node, after the building's slot is
  free (`MilitaryRemovalLogicTests`). The inside turn reads nothing of the building.
- **The knights on their way.** The routine does not touch them. `Flag_ReleaseGoods` (`0x4312ed`, [above](#taking-a-building-down)) takes a settler
  that walks to the building's flag with the mode `0xff` or `0xfe`. It gives the settler the mode `0xfe` and target 0, so the knight goes on to the castle.
  **Emulated:** in `guard-hut-on-the-way` the click comes at the pass 100, before the knight left the castle's flag. No node changes its owner, and the knight
  ends in the castle. A knight at the door has state 4, bit 6 set, and no place in the list yet. The door's turn finds the
  building burning (`0x43d6e9`) and sends the knight home (`guard-hut-at-the-door`).
- **The walk home of a knight.** The search of state `0x19` ends in state `0x35` for the jobs 22 to 26 (`0x435821`). State `0x35` (`0x435e5d`) takes
  the clock since its last turn off its timer. It then looks at the six neighbours for a knight of another player in state `0x35`, where a fight begins. After that it
  goes on into the body of the free walk of `0x436c38` (`0x436c70`). Every other part of the walk, and its arrival (`0x437ddd`), is the free walk's.
  A game of one player has no knight of another, so the knight runs the free walk. The engine ports the look at the neighbors ([The fight](military-fight.md)). **Emulated:** all seven
  scenarios compare the knights' 16 bytes through their walk to the castle.

**Emulated:** `guard-hut-occupied`, `watchtower-occupied`, and `large-castle-occupied` hold one, two, and three knights inside. The click comes at the pass 340, 420,
and 500. The scenarios match the knights' bytes through their walk home into the castle, the building, the nodes whose owner changed, and the count of owned nodes.
The player's nodes beyond the castle's go, and the castle's 217 stay. `two-guard-huts` removes one of two occupied guard huts. The nodes the second one
claims stay the player's.

### The take-down of a lost node

**Status:** confirmed, emulated (`guard-hut-border`, `guard-hut-chain`, `lost-ends`, `lost-chain`).

Where the update takes a node from its owner, `Territory_Assign` (`0x45eb4c`) clears the node's owner bits and lowers the old owner's count. It then calls
`0x45ed5f` before it gives the node its new owner. The routine works on the node and its six neighbours in this order, each as the click would,
with no check of the click, because the node has no owner now:

1. A node whose object code is 2, 3, or 4 (a building or a site) is taken down by `Building_Remove`. A building that is marked already is left as it is.
2. Where the node holds no flag (bit 7 of its flag byte is clear) and its road bits (the low six) are not 0, `Road_TakeDown` (`0x462e1d`) takes down the
   road through the node.
3. For each neighbour in the order east, south-east, south, west, north-west, north, the routine runs the same test for a building on it.
   Where the node itself holds a flag, it also tests the neighbour's road bit that points back at the node (bit 3, 4, 5, 0, 1, 2).
   Where that bit is set, `Road_TakeDown` takes the road through the neighbour down.
4. Where the node's object code is 1 (a flag), `Flag_TakeDown` (`0x462153`) takes the flag down.

The settlers on a road that goes, and the goods on the flag that goes, are dealt with as the routines above deal with them. The update visits the nodes
of its square in order from the north-west. So a lost node is handled after the nodes before it, and a road that an earlier node took down is gone when a
later node looks for it. The castle's node holds its claim outright, so it is never lost and the castle's branch is not reached.

**Emulated:** `guard-hut-border` lays a flag, a road of seven steps, and a building site on nodes only the guard hut holds, with a carrier on the road and a
stone on the flag. It removes the guard hut. The road, the site, and the flag go as the original takes them down. The carrier and the stone take the
same states and places, and the nodes the castle claims stay.

`guard-hut-chain` places a second guard hut on a flag the first one's road reaches. It removes the first hut, then the second. The second hut's own node and flag
are held by its claim only. The update of the second hut's removal runs after the hut is marked and before its request words, its knights, and its goods are dealt with.
It takes the hut's flag down by the rule above, and the later steps run on that flag's freed item as the engine's do.

### A road of one step at a lost flag

**Status:** confirmed (`0x45ed5f`, `0x462e1d`, `0x444b29`, `0x462153`), **emulated** (`src/Adapters.Tests/Buildings/one-step-roads.txt` and the runs below).

The neighbour of a lost flag can hold a flag itself, at the other end of a road of one step. Step 3 then calls `Road_TakeDown` on that flag. The routine treats the
flag as a node of a road:

- It first runs `Road_WalkEnds` (`0x444b29`), which walks the node's lowest and highest road direction to a flag. Where the flag has one road alone, or where one of the
  two directions leads to no flag, nothing is taken down.
- Else it takes down the roads of the lowest and the second direction, whether or not one of them leads to the lost flag. The far ends lose their road as on any take-down.
  The item of the flag itself keeps both roads: its status byte, its road bytes, and the directions of its goods stay (`kept-flag`).

So a lost flag can still hold roads of one step when step 4 takes it down, and `Flag_TakeDown` joins the roads of its first and last direction, whatever their number:

- **Two roads** become one (`lost-ends`). Its middle node lies on the lost land, so the road goes when one of its flags is taken down.
- **One road** is the first and the last at once, and the original joins it with itself. Where the flag at its other end stays, that flag keeps a road bit and an item that
  names itself as its own far end, and the lost node keeps its road bit. Where the flag at the other end is lost too, its own take-down follows a road with no end: the run did
  not return, and it read memory of no item (from `0x463d43` on). In a row of three flags nothing of this is left, because the flag in the middle has two roads (`lost-chain`).
- **Three roads**: the one between the first and the last stays with no flag at its end. The run with all four flags on the lost land did not return either.

The recordings hold the cases the original plays to a clean end. For the others the engine has a stand-in ([In the engine](#in-the-engine)).

## A good that is lost

**Status:** confirmed by the code; the case of a log with the castle as its destination is emulated.

`Good_CountLost` (`0x462c8d`) takes the good's code and the destination word. The goods 14 and 15 count the total of resource 1 (state `+0x4c`)
down by one. A good whose kind (the table at `0x462d6d`, read from the program at run time) is 0 or 1 lowers byte 8 or byte 9 of the item of the building at the destination flag by one, as a byte,
unless the type with the construction bit and the type bits (a castle that stands, `0x18`, or the type `0xa`): the castle that is built still counts (**emulated**:
the byte 9 of the castle's fill fell in `hut-flag-freed`).

## The castle and its flag

**Status:** confirmed, emulated.

The castle's node and its flag cannot be taken down by a click: the check gives the flag class 1 (the castle stands at its north-west) and the node
class 0 (see the table). The clicks do not reach the branch of `Building_Remove` for the type `0x18` (settlers sent home from the castle, its storage freed, the territory
updated with `0x45e375`). The capture of a castle runs it ([The capture](military-fight.md#the-capture)), and the engine ports it
([Storehouse](storehouse.md#the-walk-home-the-take-down-and-the-fall-in-the-engine)). **Emulated:** the game `refusals` clicks the castle's flag,
the castle, the hut's flag, and a flag as a road, a node of no road, and a node of nobody's: each gets sound 4 (the error) and changes nothing.

## In the engine

- `Removal` (`src/Application/Buildings/Removal.cs`), a behavior of the application layer: the click class (`ClickClass`), the take-downs (`RemoveFlagAt`, `RemoveBuildingAt`, `RemoveRoadAt`, `TakeFlagDown`), the burn of a building, and the split of a road by a flag (`SplitRoad`). A military building's take-down runs `Territory.Update` and sends its knights home (`SendKnightHome`); `Removal.TakeDownLostNode` is `0x45ed5f`, which `Territory.TakeDownLost` calls for each node the update takes from its owner. A knight's walk home runs as the free walk (`KnightWalks` in `HutWork`). `Removal.CommandAt` is the command a click means. `CommandKind.RemoveFlag` (5), `RemoveBuilding` (6), and `RemoveRoad` (7) run through `RemoveFlagHandler` (`src/Application/Transport/`), `RemoveBuildingHandler` (`src/Application/Buildings/`), and `RemoveRoadHandler` (`src/Application/Transport/`).
- The table slots: a flag's or building's slot freed is `Flag.Free` or `Building.Free()`; the next flag or building takes the first free slot (`0x45d7ad`, `0x45da8f`).
- `RuleTables.FillCounterOf` (`0x462d6d`) and `RuleTables.RoadCapacity` (`0x462acd`).
- The states `0x44` and `0x45` (`Dismissed`, `Rejoined`) and the carrier's end-of-road counting (`Wait` in `src/Application/Transport/CarrierBehavior.cs`).
- Departures: the engine's flag table has no dummy, so a flag can hold slot 0, and a settler's target 0 would match it; the original's test of a waiting settler's target (state 1) is left out, and so is the match of a walk to a storage (`ToStorage`), which names no flag ([Goods at a flag](goods.md) states the dummy); a carrier that waits has the
  flag's slot in the target where the original keeps a pointer, so the bytes of a settler in state `0x19` that was one are masked in the test.
- **Stand-in** at [a road of one step at a lost flag](#a-road-of-one-step-at-a-lost-flag), for a defect of the original
  ([ADR 0026](../adr/0026-the-engine-does-not-reproduce-a-defect-of-the-original.md)): `Removal.TakeFlagDown` joins two roads alone. A single road is taken down
  with the flag, and of three or more the ones between the first and the last are. The original joins a single road with itself, and its game can hang at it.
  Where `Removal.TakeRoadDownAt` takes two roads down at a flag, that flag's item loses them too, with the directions of its goods, where the original leaves them in.
  A capture (`Removal.HandOver`) goes through the same routines. A road of one step from the captured building's flag to a flag with no other road stays there, as the
  original's `Road_TakeDown` leaves it (**inferred**).
  Tests: `OneStepRoadRemovalTests` (the recordings) and `MilitaryRemovalLogicTests` (made-up tables). `play/basic-one-step-roads.play` shows it in the game view.
- The goods a storage has handed out: `Removal.FreeStorage` counts the slots' goods lost, and `Removal.ReleaseGoodsFor` takes the released destination from the
  keeper's good and empties the slots. Tests: `SlotReleaseRecordingTests` (`slot-releases.txt`), `StorehouseTakeDownTests`, and `StorageSwitchCommandTests` (made-up tables).
- The drawing: the stand-in button "Remove" in `MapViewControl`. A building that burns is drawn with its flames over it until its
  countdown runs out (`ObjectDraws.Of`, ADR 0021); the view derives the countdown at the game's clock and writes no game state (INV-0016).
  The History Edition source reads the flame lists (`FlameLists`, `src/Import.HistoryEdition/`) and picks a type's list by the
  type's original code, so a type with no code has no flames; the basic set places flames of its own making. Tests: `ObjectDrawsTests` (the draw list, the phase, the digest) and `FlameListsTests` (the lists from a program built in code).
- Tests: `MilitaryRemovalTests` (the verb's games for the three military types, `military-removals.txt`) and `MilitaryRemovalLogicTests` (made-up tables: the knights, the territory, and what stands on the lost nodes); `RemovalTests` (the verb's games and classes, `removals.txt`) and `RemovalLogicTests` (the engine's own logic, made-up tables);
  `SawmillRemovalTests` (a sawmill's worker waiting, sawing, and out with the plank, `saw-removals.txt`, [Sawmilling](sawmilling.md#removal)).
- A site taken down (`Removal.TakeBuildingDown`) keeps its `Building.Site` with the planks it needs set to 0; `BuildSite.Evaluate` reads the clock (`Building.Stamp`) as the height of a large site taken down while it waited. The remove click reaches a site through the same command (`RemoveBuilding`). Tests: `ConstructionRemovalTests` (`construction-removal.txt`, the emulator verb `remove` with clicks written `N=click`).
