# Ghidra dump

The Ghidra scripts in this folder build a local Ghidra project of `Siedler1.exe` and write a dump of it
for searching with `grep`:

- `CreateMissingFunctions.java` creates functions for code that Ghidra's analysis leaves outside any
  function: call targets without a function, and code reached only through jumps or jump tables. Some
  of these are pieces of another routine: a function with no callers whose only references are data
  references from inside another function is a case block or jump target of that function.
- `ApplyIndexNames.java` applies the names of the "By address" table in
  `docs/rules/program-index.md` to the project: function names at code addresses, labels at data
  addresses. A row whose role starts with "Data:" gets a label even in the code section, and a
  function at its address is removed together with its instructions up to the next function or index
  row.
- `DumpProgram.java` writes the dump.
- `StateFields.java` writes the table of game-state fields.

The dump has these files:

- `functions/<address>.c`: the decompiled code of each function.
- `functions.tsv`: per function the address, name, size, callers, callees, referenced strings, and data
  references. Callers are the code that calls or jumps to the entry. Data references are the other
  references to the entry, such as tables of routine addresses. A caller that is a bare address, not a
  function entry, is a call site in code that Ghidra assigns to no function. In the game code band such
  a site can lie far past the end of the function before it, so read the code around the site to find
  its routine.
- `strings.tsv`: per string its address, value, and the functions that reference it.
- `vtables.tsv`: per class whose vtable Ghidra recovers from RTTI, the vtable address, the class, and its
  slots in order.
- `state_fields.tsv`: per offset into the game state block, the operand sizes seen, the routines that
  read it, and the routines that write it. A routine appears as `Name@address` when the index names it.
  The script follows the state block pointer through straight-line code only, so it misses accesses
  that pass through other registers or across branches.

The dump and the Ghidra project hold decompiler output of the game's program. They stay in `re-local/`
of the main checkout, which git ignores ([INV-0001](../../docs/invariants.md#inv-0001)). Record findings in
`docs/rules/program-index.md` in our own words.

## Requirements

`mise install` installs these tools (`mise.toml`):

- Ghidra 12.2 or later, which REA 7 needs, so one install serves REA and the dump.
  `mise where github:NationalSecurityAgency/ghidra` prints its folder. The release ships no native
  decompiler for macOS on Apple silicon: `mise run ghidra:natives` builds it with Gradle. The build
  needs a C++ compiler (on macOS, the Xcode Command Line Tools: `xcode-select --install`).
- A JDK 25 and Gradle.
- Python, for `program_index.py`.

The import also needs the `Siedler1.exe` of the reference install (`docs/rules/AGENTS.md`, "Reference
build"), found through `SIEDLER_DIR`.

## Run

Run Ghidra headless directly. The REA tools and `rea analyze` stop after a fixed timeout that a full
analysis of `Siedler1.exe` can exceed. Ghidra headless has no timeout. The tasks run
`headless.py`, which calls Ghidra's `analyzeHeadless` on the project in `re-local/ghidra`. Each task
looks up `analyzeHeadless` (and `gradle` for `ghidra:natives`) before it creates or removes a folder, so on
a host without Ghidra a task stops with its message and leaves `re-local/` as it was.

Every git worktree of the repository shares the Ghidra project and the dump in `re-local/` of the main
checkout. The main checkout is the parent folder of git's common directory (`git rev-parse
--git-common-dir`). The tasks take the scripts and the program index from the tree they run in. Thus
`mise run ghidra:update` from a scope applies the index of that scope to the shared project. An import or
a full dump from any tree replaces the shared project or the shared dump. While a run has the project
open, Ghidra keeps the lock file `Siedler1.lock` next to `Siedler1.gpr` in `re-local/ghidra` and refuses
a second run on the project. `ghidra:import` and `ghidra:dump` stop with a message while that lock file
exists, before they create or remove a folder, so a second run leaves the running dump as it is. Ghidra
deletes the lock file when the run ends. A run that crashes can leave it behind: delete it by hand only
when no Ghidra has the project open. Outside a git repository, without git, or where git gives no single
absolute path that ends in `.git` (git before 2.31, a bare repository), the tasks use `re-local/` under the
current folder.

Build the project only when `re-local/ghidra` holds no project. The import replaces an existing project
and loses every change applied to it. The build takes about 7 minutes. It imports the program, runs
`CreateMissingFunctions.java`, and applies the index with `ApplyIndexNames.java`:

```sh
mise run ghidra:import
```

Update the project after the index changes. This runs both scripts again on the saved project, without
Ghidra's auto-analysis, and saves the project. Without `-noanalysis` Ghidra first re-analyses the whole
program before the scripts run:

```sh
mise run ghidra:update
```

Write the dump from the project, without changing it. Never edit the dump by hand, because this run
removes `re-local/dump` and writes it again. Run it only under the conditions in `docs/rules/AGENTS.md`,
"Program index":

```sh
mise run ghidra:dump
```

When only the tables must change, such as the names in `functions.tsv` and `strings.tsv`, write the
dump in index-only mode. It rewrites `functions.tsv`, `strings.tsv`, and `vtables.tsv`, does not
decompile, and leaves the files in `functions/` as they are, so their names can be stale:

```sh
mise run ghidra:dump index-only
```

`program_index.py` rebuilds the generated sections of the program index from its topic tables: the
"By address" table, which `ApplyIndexNames.java` reads, and the coverage line. It passes the dump folder
as its second argument, so the coverage line also counts the functions of the game code band in the dump.
It rewrites the index of the tree it runs in and reads the dump of the main checkout. When the dump folder
holds no `functions.tsv`, it stops with a message that names the folder and leaves the index as it was:

```sh
mise run index
```

Ghidra headless rejects a project path that is relative or that holds an element starting with a dot.
The project lies in the main checkout, so the tasks run from a worktree under a dot folder, such as a
superdev scopetree. A main checkout under a dot folder fails.

Run one analysis at a time on a machine. Two Ghidra analyses at once can overload the machine.

## Emulator harness

`EmulateMapStart.java` runs the original's map-start code in Ghidra's emulator and prints the values it
produces (ADR 0008). Tests quote these values and name the command. `emulate.py` finds `Siedler1.exe` in the
install (`--game <dir>` or `SIEDLER_DIR`), imports it into a temporary project without analysis, runs the
commands, and removes the project, so it needs no project in `re-local/` and commits no program bytes:

```sh
python3 -I tools/GhidraDump/emulate.py --game "$SIEDLER_DIR" rng:FFFF,FFFF,FFFF steps:6:1234,5678,9ABC \
  parse:1234567812345678 show:1234,5678,9ABC mask:1234,5678,9ABC
```

`--project <dir>` (before the commands) keeps the project in that folder: the first call imports, later calls run
against the import. The folder records the program's SHA-256, and a program with another SHA-256, or a folder with no
`Emu.gpr`, is imported again. The import replaces only `Emu.gpr`, `Emu.rep`, and `program.sha256`; other files in the
folder stay. The caller removes the folder.

Each output line starts with `EMU `. The header of `EmulateMapStart.java` lists the commands. Words are
hexadecimal, without spaces.

A call without `draw:` commands exits 0 only where every command ended. A call that mixes `draw:` with other commands
is refused, because `draw:` runs alone. After the command `N` returns, the script prints the line
`EMU command=N ended`. The count starts at 1. The script `emulate.py` checks these lines and leaves them out of its
output. A command ends without a line of its own where it prints none. A command does not end where it throws, where
Ghidra stops before it, where the import fails, or where Ghidra exits non-zero. A failed call prints nothing on stdout
and exits non-zero. It writes the first command that did not end to stderr, with its number and its text. It also
writes the tail of Ghidra's output there.

Each command runs under a bound: `--timeout <seconds>`, 600 by default, above 0 and at most Python's
`threading.TIMEOUT_MAX`, before or after `--game` and `--project`. The clock covers one step at a time and restarts at
each: Ghidra's start and the import, up to Ghidra's line `INFO  SCRIPT: `, then each command, up to its end line
(`EMU command=N ended`, or `EMU draw end` for a draw command). A step past the bound fails the call, whether or not
Ghidra prints meanwhile: `emulate.py` ends every process of the launch (on macOS and Linux the process group of
`analyzeHeadless`, `launch.sh`, and java; on Windows the process tree of `analyzeHeadless.bat`), prints nothing on
stdout, and exits non-zero. stderr names the import, or the first command that did not end with its number and its
text, then the bound and the tail of Ghidra's output. Ctrl-C, SIGTERM, and SIGHUP while Ghidra runs end the launch
the same way, and the temporary project folder goes in every case: once the call cleans up, it ignores all three
signals. A call started with SIGHUP ignored, as under `nohup`, keeps ignoring it. The slowest command of the
`Ghidra`-category tests and the checked-in recordings is the `draw:37-40,236-239,...` command of the scenario named
`goods`, the `# goods draw:...` line of `src/Import.HistoryEdition.Tests/settler-draws.txt`. One measurement, taken on
2026-11-20 with a call of its own for that command on an Apple M1, gave 377 s, about 370 s of it the command step. The
default stays above it. A host much slower than the M1 that records the slowest commands again
passes `--timeout` with a larger bound.

A kept project folder (`--project`) works after a bound. Ghidra prints `REPORT: Import succeeded` only after the
scripts, so a bound in the call that imports leaves no `program.sha256`, and the next call imports again. A killed
Ghidra leaves `Emu.lock` and `Emu.lock~` in the folder, and a later call opens the project over them.

The `gen` command runs `MapGen_Generate` up to the end of `MapGen_CountResource1` for a size value and a map
seed, for example `gen:3:1234,5678,9ABC` (the size value is decimal), and prints the generator words and the
layer digests of the canonical map form after each pass (`docs/rules/map-form.md`). A run takes from 15
seconds to a few minutes, the longer for the larger sizes. Every other command that starts from a map generates it
silently, once per size and seed in one Ghidra launch: the first run keeps the memory the generation wrote and the
registers it left, and later commands of the same launch, `draw:` batch commands among them, start from that state
instead of generating again. Each command restores a copy of that state. A launch is one `emulate.py` call, and its
commands are independent. A command prints the lines it prints in a launch of its own, whatever commands ran before it
(INV-0018). A command that fails ends a launch that runs no `draw:` batch, and the call fails, as above. A command of a
`draw:` batch that fails prints a failure line, and the batch runs on. The `gen` command always generates, because it
prints each pass. The commands `site`, `castle`, `stockrows`, `opponents`, and `peek` run the build-site evaluator, the
castle placement, the start stock table, the free-game opponent settings, and a byte dump: their forms are in the header
of `EmulateMapStart.java`, and the rules they check are in `docs/rules/build-sites.md` and `docs/rules/castle.md`. The
`flag` command runs the flag button (`0x442244`) on every tile and counts, per pair of node state and site, the tiles
that put a flag; `castle` with sites adds the same count after the castle stands. The `flagput` command places flags
with the button after a castle, and its optional last part is the slot limit of the flag table. The `flaglimit` command computes that limit
as the program's start does, runs the allocator at it, and lists the phase in which the flag pass serves each slot. The `road` command draws roads between the flags of `flagput` with the original's
cursor update, click step, and commit, and `roaddraw` runs the three strip routines that draw a road (`docs/rules/roads.md`). The `airoad` command builds the same
start as `road` (and, in an optional last part, stands finished buildings, such as a farm or a forester's hut whose avoidance the search reads) and runs the computer player's road search (`0x46e00b`) or its flag search (`0x46a599`) with player words it takes.
Its form is in the header of `EmulateMapStart.java`, and it prints the target list, each commit with the map and flag item
changes, and the player words after the search (`docs/rules/computer-roads.md`). The `roadtask` command starts the same world,
fills the captured list, the sweep's cursor, and the two waiting-settler words, and runs the roads-and-flags task (`0x469db4`)
once or more. It prints each road search, flag search, flag placement, and commit the task reaches and the state after each run
(`docs/rules/computer-flag-roads.md`). The `tables:x`
command prints the digest of the spiral table and the object codes of the large objects. The `supply` command runs the
settler supply of the original in a castle game at a settler rate and start stock level it takes, for example
`supply:1:1234,5678,9ABC:0:18,20:40:1200:25,0;26,0` (rate 40, no swords and shields in the castle). It prints a line for
each pass where a settler was made or the knights or the stock changed: `src/Adapters.Tests/Settlers/settler-supply.txt`
holds its games, each run in a launch of its own, and `docs/rules/new-settlers.md` the rules it checks.

### The scenario settings

A command may end in settings, each after a `#`: `capture:...#stores=...#slots=1`. A setting belongs to its command alone and
resets at the start of the next one (INV-0018), so a command prints the same lines alone and after a command of another verb.
The verbs that build their world through `startWorld` (`capture`, `supply`, `gold`, `remove`, `goods`, `worker`, `wood`,
`carrier`, `home`, `mission`, `attack`, `fight`, and the like) take `stores`, `slots`, `dummy`, and `castle`, and the mini-world verbs (`census`, `settings`,
`recruit`, `review`, `needs`, `distribute`, `warn`) take `stores`. An `@X,Y` entry of `stores` only `capture` applies, and `slots`, `dummy`, and `castle` only the
world verbs. A command whose verb drops a setting it carries ends with an error and prints no recording, as does a setting without `=`
and a `SWITCHES` field that is not three hexadecimal parts. A flag entry `X,Y,PLAYER` with a player other than 0 needs a node that
player owns, as the flag button of player 0 puts the flag there. Some verbs take no `stores`, `slots`, `dummy`, or `castle` setting
and end with an error where one is given. These are the verbs that build no game (`rng`, `parse`), the verbs `entry`,
`cycle`, `seeded`, and `stats`, and the verbs that build their world through `searchWorld` (`search`, `actions`, `choose`, `update`, `place`).

- `castle=STOCK/WAITING` sets the storage of player 0's castle after its placement. `STOCK` and `WAITING` take the forms of a `stores`
  entry below, and either may be empty. The value holds the two fields and the `/` between them: any other count ends in an error. `STOCK` entry 8 is the boats (good 9), so `castle=8=1/` holds one boat. `castle=/1=1` holds one
  waiting boatman (job 1). The line `EMU castle node=...` lists the castle's node, the 120 bytes of its storage item, and the waiting
  settlers.
- `slots=N` sets the slot limit of the storage table (the word `+0x264`, 100 by default). `slots=1` leaves room for the castle only, so
  a storehouse's handler finds the table full.
- `dummy=settler` takes the slot 0 of the settler table before the castle, as `MapGen_InitParams` (`0x421530`) does at a real game's start. So
  the castle's settlers have the slots from 1 on. A node's word of 0 names no settler, so without the setting the castle's keeper (slot 0) holds no node.
- `stores=ENTRY;ENTRY...` stands storages. An entry is `HEAD/STOCK/WAITING/SWITCHES` (the last three may be empty, and a fifth field
  ends in an error):
  - `HEAD` is `X,Y[,PLAYER]` for a new finished storehouse whose flag is at X,Y (the flag button of player 0 puts the flag where none
    stands; the building stands north-west of it), or `@X,Y` for the finished building at that node (a castle of a second party in
    `capture`), which takes a storage item with no keeper. In the mini world `HEAD` is `X,Y,PLAYER`, and only the player counts.
  - `STOCK` is `ENTRY=COUNT+ENTRY=COUNT...`, the word at 6 plus twice the entry of the item.
  - `WAITING` is `JOB=COUNT+JOB=COUNT...`: each settler enters the item through `Settler_EnterStorage` (`0x43cd06`, or `0x43cc5f` for
    job 21) and takes its turn in state 1, and the player's count of the job and a knight's weight in its strength follow.
  - `SWITCHES` is `FLAG42.FLAG44.ITEM1` in hexadecimal: bytes `+0x42` and `+0x44` of the flag and byte 1 of the item.

  The `supply` verb adds ` st=SLOT:SWORDS,SHIELDS,JOBLESS/...` to its lines under the setting: the words `+0x36`, `+0x38`, and `+0x40` of every item in use.
  The `warn` verb takes the setting too (the mini world's items).

  A new storehouse runs the first turn of its handler (`0x42ecc7`) and its keeper's start (`0x43cbac`), as a finished site does in a
  game. The line `EMU stores stood=...` lists the building, the item slot (`none` where the table was full), the 120 bytes of the item,
  the flag, the building's bytes, the keeper, the waiting settlers, and the player's strength. In the mini world the line is `EMU stores
  mini slot=26 item=...`: the item alone, from slot 26 on, with no settlers, flag, or keeper.

The lines of the removal family (`remove`, `construct`, `mine`, and the like) list the storage items of the slots 1 to 7 as `st1=` to `st7=` (the 120 bytes
of the item) where they changed, beside `st=` for the castle's item at slot 0, so the stock of a storehouse that the setting stood is recorded.

The setting `tr=X0,Y0,X1,Y1,VALUE;...` writes the terrain byte VALUE (the lower triangle in the low nibble, decimal) to every node of the rectangle.
It writes after the castle and before the flags and the roads, so that a scenario draws a lake and water roads. It applies to the verbs that build their
world with `startWorld`, such as `home`, `worker`, `airoad`, and `remove`. The setting `boatmen=coming` (the verbs `home`, `worker`, and `remove`)
marks both ends of every water road of ROADS as expecting its carrier. Then no flag asks for a boatman. A waiting boatman that the
setting `castle=` enters takes no place in the castle's list of waiting boatmen, so a scenario records him from a storehouse.

The setting `stats=on` runs the statistics routine `Stats_RecordHistory` (`0x425cb9`) at the end of each pass, as the main loop does. It applies to the verbs that run whole
passes of a game, such as `remove`, `mine`, and `seeded`, and adds a line `EMU stats` for each pass that recorded something. A command whose verb does not apply it ends with an error.
`src/Adapters.Tests/statistics-games.txt` holds its games.

The setting `down=PASS@X,Y;...` (the verbs `home` and `supply`) takes the building at the node X,Y down with `Building_Remove` (`0x4617fd`) before the pass PASS, after the settler was sent home where PASS is its `AT`.
The setting `switch=PASS@X,Y,A;...` (the verbs `home`, `worker`, `wood`, and `goods`) presses the storage panel's button A (195 to 200, as the click `u@x,y,A` of `remove`) on the storage whose building stands on the node X,Y before the pass PASS. Each press prints the line `EMU switch=PASS@X,Y,A item1=.. f42=.. f44=..`: byte 1 of the storage's item and the bytes `+0x42` and `+0x44` of its flag after the press, in hexadecimal. A command whose verb does not apply it ends with an error.
The verb `supply` takes a last part HUTS, `fx,fy,T[,o];...` after the stock part: finished buildings of the type T north-west of the flags fx,fy, which the flag button puts first (a flag the button refuses leaves the hut with no flag). The entry's fourth field o sets bit 4 of byte 5 of the building, Occupied, so a military building claims its land (`docs/rules/territory.md`). The click `x@X,Y[,1]` of the verb `remove` takes the building at the node down with `0x4617fd` and no click handler, as the capture of a castle does; with 1 bit 6 of byte 5, the worker inside, is set first, so the castle-only steps of the take-down run. The word `+0x16e` of the verb's castle names no settler.

The verb `worker` takes its SETs as the field after PUTS (`PASSES:WARM:LATE:LATEAT:PUTS:SETS`, ';' apart): `lw@PASS,JOB,VALUE` writes the list word of the job (the word at `+0x42 + 2 * JOB` of
the castle's storage item, decimal) before the pass PASS, and `0` makes a castle that holds no waiting settler of the job. The command stays independent of any launch (INV-0018).
`worker-nearer-storehouse-makes-with-hatchet` and `knight-nearer-storehouse-makes` in `src/Adapters.Tests/Storage/settler-searches.txt` use it.

The verb `worker` also lists `it<k>=` (the 120 bytes of the storage item in slot k from slot 1 on, a storehouse's, where they changed), lists
`cd=` (the word `+0x160` of the player's block, the countdown of the storage tail's request for a settler without a job, where it changed), and `home` lists the
list word of the settler's job in every storage as `w=` (the castle's, then the others', separated by commas).

The verb `goods` (and `worker`) with the building type 10 runs a storehouse from a finished site: its lines add `sh=` (the storehouse's
own item once allocated) and `sl=` (the table's words `+0x266` and `+0x264`).

`capture` takes the attackers `-` (none) and these options for a take-down of a castle or a storehouse (`docs/rules/storehouse.md`):
`down@PASS=X/Y` takes the building at the node X,Y down with `Building_Remove` before that pass, and `end` runs passes of the whole
simulation after the passes until the burning building's slot is free. With either, the command prints `start down` (the stock, the
settlers on the node as `slot:job.state`, `res1=` the total of resource 1 (`+0x4c`) before the take-down, and the owner's strength, castle bit, and job counts), `down` (`freed=` the settlers the loop
`0x461b22` to `0x461c3e` frees with the weight each takes off the strength, `escaped=` those that leave, `res1=` the total after the take-down), and `burned` (the passes to the end of the
burn and each settler's state). With the option `rng` the command also prints `down rng=` after the `down` line: the random generator's three words and the clock at the take-down, and `knights=`, each knight of the table (jobs 22 to 26) as `slot:player.job.timer.stamp.state` (timer and stamp as words, the state as a byte, all hex): the words a promotion draw of a knight waiting in a castle reads; with `end` the line `burned` also ends in `rng=`, the generator's words at the end of the burn. With the option `ground` it prints two lines after the `down` line: `down heights=` (the height of each node of the 17 by 17 nodes around the building, one base-32 digit a node, the rows from north to south separated by `/`) and `down objects=` (the object code, bits 0 to 6 of the node's byte 3, two hex digits a node, the same layout): the ground the settlers that leave the building walk on and search over. The building reported is the one the first `down@` names, else the capture's target. The verb points the
state's word `+0xdc` at `Building_Weights` (`0x41e615`), so a capture (`0x4305c8`) and a take-down (`0x4617fd`) move the weight counters `w=`.

### The lake scenario

The generated map of the size value 1 and the seed `1234,5678,9ABC` holds a lake inside the territory of a castle at 15,25, so a
scenario writes no terrain, lake mark, water mark, or height. The flags 19,26 and 19,1 lie on two shores. The land road `16,26,0501`
runs from the castle's flag to 19,26, and the water road `19,26,321212223` crosses the lake to 19,1. The verbs `carrier`, `goods`, and
`remove` draw it like any road, with the original's click step and commit. A water road gets its boatman from a waiting boatman
in a storage. Else a settler without a job and a boat in one storage make one (the setting `castle` or `stores`). In the verb `remove` the castle's flag is slot 1, 19,26 slot 2, and 19,1 slot 3. This
command records the road, the boatman, and his trip with a log laid on the far flag:

```sh
python3 -I tools/GhidraDump/emulate.py --game "$SIEDLER_DIR" \
  "remove:1:1234,5678,9ABC:0:15,25:19,26;19,1:16,26,0501;19,26,321212223::99999:1400::600,3,0,7,0#castle=8=1/"
```

To capture a building of this game, the click `q@x,y,L` of the verb `remove` takes the knights out of the building north-west of the flag
x,y. It stands a knight of player 1 of the level L (0 to 4) on that flag, as an attacker of the verb `capture` stands. The
verb `capture` takes no roads. So a capture that meets a water road and its boatman is recorded this way
(`src/Adapters.Tests/Transport/boatman-removals.txt`, `capture-carrying` and `capture-waiting`).

### The boat builder

A boat builder (type 3) that a command stands as a finished building holds its flag pointer at `+0xe`, so its handler ranks the flag's
request for planks. In this command the planks are laid on the castle's flag one after the other.
The worker's two boats go from the boat builder's flag to the castle:

```sh
python3 -I tools/GhidraDump/emulate.py --game "$SIEDLER_DIR" \
  "goods:1:1234,5678,9ABC:0:15,25:12,26:16,26,3333:12,26,3:4000:0::-1:600,0,8,1;1300,0,8,1"
```

The draw of the boat builder's node (`draw:...:site@11,25:goods:...`, [The draw verb](#the-draw-verb)) lists its growing boat.

### The mission verb

`mission:N:SEED:L:cx,cy:x,y,T;...` runs the placement of a mission enemy's buildings: a game with the castle of player 0 at `cx,cy`, the
setup of the mission 6 branch of `0x41eeeb` for player 1, and the start-of-mission placement `0x41f2d2` for each building (type 11, 21, or 22).
A line per building lists the knights, the item bytes, the owned-node counts, and the nodes that changed hands.
`src/Adapters.Tests/Military/mission-placements.txt` holds its game, and `docs/rules/military-buildings.md` the rules it checks.

### The hand-out of the construct verbs

`construct:`, `mine:`, `gold:`, and `capture:` run the phase routine `0x42965c`, which hands the storages' goods out. Without the setting `dummy=settler` the
castle's keeper has the settler slot 0, which a real game's dummy holds. The state byte of slot 0 therefore reads 0 for the call,
and he holds no node, so settlers leave a castle that he still builds. The click
`y@x,y,S` writes the settler slot S into the worker's word of the building on the node x,y. `src/Adapters.Tests/Storage/keeper-carry-out.txt` holds
the games, and `docs/rules/storehouse.md`, "The keeper", the rules they check.

### The gold and morale verbs

`gold:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS` is the `remove:` game with the phase routine running. Its lines also list the
words of the players' blocks that the gold of the military buildings, the knights' counts, and the morale step write. The click `z@V,0`
writes the state's share word, `k@X,V` sets the castle's stock of gold. `src/Adapters.Tests/Military/military-gold.txt` holds its games.
`morale:G,C,T,K,A,W,O1,O2,O3` runs the player routine `0x42b1ce` alone on hexadecimal words and prints the morale, the strength ratio,
and the gold total. `src/Domain.Tests/Military/morale-formula.txt` holds its runs. `docs/rules/military-gold.md` holds the rules they check.

### The computer player verbs

`phase:P:COUNT:S0,S1,S2:B0;B1;B2;B3` runs the routine of phases 33 to 48 that the phase table gives phase P (hexadecimal) on four player blocks written as
`FLAGS/THRESHOLD` (byte 2 and the word `+0x1ae`, hexadecimal), stopping at the executor's entry `0x46986d`. It prints the phase left, the player whose
executor entry was called, and the generator's words. `src/Application.Tests/Computer/computer-phases.txt` holds its games, and `docs/rules/computer-player.md`
the rules they check. `character:C` runs `0x420ba0` for the character C (1 to 11) and prints the six words it stores; `src/Import.HistoryEdition.Tests/Tables/computer-characters.txt`
holds its runs.

The executor's verbs (`docs/rules/computer-executor.md`) print one `EMU` line per run, and the recordings are in `src/Application.Tests/Computer/`:
`executor:STATE:COUNT:TURNS[:THRESHOLD]` runs the entry `0x46986d` for player 1 and prints state, count, and what ran per turn, and with a threshold (the word `+0x1b8`) also prints it as `thr=` (`computer-executor.txt`).
`cycle:N:S0,S1,S2:RNG:PASSES:PHASE:COMPUTERS[:FLAGS]` runs whole passes of a game with computer players on an empty world and prints the phase, the generator,
and each executor after each pass, with the flag table's count set to FLAGS where it is given (`computer-executor.txt`);
`seeded:N:S0,S1,S2:PLAYERS:PASSES:EVERY` starts a free game on the map of a seed with the original's own player setup, runs its whole passes, and prints each
castle a computer player places and the state after every EVERY passes (`src/Adapters.Tests/Computer/seeded-castles.txt`, whose header states PLAYERS); `census:BUILDINGS:SETTLERS:STORAGES:OWED` runs `0x474265` on items it writes
(`computer-census.txt`); `decay:ELAPSED:BLOCKS` runs `0x42a74a` and `0x42a7ac` on player blocks, a block's optional fifth part being the word `+0x1b8`, which the line lists as `b0=` to `b3=` (`computer-decay.txt`).
`prune:CLASSES:NODES:LISTS` runs `0x46bab8` on a 32 by 32 map and site lists it writes (`computer-prune.txt`).
`review:CURSOR:BUILDINGS:NODES:WORDS` runs the building review `0x46aaca` and records its take-downs (`computer-review.txt`). `storereview:CURSOR:BUILDINGS:NODES:WORDS:STORE` runs the same review over a storehouse with the flag search `0x45d3ea` and the pick `0x45d09b` recorded and skipped, and records the storage item's switches, the flag's bytes, and the player's word `+0x1b2` (`computer-review-storehouse.txt`; the header of `EmulateMapStart.java` states STORE).
`aiattack:RNG:WORDS:STOCK:LISTS:BUILDINGS:NODES:SETTLERS:COUNTED` runs the attack task `0x46c262` for player 1, with its counting, search, and launch calls recorded and skipped, each node address it forms recorded (`N`), and the map's first 8 bytes after the run (`m=`) and row shift (`s=`) printed (`computer-attack.txt`).
`stats:PASSES:WINNER:CHANGES` runs `Stats_RecordHistory` alone, once in each pass, on four player blocks that CHANGES writes before the passes it names. It lists the shares,
the winner, and the goods made of each pass that recorded something, and every ring after the last pass (`src/Application.Tests/statistics.txt`, [Statistics and the winner](../../docs/rules/statistics.md)).
`distribute:OWNED:FRONT:STOCK` runs `0x473795`, `settings:RNG:BLOCK:BUILDINGS:SETTLERS:STORAGES` runs `0x46cf43` with the recruiting call skipped,
and `recruit:COUNT:SETTLERS:STORAGES` runs `0x447770` (`computer-settings.txt`). The header of `EmulateMapStart.java`
gives each encoding.

The build task's verbs (`docs/rules/computer-build.md`) run on a made-up block of player 1: `needs:ADDRESS:WORDS` runs one need routine, or with the address `46d652` the can-build check, and prints the words
(`computer-needs.txt`, `computer-canbuild.txt`); `entry:SETS` runs the entry `0x469a7a` with the placement `0x46d832` and the survey recorded and skipped
(`computer-entry.txt`); `place:...` runs the placement on a made-up world with the game's calls recorded and skipped, printing each call with the road words
and byte 3, and the goal lists left (`computer-placement.txt`). The header of `EmulateMapStart.java` gives each encoding.

### The emergency program verbs

`warn`, `sitepass`, `toolmaker`, `granite`, `mineempty`, and `makesettlers` run the routines of the emergency program and the computer-only
rules of the game's pass (`docs/rules/emergency-program.md`) on player blocks written `BYTE2/FLAGS/OWED/SLOTS/TIMER/STOCK/SET/COUNT`,
every word in hexadecimal. The header of `EmulateMapStart.java` gives the arguments of each. `src/Application.Tests/Computer/emergency-program.txt` holds
their runs. `mineempty` also prints how the miner's stretch ended and the miner's 16 bytes (the take-down call is skipped). `disasm:ADDRESS:COUNT`
prints the instructions from an address (hexadecimal) without running game code, to place an address of a rule note.

### The draw verb

`draw:WINDOWS:CX,CY:VERB:ARGS...` runs the settler draw path of the original's main loop. That is `0x42f4f1`, then `0x44ffe7` for
each row of the view. It runs after the passes of a `carrier:`, `wood:`, `goods:`, `home:`, `remove:`, `construct:`, `fight:`, or `attack:` game. The first window must start at pass 1 so that the view's turns keep the game's timeline, and every pass of a window must
draw a settler. A knight in a blow state draws its opponent's record through `0x43f551`, which the line lists under the opponent's slot
(`docs/rules/military-fight.md`, "Drawing the fight"). `WINDOWS` is a list
of `FROM-TO` pass ranges, with pass numbers from 0. For each pass in `WINDOWS` it prints the settlers' bytes and what the original
blits for them. That is each settler's sprite entries, fill colour, and position, in drawing order
(`docs/rules/settlers.md`, "The draw path, emulated"). It runs `EmulateDraw.java`, a script that extends `EmulateMapStart.java`.
`emulate.py` passes the install folder to it.

`CX,CY/PLAYER` (`17,20/1`, `PLAYER` 0 to 3) sets the player bits of every occupied settler item (one with a node) to `PLAYER` before each view pass of a window, so the draw
path reads settlers of that player (the verbs' game has none but player 0); `src/Import.HistoryEdition.Tests/settler-draws-players.txt`
holds such runs. `site@X,Y` takes no player.

`waiting@CX,CY` (and `waiting@CX,CY/PLAYER`) also draws what the tile pass appends for the nodes a carrier or boatman waits off.
That is `0x44d77e` for each marked node of a row, then `0x44fff3` after the row's settlers. Each pass line gives the flag byte of each
such node as `w<slot>=` (`src/Import.HistoryEdition.Tests/boatman-draws.txt`). The plain form runs no tile pass, so it draws
no waiting settler.

Use `draw:` instead of a screenshot or a `play` run to check what a settler draws. It gives the original's exact sprites,
colours, and positions, and a test can compare them. It is the stronger check. It runs on the reference build of `Siedler1.exe`
only (the SHA-256 in `docs/rules/AGENTS.md`). It exits non-zero and prints nothing in these cases:
- The install or the program is missing.
- The program is another build.
- The run reaches no pass of a window.
- A pass of a window draws no settler.

```sh
python3 -I tools/GhidraDump/emulate.py --game "$SIEDLER_DIR" \
  "draw:95-110,230-275:17,20:goods:1:1234,5678,9ABC:0:18,20:16,20:19,21,343:16,20,2:276:0::-1:5,0,7"
```

Several `draw:` commands in one call run as a batch. A batch runs in one Ghidra launch, each command in a new script
instance, with `--project` or without. A batch on another build prints nothing and exits non-zero. Otherwise it prints the install line,
then each command's result in argument order: `EMU draw command=N ended` and its recording, or `EMU draw command=N failed`
and no lines, with `N` counting from 1. A command fails where its run does not end, and where the import fails or Ghidra
stops before it. A batch exits non-zero where any command fails. A single `draw:` command prints no `command=` line.

The settler draw turns the settlers in view every pass, so from the first window on a run differs from the verb it wraps. A recording keeps each
pass's output with the `EMU draw ` prefix removed, under a `# name command` line (`src/Import.HistoryEdition.Tests/settler-draws.txt`).

`site@X,Y` in place of `CX,CY` draws the building of the node `X,Y` alone in each pass of `WINDOWS` instead: the building draw `0x44e329`,
which reaches the draw of a building under construction (`0x44fa79`), or `0x44fee2` for the castle under construction. It turns no settler, so the run is the verb's. Each line lists the
building's bytes and the shadows, sprites (with the fraction a grown sprite shows), and goods the draw drew. On a finished boat builder
the good is its growing boat, listed with its place as `good<entry>/x,y`
(`src/Import.HistoryEdition.Tests/site-draws.txt`, `docs/rules/construction.md`).
