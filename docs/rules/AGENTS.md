# Rule notes

This folder records the rules that the project recovers from the game's program. Each file covers one
topic. The engine reproduces these rules ([ADR 0003](../adr/0003-rule-fidelity-not-state-identity.md)).

## Reference build

Every address in this folder refers to this one build of `Siedler1.exe`, the program of The Settlers
History Edition ([ADR 0004](../adr/0004-history-edition-is-the-reference-install.md)):

- File size: 3023280 bytes.
- SHA-256: `0113d8b31268a5848e6827da32a970d7c6a0aab33ff28cc8f11a974b3679dbd5`.
- Version: the file carries no version resource.

A different build can move every address. Before you cite an address, check the SHA-256 of your
`Siedler1.exe` against the value above.

## Address notation

An address is a virtual address in the loaded image, at the image base `0x400000` that the file
declares. Write it in lowercase hexadecimal with the `0x` prefix, for example `0x41da10`. This is the
notation that REA shows. Do not cite a file offset.

## Contents of a rule note

Each rule note holds:

- The rule, in our own words.
- One or more addresses as evidence. The game's manual in the install
  (`THE SETTLERS - Manual-EN.pdf`) is also valid evidence; cite it by file and page. So is official
  material of the original game, such as screenshots and the reference card (`AGENTS.md`, "Game
  install"); cite an image by file name and a PDF by file and page.
- A status: **confirmed** when the code at the address shows the rule, **inferred** when the rule
  follows from the code but no single address shows it, or **stand-in** when the engine supplies a value
  or a check that the program does not confirm.
- The mark **platform layer** when the evidence lies outside the game code (`CONTEXT.md`). The platform
  layer is new Windows code, so such a rule may differ from the DOS original.

A rule note never holds decompiler output, assembly, byte sequences, or byte patterns from the program
([INV-0001](../invariants.md#inv-0001)). Describe what the code does, and cite where. Cite a routine that
the program index names as `Name` at `0xaddr` on its first mention, and by name after that.

A note may end with `## In the engine`: the source files that implement the rule and every place where the
engine departs from the program. The engine holds its state typed and in three layers (ADR 0013). A rule note
cites a rule's code under `src/Application/`, which holds the behaviors, the handlers, and `Game`. It cites the
typed state the rule reads under `src/Domain/`, such as `Settler`, `Job`, `Activity`, `Flag`, `Road`, and
`RuleTables`. It cites the original's encoding under `src/Adapters/Simulation/`, which holds the importers and
exporters. A note states a rule over typed fields. It names the original's byte, mask, or code only as evidence
or as the value an exporter writes.

## Program index

[Program index](program-index.md) records where routines and data lie in `Siedler1.exe`, under our
own names. The index links to the rule notes and does not restate the rules.

Investigate the program in this order:

1. Read the program index.
2. Search and read the local dump in `re-local/dump` (below).
3. Use REA only for a question that the dump cannot answer yet.

When an investigation names or explains a routine, a datum, or a save field, add or update its row in
the topic tables and take its area out of "Unexplored". Then rebuild the index's generated sections, the
"By address" table and the coverage line, with `mise run index`. Do both in the same commit as the
rule note. Never edit a generated section by hand.

REA opens `Siedler1.exe` directly and does not read the Ghidra project in `re-local/ghidra`. Apply
what REA finds, such as a missing function, a function's boundaries, a type, or a comment, to the
Ghidra project as you go.

Never edit the dump by hand: the next dump run overwrites it. A dump run is costly. Write the dump
again only when all of these hold:

- The implementation of the scope is done. Never run it during an investigation or a slice, or only
  because the program was opened or a finding was made.
- The Ghidra project holds a change that alters what the dump says about code: a function created, a
  function's boundaries fixed, or a type or signature that changes the decompiled code. Names and
  comments alone do not count, because the program index carries them.
- Later work reads the dump again. Otherwise the change waits for the next dump run that is due
  anyway.
- The user agreed to this run, after being told the changes that make it necessary.

When the run must change only the tables of the dump, write it in index-only mode
(`tools/GhidraDump/README.md`). Import the program into a new project only when `re-local/ghidra` holds
none: the import replaces the project and loses every change applied to it.

Every git worktree, a scope's included, shares the Ghidra project and the dump in `re-local/` of the
main checkout (`tools/GhidraDump/README.md`). `mise run ghidra:update` from a scope applies the index of
that scope to the shared project. An import or a full dump from any tree replaces the shared project or
the shared dump. Ghidra's project lock refuses a second run on the project while one runs, and an
import or a dump stops before it touches a folder while the lock file exists
(`tools/GhidraDump/README.md`, "Run").

REA's Ghidra provider keeps names only while the program stays open in REA, and it names only routines
that it found: use `annotate_native_function`, since it rejects `set_address_name` and
`set_addresses_names`. To read REA output with our names, set the index names again in each new REA
session.

To search the whole program, use the local dump in `re-local/dump` (`tools/GhidraDump/README.md`):
`functions.tsv` and `strings.tsv` find a routine by string, caller, or callee, and `state_fields.tsv`
finds the routines that read or write a field of the game state. The dump carries the index names.
When the dump is missing, build it before you investigate.

## Topics

- [Game code](game-code.md): where the game code lies inside `Siedler1.exe`.
- [Timing](timing.md): the timer, the game clock, and how the main loop advances the simulation.
- [Map start](map-start.md): the random generator, the free-game seed, the opponents drawn from the seed, and where the
  seed enters the map generation.
- [Map form](map-form.md): the map sizes, the layout of the map in memory, the canonical form the engine and the
  emulator harness write for comparison, and the generation passes.
- [Map objects](map-objects.md): which sprite an object code draws, where it sits on its tile, and its
  transparency.
- [Map object codes](map-object-codes.md): what each object code 1 to 127 is, its class, sprite, scatter pass,
  and its name for the name table.
- [Sound files](sound-files.md): the numbered sound files in `snd/`, their headerless 8-bit format, and
  the sample rate.
- [Music file](music-file.md): where the program loads `snd/music_1.midi` and the Standard MIDI File it holds.
- [Text files](text-files.md): the language files in `loca/`, their `KEY="VALUE"` lines, and which
  lines the program skips.
- [Graphics archives](graphics-archives.md): the three `loca/SPA*.PA` archives, their header and table,
  the entry numbering, and the slots the program fills with copies.
- [Graphics images](graphics-images.md): the palette entries, the 10-byte header of a graphics entry, the
  raw images the program draws opaque, the transparent sprites, the sprites over color 8, the masks, the
  textured fill, and the corrupt entries.
- [Item tables](item-tables.md): the four tables of fixed-size records in the game state block and how the
  program allocates a slot.
- [Build sites](build-sites.md): how the program judges a node for a flag, a building, or the first castle.
- [Castle](castle.md): how the program places the first castle and what the castle holds.
- [Territory](territory.md): how the update gives the nodes around a building their owners. It covers the claims, their weights, the tie rule, and the count of owned nodes.
- [Flags](flags.md): where a flag may stand, what the placement writes, and how a flag is drawn.
- [Roads](roads.md): how the player draws a road between two flags, what it writes, and how it is drawn.
- [Carriers](carriers.md): how a road gets its carrier or boatman, his walk from a storage, and where he waits.
- [The boat builder](boat-builder.md): the boat builder's requests for a worker and for planks, his work, and how the
  growing boat is drawn.
- [Settlers](settlers.md): how a building asks for a worker, the route search, and the worker's walk.
- [New settlers](new-settlers.md): how a player's timer makes settlers without a job and knights in its storages, and the cap
  on a player's settlers.
- [Goods](goods.md): how a good on a flag gets its destination, and how carriers lift, hand over, and deliver it.
- [Woodcutting](woodcutting.md): the woodcutter's work cycle and how a felled tree leaves the map.
- [Construction](construction.md): how a building site asks for its builder, how he builds in state 9, how a finished building asks
  for its worker, and how a site is drawn as it grows.
- [Construction materials](construction-materials.md): how a site asks for planks and stones, how the castle hands them out, and how a
  delivery counts into the site.
- [Digging](digging.md): how a large building site asks for a digger and how he levels the site's ground.
- [Forestry](forestry.md): the forester's work cycle and how a sapling grows into a tree.
- [Stonecutting](stonecutting.md): the stonecutter's work cycle and how a stone heap leaves the map.
- [Sawmilling](sawmilling.md): the sawmiller's work cycle and how a sawmill turns logs into planks.
- [Food buildings](food-buildings.md): the six building types of the food chain, the jobs and tools they ask for, and the goods 1 to 26.
- [Fishing](fishing.md): the fisher's work cycle, how he picks a node at a shore, and how a cast takes a fish from the lake detail.
- [Farming](farming.md): the farmer's work cycle, how he sows and harvests a field, and how the fields grow and decay in the object pass.
- [Milling](milling.md): the miller's work cycle, the mill's request for grain and its rank, and how a mill turns grain into flour.
- [Baking](baking.md): the baker's work cycle, the bakery's request for flour and its rank, and how a bakery turns flour into bread.
- [Pig farming](pig-farming.md): the pig farmer's work cycle, the pig farm's request for grain and its rank, and how the pigs grow.
- [Butchering](butchering.md): the butcher's work cycle, the shop's request for pigs and its rank, and how a butcher's shop turns a pig
  into meat.
- [The split of grain](grain-split.md): how grain is shared when the mill and the pig farm both ask for it.
- [Removal](removal.md): what taking down a flag, a road, or a building does.
- [Distribution settings](distribution.md): the 14 request words and nine tool weights of a player, their defaults, the handlers that read them, and what the original's panels write.
- [The geologist](geologist.md): how a geologist is sent, how he searches, tests a node, and signs it, and how he returns.
- [Mining buildings](mining-buildings.md): the four mines, the two smelters, the toolmaker, and the weaponsmith: their size, materials, doors, drawing, workers and tools, the mine site, and the first settlers of the new jobs.
- [Mining](mining.md): the miner's food check, digging, depletion, output, and the empty report, and what a dig does to the map's counts.
- [Toolmaking](toolmaking.md): the toolmaker's requests for planks and iron, their ranks, the toolmaker's work, and the pick of the tool by the nine tool weights.
- [Smelting](smelting.md): the two smelters' requests for coal and ore, their ranks, the smelter worker's work, and the step out with the metal.
- [Weaponsmithing](weaponsmithing.md): the weaponsmith's requests for coal and iron, their ranks, the worker's work, the alternation of the sword and the shield, and the step out with the weapon.
- [Military buildings](military-buildings.md): the guard hut, the watchtower, and the large castle: their size, materials, doors, drawing, room for knights, and the call that ends their construction.
- [Military settings](military-settings.md): the attackers, the occupation and the kept minimum of each line, and the castle's defenders: their start values, the panel clicks, and the castle's handler.
- [The attack](military-attack.md): the click that opens the attack window, the count of knights it offers, its buttons, the launch that picks the knights, and their walk to the target's flag.
- [The fight](military-fight.md): how a defender comes out, the states of both knights, the draws that decide the winner and shape the blows, the loss of the loser's weight, and the capture of an empty building.
- [Gold and morale](military-gold.md): the gold a military building holds and asks for, the knights' counts and weight, and the phase routine that forms a player's morale, gold total, and strength.
- [Computer player](computer-player.md): how the player setup marks a computer player, the six words of its character, and the draws of the phases 33 to 48 that give its executor a turn.
- [Computer roads](computer-roads.md): the computer player's road search, its judgment of a node, its commit, and the flag search that starts it.
- [Computer flag roads](computer-flag-roads.md): the roads-and-flags task, the list of captured flags it works through, and its sweep for unconnected flags.
- [Computer executor](computer-executor.md): the executor's states, the siting of the castle, the rotation of the opponent tasks, the census and site-list pruning tasks, the threshold decay of the goal timers, the weight counter of a player's buildings, and the command sink.
- [Computer building review](computer-building-review.md): the computer player's building review task: its walk over the buildings and the take-downs of the ones with nothing left to work on.
- [Computer settings](computer-settings.md): the settings task of the computer player: the surge, the recruiting of knights, the castle's defenders, the military level and the occupation of the lines, and the distribution words it writes.
- [Computer build task](computer-build.md): the 25 needs of the build task, the entry that picks the largest, the can-build check, and the placement that follows.
- [Computer attack](computer-attack.md): the attack task of the computer player: the chance to attack, the goal and the target it takes, and the count of knights it sends.
- [The emergency program](emergency-program.md): the flags of the player block's byte `+0x163` that the player check sets when the castle runs out of planks or stones, what they change in the building pass, the digger, the toolmaker, and the mines, and the rules of the game's pass that run for computer players alone.
- [Computer survey](computer-survey.md): the counters of a computer player's survey, the ring searches that fill them, the goal lists, and the attack scorers.
- [Storehouse](storehouse.md): the storehouse handler's first turn and its requests, the keeper, a settler waiting in the storage, and the take-down loop of a castle or a storehouse.
- [Statistics and the winner](statistics.md): the players' shares of the land, the buildings, and the strength, their history, and the count of the goods made. It also covers how a game gets its winner.
- [Layouts](layouts.md): how a layout starts settlers and puts goods on flags, and the entry states the engine allows.
