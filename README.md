# Open Settlers

An open-source engine for Die Siedler (Blue Byte, 1993), built on Godot 4 with C#. It ships no game content: it reads the files of a Die Siedler install the player owns.

Status: the engine reads the data files of an install and generates the map of a seed. It runs a game on that map in the game view. The game has a castle, flags, roads, carriers, goods, and building sites. Builders and diggers work a site. The player builds gatherers, food chains, military buildings, mines, smelters, a toolmaker, a weaponsmith, a boat builder, and storehouses. Boatmen carry goods over water roads. Geologists sign mountains. A Settings list sets the distribution settings. Computer players build and fight, and a game has a winner. The player pauses, saves, and loads a game. The engine has five modes: the asset check, the asset browser, the map view, the game view, and seed info. [The roadmap](docs/roadmap.md) plans the milestones to the free-play release.

## Requirements

- [mise](https://mise.jdx.dev). It installs the pinned tools listed in `mise.toml`: the .NET 11 SDK, the Godot 4.7.2 .NET build, and, for rule recovery, a JDK, Gradle, Python, and Ghidra. Install mise on macOS or Linux with `curl https://mise.run | sh`, or on Windows with `winget install jdx.mise`.
- [git](https://git-scm.com) and a git clone of the repository. The unit tests list the files git would commit, so they fail without git or in a copy that is not a git checkout, such as an extracted source archive.
- Windows: the Microsoft Visual C++ Redistributable, which mise needs (`winget install Microsoft.VCRedist.2015+.x64`, or `.arm64` on ARM).
- Linux: the ICU library, which .NET loads (Debian and Ubuntu: the `libicu` package).
- A History Edition install (see below) for the original's art and rules, and for rule recovery from the game's program. Without one, run on the basic content set ("Without the game").

## Set up

```sh
mise install
```

Then, to use a History Edition install, create `mise.local.toml`, a gitignored file per checkout, with the path of your install (the basic content set needs no such file, see "Without the game"):

```toml
[env]
SIEDLER_DIR = "/path/to/thesettlers"
```

Run every command below from the repository root. `mise tasks` lists the tasks.

## Without the game: the basic content set

A contributor without a Die Siedler install builds, tests, and runs the engine on the basic content set. The set is the repository's own. `content/basic/` holds crude art, which `tools/basic-art.py` writes. `content/basic/rules/` holds the rules of the game and the walk steps as JSONC files. Every value in those files is a stand-in the project invented ([ADR 0018](docs/adr/0018-a-content-set-carries-its-own-rules-and-one-flag-picks-it.md)). These are not the original's rules. A game on the basic set plays the original's loops with its own numbers and looks. The loops are construction, wood, stone, food, mining and metal, military, and boats. A fidelity check against the original needs the install. The basic set is a content set in the content format, the versioned contract a modder's set meets: [The content format](docs/content-format.md).

With no install, no `SIEDLER_DIR`, and no `mise.local.toml`, run these from the repository root:

```sh
mise install                                   # the pinned tools
mise run test                                  # the unit tests, which need neither the install nor Ghidra
mise run check                                 # format check, the unit tests, and build
mise run map -- --content content/basic       # the map view; add --seed <seed> --size <1..8>
mise run game -- --content content/basic      # the game view; add --seed <16 digits> --size <1..8>
mise run seed-info -- --content content/basic --seed 1234567812345678
sh tools/play-run.sh zoom-pan --content content/basic --fps 10   # a play script on the map view
```

Every command that opens content names its folder with `--content <folder>`: `content/basic` for the basic set, the install's folder for the History Edition. The engine reads no environment variable for it. A relative folder resolves against the working directory, which Godot sets to the `--path` folder. A launch without `--content` exits with code 4. A folder that is no usable content exits with code 2 and a message that names the folder and the reason.

The play scripts of the basic set prove the game's loops. Each runs to its last step with no install and holds its `expect` lines. "Run a play script" lists the steps. `--repro` checks that two runs give the same files.

```sh
sh tools/play-run.sh basic-construction --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-production --game-view --content content/basic --seed 4455544685788642 --size 1 --fps 10
sh tools/play-run.sh basic-military-sites --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-mining-sites --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-geologist --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-geologist-limits --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-setting-presses --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-military-settings --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-military-build --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-large-castle-build --game-view --content content/basic --seed 1234567812345634 --size 1 --fps 10
sh tools/play-run.sh basic-war --layout layouts/war.jsonc --content content/basic --fps 10
sh tools/play-run.sh basic-game-won --layout layouts/game-won.jsonc --content content/basic --fps 10
sh tools/play-run.sh basic-game-lost --layout layouts/game-lost.jsonc --content content/basic --fps 10
sh tools/play-run.sh basic-game-alone --game-view --content content/basic --seed 1234567812345678 --size 1 --fps 10
sh tools/play-run.sh mining-chain-basic --game-view --content content/basic --seed 4455544685788647 --size 1 --fps 10
```

`mining-chain-basic` plays the mining and metal chain from a fresh game. Two geologists sign a mountain. An iron mine and a coal mine are built within reach of their signs and fed. An iron smelter smelts the ore. The toolmaker's hammer and pliers let a waiting weaponsmith's forge get its worker. The forge's sword and shield make a new knight.

`basic-charcoal-burner` builds the basic set's charcoal burner from its Charcoal burner button in a fresh game, with no install. A settler without a job takes up the converter worker's job there.
The castle's logs become coal that goes back to the castle. `charcoal-burner` plays the same work on `layouts/charcoal-burner.jsonc` and razes the burner to show it burning.

`basic-storehouse-game` plays a storehouse on `layouts/storehouse-game.jsonc`: a person builds it, sets its switches in its panel, and takes it down. Then that person takes the second party's castle (`sh tools/play-run.sh basic-storehouse-game --layout layouts/storehouse-game.jsonc --content content/basic --fps 10`). `play/storehouse-game.play` runs the same play on the History Edition.

`basic-game-won` and `basic-game-lost` play a game to its winner and show the text of the result. Player 0 wins the first, and a computer player wins the second. `basic-game-alone` shows that a game without an opponent tells no result.

`play/mining-chain.play` runs the chain on the History Edition, which needs the install. The castle's start stock there already holds coal, iron, iron ore, and weapons. The script asserts only what that stock cannot give. These are the mine's ore, the toolmaker's pliers, and the forge's sword on their flags. It also asserts more castle iron than the stock's ore makes, and the forge's sword in the castle before the castle makes its next knight.

`basic-construction` builds a sawmill, a woodcutter's hut, and a stonecutter's hut from a fresh game. The castle's materials build the first two sites. The woodcutter's logs go to the sawmill, and its planks build the third site. The three military scripts place a guard hut, a watchtower, and a large castle, and build a guard hut with a watchtower and then a large castle from the castle's stock. `play/military-sites.play`, `play/military-build.play`, and `play/military-large-castle.play` run the same steps on the History Edition. `basic-military-border` builds a guard hut at the border of the castle's territory, where a knight occupies it, and then places a woodcutter's hut on a node outside the start territory (`play/military-border.play` runs it on the History Edition). `basic-military-removal` then razes the guard hut: its knight walks home, the nodes only the guard hut held lose their owner, the woodcutter's hut on them is taken down, and a woodcutter's hut is refused there again (`play/military-removal.play` runs it on the History Edition). `basic-war` plays the whole war on `layouts/war.jsonc`. The castle sends gold to a guard hut at the border and the strong attackers setting is raised. Knights then attack a second party's guard hut, and the winner captures it (`play/war.play` runs it on the History Edition). `basic-computer-opponent` plays `layouts/computer-opponent.jsonc` on the basic set with no command for player 1. The computer player builds its economy, grows its territory, attacks the guard hut of player 0, and captures it. `play/computer-opponent.play` runs the same play on the History Edition, where the computer player attacks the castle before the hut. `basic-production` plays bread, meat, and fish, each in a game of its own. Bread comes from the farm's grain through the mill and the baker. Meat comes from the butcher and the pig farm. Fish comes from the fisher. Each chain starts from the start stock of a game of its own. The settler supply adds settlers without a job to the player's storages as a game runs. The bread chain needs more settlers without a job than the castle's five, and the supply adds them. The other game-view scripts in `play/` run with the install. Their `expect` values are the History Edition's.

These need the install: `mise run assets` and `mise run browser` (the asset check and the asset browser read the install), `mise run test:integration` (the `Install` and `Ghidra` test categories, which also need Ghidra), the commands above with `--content "$SIEDLER_DIR"` in place of `--content content/basic`, and the rule recovery in `docs/rules/`.

## Get the History Edition install

The reference install is The Settlers History Edition (Ubisoft). Ubisoft Connect installs it and runs only on Windows. On Windows, use the install folder that Ubisoft Connect made. On macOS or Linux:

1. Install The Settlers History Edition through Ubisoft Connect on a Windows computer or in a Windows virtual machine.
2. Copy the install folder unchanged to your computer. The install folder holds `Siedler1.exe` and the folders `loca/` and `snd/`. The engine finds these names in any letter case, so a copy whose names an archiver changed to lower or upper case also works.
3. Set `SIEDLER_DIR` to that folder in `mise.local.toml`.

The engine does not support an install of the DOS CD release.

## Run the asset check, the asset browser, and the map view

The asset check and the asset browser read only an install. Their tasks pass `SIEDLER_DIR` as `--content`; an unset `SIEDLER_DIR` gives an empty `--content`, which exits with code 4. The map view, the game view, and seed info take `--content <folder>` after the task's `--`. Each task builds the C# project first, because without the build Godot cannot load the C# scripts: the asset check prints `Cannot instantiate C# script` and does not exit, and the browser shows an empty window.

The asset check runs without a window:

```sh
mise run assets
```

It reads every asset of every kind and prints one line per file with its entry count and kinds. Each failure prints a line with the file, the entry, and the reason. The last line gives the totals. Exit codes:

- 0: every entry was read.
- 1: an entry cannot be read (a file that cannot be read or opened, or corrupt data), a listed file is missing, or the check crashed on an error it does not catch (`asset check crashed` goes to stderr).
- 2: no usable content ([The content format](docs/content-format.md)). The cases are a missing folder, a file, a folder that cannot be read, a folder that holds neither `Siedler1.exe` nor `content.json`, a folder that holds both, and a `content.json` the engine refuses.
- 3: two asset kinds share a name.
- 4: a bad argument, in every mode: no `--content`, a flag without its value (`--content` too), an unknown flag after `--`, a bad `--seed` or `--size`, two different mode flags, `--seed-info` without `--seed`, or `--seed` or `--size` with `--check` or the browser. The message names the problem, no window opens, and no folder is opened, so 4 wins over 2. The asset check and the asset browser also exit with code 4 on a content set in the content format, because they read only an install; the browser opens no window for it.

The asset browser opens a window:

```sh
mise run browser
```

It lists the asset kinds, the assets of the selected kind, and a preview of the selected asset. Its text and lists scale with the window. It shows a message instead when the folder is no usable content or two asset kinds share a name. It also shows a message when two preview views draw one preview type, and the message names the type and both views. It shows a notice when the selected kind lists no assets.

The map view opens a window with a seed field and a size picker above the terrain of the generated map:

```sh
mise run map -- --content <folder>
```

`--seed <seed>` and `--size <1..8>` open the view on that map (`-- --map --content content/basic --seed 1234567812345678 --size 2`): the seed field shows the seed, the size picker selects the size, and the next Apply keeps both. The seed takes the 16-digit form or four groups in one quoted argument (`--seed "1234 5678 1234 5678"`); unquoted groups are a bad seed. Without `--seed` the view opens on its default seed, without `--size` on size 1. The sizes run from 1 (32 x 32 tiles) to 8 (512 x 256), and each size doubles the one before.

`--content <folder>` chooses the content set for the map view, the game view, and seed info, including with `--play` (`-- --map --content content/basic`). The folder says what it is: a folder that holds `Siedler1.exe` is an install and draws the install's art, and a folder that holds `content.json` is a content set in the content format ([The content format](docs/content-format.md)). `content/basic/` is the repository's own set of that format. It is a `manifest.json` that maps draw terms to PNG files and anchors, plus the PNGs, which hold nothing derived from an install (`tools/basic-art.py` writes the set). The basic set draws these things:

- Flat terrain, road strips that lean with a height difference of up to 4 either way (a steeper strip draws nothing, as in the original), and crude shapes for the flag.
- The map objects of the codes 8 to 127. The farmer's fields are among them.
- The castle.
- The huts of the woodcutter, the stonecutter, the forester, and the fisher.
- The sawmill, the farm, the mill, the bakery, the pig farm, and the butcher's shop.
- The guard hut, the watchtower, and the large castle.
- The storehouse, the four mines, the two smelters, the toolmaker, the weaponsmith, the boat builder, and the charcoal burner.

- The building sites that have not started.
- The goods at flags.
- The four build markers of the build-site overlay.
- The flames over a burning building: one plain image per flame size and phase, at places of the project's own choosing:
  one set for a small building, one for a large building, and one for an early site.
- The road markers of road mode: the end, blocked, and way-back marks, and a slope mark for each height difference from -4 to 4.
- The border posts of the territory: a pole on land and a post in water.
- One figure per job and kind of activity for the settlers, and for a fight three stand-in figures of the knight: the one that began the fight, the other one, and the one that lost.

 A settler's heading, step, and frame all draw that one figure, and the player shows as a colored mark on it. It draws nothing for the water ripple and for shadows. The History Edition set's rules come from the install's `Siedler1.exe`. The basic set's rules come from `content/basic/rules/`, so the basic set needs no install ("Without the game"). The two sets play by different rules. One seed, layout, and command list give the same game under both only where the rules agree. A broken content set shows an error in the view that names `manifest.json` and the key, and draws no map. These break a set: a malformed manifest, a term with no image, a missing or undecodable PNG, a missing or non-integer anchor, a duplicate key, an absolute path or one that leaves the set, and missing or malformed flames. A missing `--content`, a missing value, a value that is another flag, an empty value, and a repeat are bad arguments and exit with code 4.

`--stock <0..40>` sets the start stock level of player 0's castle in the game view (`-- --game-view --content content/basic --stock 20`), as the bar of the original's free-game screen does. The level holds for every game the view starts, a game on a new seed or size included. Without it the game takes the level the seed draws. The level picks the goods the castle starts with ([Castle](docs/rules/castle.md#the-start-stock)): at level 0 it holds no planks and no stones. A value that is no integer from 0 to 40, a missing value, a repeat, and use without `--game-view` or with `--layout` are bad arguments and exit with code 4.

`--rate <0..40>` sets player 0's settler rate in the game view (`-- --game-view --content content/basic --rate 40`), as the free-game screen's bar of the original does, under the same rules and refusals as `--stock`. Without it the game takes the rate the seed draws. In a layout's game each player takes the rate its castle entry names, else the rate of the layout's seed. Every game of the game view runs the settler supply: from the castle's placement on, the player gains a settler without a job in one of the player's storages every (60 − rate) × 50 clock units. That is 375 passes at rate 0 and 125 at rate 40. Now and then the new settler is a knight ([New settlers](docs/rules/new-settlers.md)).

`--opponents <character>:<intelligence>:<stock>:<rate>` puts computer players into a seeded game of the game view (`-- --game-view --content content/basic --opponents 3:30:20:20,8:40:30:20`). It names one to three of them, separated by commas, and they take the players 1, 2, and 3 in turn. The character is 1 to 10 and sets how the computer player builds and fights. The intelligence, the start stock level, and the settler rate of a computer player are each 0 to 40. They hold for every game the view starts, a game on a new seed or size included. `--opponents seed` takes the computer players from the seed, as the original does. It gives one to three of them. Each has its character, intelligence, start stock level, and settler rate ([The opponents from the seed](docs/rules/map-start.md#the-opponents-from-the-seed)). Each game the view starts then has the computer players of its own seed, and the same seed always gives the same ones. Player 0's own level and rate stay those of `--stock` and `--rate`, or of the seed. Without the flag player 0 plays alone. Each computer player finds its castle site by the original's rule and places its castle ([The castle's siting](docs/rules/computer-executor.md#the-castles-siting)). Where it finds none, it builds nothing and the game goes on. These are bad arguments and exit with code 4:

- a value of another form or outside its range
- more than three computer players
- a missing value
- a repeat
- use without `--game-view` or with `--layout`.

[Controls](docs/controls.md) describes how to use the map view and the game view. On a folder that is no usable content, both views print the asset check's message and exit with its code 2. A missing or unreadable terrain graphic shows an error in the view. In the game view, unreadable settler sprites or step offsets (entry 2 of the install's graphics archive) show an error in the view, and no settler is drawn. On the basic set the step offsets come from `content/basic/rules/walk-steps.jsonc`, and a broken file shows an error in the view and draws no map. A broken rule file of the basic set (`world.jsonc`, `goods.jsonc`, `buildings.jsonc`, or `jobs.jsonc` in `content/basic/rules/`) shows an error in the view that ends in `<file>: <key>: <reason>` and draws no map. An unreadable `Siedler1.exe` shows an error in the view and draws no map: the map generation reads which objects are large from it. Give one mode flag only: with both `--check` and `--map`, the launch reports that they are different modes and exits with code 4.

The game view is the map view with a game on the shown map that starts at the original's normal speed. Its Speed button runs the game 2, 4, or 8 times as fast. The `P` key pauses and resumes it, and orders given in a pause apply when it resumes ([Pause](docs/controls.md#pause)). The `F5` key saves it ([Save and load](docs/controls.md#save-and-load)):

```sh
mise run game -- --content <folder> [--seed <seed>] [--size <1..8>] [--opponents <list|seed>]
mise run game -- --content <folder> --load <1..10>
```

The task builds the C# project first, so the game runs the current code.

It takes `--seed` and `--size` as the map view does, and it has the map view's exit codes. `--layout <file>` in place of `--seed` and `--size` starts it on a layout. "Layouts" under "Run a play script" describes layouts.

`--load <1..10>` in place of `--seed`, `--size`, and `--layout` goes on with a saved game. "Save slots" below describes it.

`--measure <1..600>` measures the speed of a late game in the game view, reports it on stdout, and quits. Without drawing it plays the game until the game holds at least 5,000 settlers, 500 buildings, and 900 flags. Then it shows each zoom level for the given seconds and places a building and a road. It needs `--saves <folder>` and saves the measured game over the first slot there. With `--load` it goes on with a saved game. It exits with code 0 where the game kept normal speed. It exits with code 1 in these cases:

- the game is not late
- the game did not keep normal speed
- saving or loading took 5 seconds or more
- a frame after a placing took more than 100 ms
- no building or no road could be placed
- the window could not draw every frame
- the window was closed before the end.

These are bad arguments and exit with code 4:

- a value that is no integer from 1 to 600
- a missing value
- a repeat
- a missing `--saves`
- use without the game view, with `--layout`, or under Movie Maker.

[The measurement of a late game](docs/agents/verification.md#the-measurement-of-a-late-game) holds the command and its result.

Seed info prints the digests and counts of the map of one seed and size. It is headless. On an install the map generation reads which objects are large from its `Siedler1.exe`. On a content set in the content format it reads only the set's rule files.

```sh
mise run seed-info -- --content <folder> --seed 1234567812345678 --size 3
```

`--seed` is required (the same forms as the map view takes); `--size <1..8>` defaults to 1. The report is the same bytes on every run, in this order:

- `Seed:` and `Size:`, as given.
- `Layer digests`: the FNV-1a 64-bit digest of each map layer in `MapLayer` order (Flags, Height, Terrain, Lake, Object, Resource), 16 hex digits. The Resource line says it shares the Lake layer's bytes, so the two digests match.
- `Terrain tiles`: `<type>: <count>` for each terrain type present, ascending, counting both triangles of each tile, so the counts sum to 2 × width × height.
- `Objects`: `<code>: <count>` for each object code present, ascending.
- `Deposits`: `<type>: <n> tiles, amount <total>` for each resource type present, ascending. The type 1 total equals the generator's `Resource1Total`.

Exit codes: 0 on a printed report, 4 for a bad argument or a missing `--seed`, 2 with `ERROR` and the problem on stderr and no map when the folder is no usable content or its rules cannot be read, 1 with `ERROR no map for this seed: ...` on stderr when the seed's map cannot be generated (no land mass covers a quarter of the map).

### Save slots

`--load <1..10>` goes on with the game of a save slot in the game view, alone or with `--game-view`. It needs the content set the game was saved on, or another one with the same rules. A copy in another folder loads. A set with one changed rule does not.

These are bad arguments and exit with code 4:

- a value that is no slot
- a missing value
- a repeat
- another mode
- use with a flag that sets up a game (`--seed`, `--size`, `--layout`, `--stock`, `--rate`, `--opponents`).

An empty slot and a save that cannot be used print `ERROR` and the reason and exit with code 7. The reason names the fault of the save:

- it is damaged
- it is cut short
- it has another format version
- it was made with a content set that has other rules.

The ten slots are the files `slot-01.save` to `slot-10.save` in the folder `saves`. That folder lies in the folder where Godot keeps the project's user data ([Godot's data paths](https://docs.godotengine.org/en/stable/tutorials/io/data_paths.html)):

- Windows: `%APPDATA%\Godot\app_userdata\Open Settlers\saves`
- macOS: `~/Library/Application Support/Godot/app_userdata/Open Settlers/saves`
- Linux: `~/.local/share/godot/app_userdata/Open Settlers/saves`

The first save creates the folder. `--saves <folder>` names another folder for the slots of the game view. In another mode it is a bad argument and exits with code 4. A relative path resolves against the working directory. A save holds the full state of the game ([ADR 0030](docs/adr/0030-a-save-holds-the-full-game-state.md)) and no file content of the install. You can copy a save's file and put it into another slot by its file name.

### Run a play script

A play run opens the map view or the game view, runs the steps of a play script in file order on simulated time, and quits after the last step. It runs under Godot's Movie Maker, which writes a PNG per frame and one WAV and forces a fixed time step. Create the output folder first: Movie Maker writes into it from the first frame, and the run deletes nothing there.

```sh
rm -rf play-out/zoom-pan && mkdir -p play-out/zoom-pan
mise exec -- <godot> --path . --write-movie play-out/zoom-pan/frame.png --fixed-fps 30 -- --map --content <folder> [--seed <seed>] [--size <n>] --play play/zoom-pan.play
```

Give `--game-view` in place of `--map` to run the script on the game view.

`sh tools/play-run.sh <stem> --content <folder> [--game-view] [--layout <file>] [--seed <s>] [--size <n>] [--opponents <list|seed>] [--load <slot>] [--saves <folder>] --fps <n> [--fresh] [--repro] [--timeout <s>]` (or `mise run play -- <stem> ...`) does the same from `play/<stem>.play`. It runs on the map view, on the game view with `--game-view`, or on a layout with `--layout`. `--layout` implies `--game-view` and takes no `--seed` or `--size`. `--load <slot>` with `--saves <folder>` runs on the save in that slot. `--content` passes the content folder on, resolved to its physical absolute path; a missing or empty value, a repeat, and a folder that does not exist exit 2. The wrapper clears `play-out/<stem>/` and builds `OpenSettlers.csproj`, where a failed build exits 3 and runs no Godot. A Godot run that has not ended after `--timeout` seconds, 1800 by default, is stopped, stores nothing, and exits 6. It stores the result under a hash of the run's inputs and reuses it while they are unchanged. The inputs include the content folder's path and the files of `content/`; after an edit to a content folder outside the repository's hashed folders, such as the install, pass `--fresh`. It logs each call to `play-out/runs.log`. `--repro` checks that a run does not depend on the window. It runs the script twice without the cache, the second time with `--minimized`. It exits 0 when both runs exit alike (0 or 1) and write the same files with the same bytes. It exits 5 when the runs differ and names the first difference. It also exits 5 when the minimized run never hid its window, and then it names no difference. `docs/agents/verification.md` describes it.

`--play <file>` needs `--map` or `--game-view`, Movie Maker (`--write-movie` with `--fixed-fps`), and a window that starts at 1280 x 720; without them, or without a file, it is a bad argument and exits with code 4. A missing value or an empty path counts as no file. The script path resolves against the working directory, which Godot sets to the `--path` folder. `play-out/<script name>/` holds the frames and every `shot` and `dump` of the run (a result `tools/play-run.sh` reuses holds no frames; `--fresh` runs again and writes them); the script name is the script's file name without its extension. Git ignores `play-out/`. Movie Maker records each frame at the size the project settings give it, not at the window's size; `--resolution` does not change it. This is a platform-layer finding (Godot 4.7.2, macOS, `PlayDriver`). `project.godot` sets `window/size/window_width_override.movie` and `window_height_override.movie` to 1280 x 720. The `movie` feature tag applies them under Movie Maker alone: they start the window and size the frames at 1280 x 720, and every other launch opens at Godot's default window size. A play run whose window starts at another size, such as on a display that clamps or scales the window, is refused with a problem that names the two settings. So frames and shots are 1280 x 720, and the view's fit does not depend on the display. Two runs of the same script, seed, and size on the same commit give equal dumps, shots, and frames. This holds whether the window stays visible or is covered or minimized. A play run draws every frame for that. When the window cannot draw, Godot 4.7.2 skips the frame's draw. Movie Maker still writes a frame from the last drawn image. This is a platform-layer finding. The run forces the draw itself (`PlayDriver`). Only macOS was checked. `play/zoom-pan.play` is an example that zooms and pans.

`--minimized` minimizes the window of a play run before its first frame and keeps its content size. It takes no value. Without `--play`, or repeated, it is a bad argument and exits with code 4. A minimized run whose window could draw on every frame prints `WARN play run: the window was never hidden` at its end.

A play script has one step per line. Blank lines and lines that start with `#` are skipped. A problem in the script (an unknown step, a bad argument, an unreadable file) or a failed `expect` prints one `ERROR` that names the script and the line and exits with code 1; a failed `expect` states the expectation and the actual value. After the last step the run exits with code 0. Steps:

- `wait <seconds>` lets that much simulated time pass.
- `press <key>` presses and releases a key. A key is named as Godot names it (`Left`, `Plus`, `Escape`, `A`); a chord names its modifiers first, joined with `+` (`Shift+Equal`).
- `hold <key> <seconds>` presses a key, lets the time pass as a `wait` does, and releases it. A held arrow key moves the view for as long as it stays down.
- `scroll <up|down> [count [x y]]` turns the mouse wheel by `count` notches (default 1) at the canvas point `x y` (default the middle of the canvas).
- `drag <x1> <y1> <x2> <y2>` drags with the left button between two canvas points.
- `pinch <factor>` and `swipe <dx> <dy>` send a touchpad pinch and a two-finger swipe at the middle of the canvas.
- `click-tile <column> <row>` clicks the map tile where it shows on the canvas at that moment, as a player's click on it does. Of the tile's wrapped copies on the canvas it takes the one nearest the canvas's middle. A tile outside the map, not on the canvas, under the seed bar, drawn on the same point as another tile, or under the click box of a flag on another tile (`tile <column>,<row> is under the flag at <column>,<row>`) fails the run; the view does not move. The open storage panel hides no tile from the click. Only its buttons take a click. So a tile under the rest of the panel's box is clicked as usual, and a tile under one of its buttons presses that button.
- `button <name>` clicks the shown game-view button whose label is exactly `name` (`Flag`, `Road`, `Woodcutter`, `Forester`, `Stonecutter`, `Sawmill`, `Fisher`, `Farm`, `Pig farm`, `Butcher`, `Mill`, `Baker`, `Guard hut`, `Watchtower`, `Large castle`, `Storehouse`, `Granite mine`, `Coal mine`, `Iron mine`, `Gold mine`, `Iron smelter`, `Gold smelter`, `Toolmaker`, `Weaponsmith`, `Boat builder`, `Remove`, `Geologist`, `Attack`, `Build help`, `Work areas`, `Settings`, and while the storage panel is open `Goods accept`, `Goods refuse`, `Goods empty out`, `Settlers accept`, `Settlers refuse`, `Settlers empty out`, `Close storage`), or the text of the button of a building type the content set adds. An on/off button flips. The step cannot click the Speed button, so a play run always runs at normal speed. The name is the rest of the line, one space between its words. A name not shown, and every name in the map view, fails the run and lists the shown names.
- `seed <text>` types the text into the seed field and submits it, as a player's Enter does. A changed seed opens its map, and in the game view starts a new game on it.
- `set-setting <name> <step>` sends the command that sets a distribution setting to a slider step from 0 to 50, as the Settings list's buttons do. The name is the setting's stable name, such as `coal-mine-food`. [Distribution](docs/rules/distribution.md) lists the names. An unknown name, a step out of range, and the map view fail the run. `expect setting:<name> <op> <value>` checks the setting's word. `expect flag-rank:<column>,<row> <op> <value>` checks the rank of the first request word of the flag at that node, and is 0 where no flag stands there. The game view's `dump` lists a `setting:<name>` line for each setting. `play/distribution-settings.play` is an example.
- `press-setting <name> <+|->` presses the "+" or "-" button of that setting's row in the Settings list, so the stand-in controls' own press queues the command. Two presses of one setting in one tick both count, in the order made. An unknown name, a direction other than `+` or `-`, a hidden list, and the map view fail the run. Press `Settings` first to show the list. `play/distribution-settings.play` is an example.
- `set-switch <x> <y> goods|settlers accept|refuse|empty-out` sends the command that sets a switch of the storage whose building stands on the node, as the buttons of the storage's panel do. [Storehouse](docs/rules/storehouse.md) states what each setting changes. A column or row that is not a whole number, a switch other than `goods` or `settlers`, a setting other than the three, and the map view fail the run. A node that holds no storage of the player is refused with no change, and the run goes on. `expect-event <alias> switch-set` checks the history of the building. `play/basic-storehouse-switches.play` is an example.
- `fast-forward <job> state <n> max <ticks>`, `fast-forward <job> carrying max <ticks>`, and `fast-forward until <condition> max <ticks>` run the game view's ticks without drawing. They stop when some settler of the job is in state `n` (decimal, or hex with `0x`) or carries a good. Every added converter's worker works in one state, which has no number of the original. A script names it: `fast-forward converter-worker state converts max <ticks>`. The job is any job name the name table holds, such as `builder` or `stonecutter`. Another name fails the script, and the message lists the names. A settler carries a good in these cases. A carrier or boatman on its road has a good in its hands. A settler on the free walk back to its hut has the good it took. A worker who makes a good in his building, such as the sawmiller, has the good at the door and on the step out of it. The keeper of a storage does too. The `until` form stops when its condition holds. Each then draws once. The condition is an `expect` on a game field (`fast-forward until logs >= 5 max 6000`, `fast-forward until flag-goods:27,5 = 2 max 6000`) or `count` followed by the arguments of `expect-count` (`fast-forward until count waits-at-flag = 2 max 1000`). A field both views have (`camera-x`, `camera-y`, `zoom`, `seed`, `size`) does not change with the ticks, and the step refuses it. Every `wait` draws every frame, so wait for a state many ticks away with `fast-forward until`. The game ticks no more until the next `shot` has been taken, so that shot shows the tick the step stopped at. After that shot the game runs on as normal. In a paused game the step runs its ticks, and the game stays paused after the shot: only `press P` ends a pause. `play/basic-pause.play` is an example. A click or a button press before that shot queues its command, which applies only once the game ticks again. The steps between two `wait` steps also run in one frame, before the game ticks. A later click does not see a command that has not applied. The commands of one tick apply in the order of the clicks that made them, and a repeated command applies again. The rules can refuse a command, so a click can be lost with no message. Examples are a road to a flag that does not stand yet, and a second road over the nodes of a first one. Take a `shot` after a `fast-forward`, and `wait` before a click that depends on an earlier click. A condition that already holds runs no tick. The bound after `max` is whole ticks or a span of game time. A span holds `:` and rounds up to the next whole tick: `max 0:00.16` is 2 ticks, `max 0:00.01` is 1, and `max 0:30` is 375. A bound beyond 2147483647 ticks fails the step and names it. `fast-forward until time >= 0:08.00 max 0:30` stops at tick 100. A run that does not reach the condition within its bound fails, naming the step and the game time and ticks it ran: `not reached after 0:00.40 (5 ticks)`. A `count` of a name that is no building type of the content set fails at once, runs no tick, and names the unknown name. The map view refuses the step.
- `reload` takes the full state of the running game and goes on in a game restored from it, as the load of a save does ([ADR 0030](docs/adr/0030-a-save-holds-the-full-game-state.md)). Everything in the game is as before. Its history starts at the restore: each thing that stands has one event, `restored` with the cause `restore`. The camera, the pressed tools, the open storage panel, and the pause stay. A road that is being drawn is dropped. The count of the setting presses of the running tick is dropped too. In a paused game the next press therefore starts from the setting's present step. It does not start from the step a waiting press sets. The step takes no argument. The map view fails the run. `play/basic-reload.play` is an example.
- `save <slot> <name>` saves the running game to the save slot, 1 to 10, and replaces the save in it. The name is the rest of the line, one space between its words. A save that fails and the map view fail the run. `press F5` saves as a player's key does. A play run without `--saves` keeps its slots in `play-out/<script name>/saves/`, never among the user's. `play/basic-save.play` is an example, and `play/basic-load.play` goes on with its saves.
- `shot <name>` writes the last drawn frame to `play-out/<script name>/<name>.png`. A step takes effect in the frame after it, so put a `wait` before the shot.
- `shot <name> <column> <row> [radius] [scale]` writes only the part of that frame around a map tile. The tile is placed where `click-tile` aims, and a tile `click-tile` cannot aim at fails the step with its message and writes no file, except a tile under another tile's flag, which the crop places as usual. The crop holds every tile within `radius` steps (default 1, 0 or more) and room above them for the tallest object sprite at the current zoom, so a tree or building on the tile shows whole. A crop reaching past the map canvas is clipped to it. `scale` (default 1, a whole number of 1 or more) enlarges the crop with nearest sampling; a crop over 16384 pixels on a side once enlarged fails the step. `play/cropped-shot.play` is an example.
- `dump <name>` writes `play-out/<script name>/<name>.txt`: one `field=value` line each for `camera-x` and `camera-y` (the camera's wrapped position in whole pixels), `zoom` (four decimals), `seed`, and `size`. In the game view `ticks` (the game's tick count) follows. Then comes `time`, the game time of those ticks, such as `time=1:20.00` at tick 1000. Then `logs`, `planks`, and `stones` follow, then `fish`, `pigs`, `meat`, `grain`, `flour`, and `bread`. Then come `knights`, `swords`, and `shields`. `knights` counts the knights of player 0 that wait in a storage. The other fields from `logs` to `shields` are the counts of the first storage of player 0. That is the castle while it stands, and a storehouse after the castle falls. They are 0 while player 0 has no storage. The game view's stock bar shows the sum of all storages instead. Then comes one `setting:<name>` line for each distribution setting and each military setting. Then come `morale`, `gold-total`, and `strength` of player 0, and `phases`, the count of phases in the game. Then comes one line for each computer player, such as `computer-1=character:3,intelligence:30,executor:0`. Then comes `winner`, the number of the player who won or `none` ([Statistics and the winner](docs/rules/statistics.md)). In a game without an opponent it is 0 from the start. Then comes `digest`, the game's `Game.Digest()` in 16 hex digits. Then one `flag-goods:<column>,<row>` line for each flag that holds goods (the count of goods on it), by row and then column.
- `list <name>` writes `play-out/<script name>/<name>.things.txt`: one line for each thing on the map, `<kind> <column>,<row> <field>=<raw> ... <name>`. The map view lists map objects (kind `object`, field `code`). The game view lists every thing of the running game. It lists the map objects off the nodes of flags and buildings as `object`. A `settler` has the fields `job`, `state`, `player`, `mode`, `target`, `next`, `heading`, `frame`, `timer`, and `stamp`. A settler who carries a good also has `carrying`, the good's name. That covers a carrier or boatman with a load and a settler who steps out with a good or lays it down. A `building` has `type`, `constructing`, `status`, `flag`, and `worker`. A `flag` has `slot`, and `goods`, the names of the goods on its places in the order of the places, where it holds any (by stable name). A settler, building, and flag also have `id`, the thing ID (`settler#12.3`: kind, slot, and how often the slot was filled, so no ID is handed out twice in a game). A settler waiting at or walking to a flag, and a building, have `flag-id`. A building with a worker has `worker-id`. Each road node is listed once as `road`, with `dirs`, the directions its roads leave in. Raw values are in the engine's form, a code in hex such as `code=0x0a`, and they always show. The name comes last. It shows only where the name table has evidence for it, as in `object 12,4 code=0x0a tree` and `object 13,4 code=0x31`. Lines come by kind, then row, then column. Two runs of the same script, seed, and size give equal files. A map with no objects gives an empty file. `<name>` follows the rule of `shot` and `dump` names.
- `expect <field> <op> <value>` checks one of those fields. `flag-goods:<column>,<row>` names any node and is 0 where no goods lie on a flag there. `stock:<good>` names a good by its stable name (`stock:iron`) and is the count of it in the first storage of player 0, in the game view only. A name that is no good of the content set fails the step. An `expect` on `ticks`, `time`, `logs`, `planks`, `stones`, `fish`, `pigs`, `meat`, `grain`, `flour`, `bread`, `knights`, `swords`, `shields`, or a `flag-goods` field in the map view fails. The operators are `<`, `<=`, `=`, `>=`, and `>`; `seed`, `winner`, and `digest` take only `=`. `time` compares the game time with a game time or with a tick written in digits alone. The comparison is exact in hundredths of a second. `expect time >= 1:20.00` holds from tick 1000, and `expect time <= 0:00.24` holds at tick 3. With `=` the game time names a moment, which must fall on a tick. Otherwise the step fails and names the game times of both neighboring ticks. `time` is no number, so `expect ticks >= 1:20.00` fails as not a number. A game time in a script is written `[h:]m:ss[.ff]`. Hours are one or more digits and `:` where given. Minutes are one or more digits, exactly two after hours, then `:`. Seconds are two digits. A fraction is one or two digits where given (`01:20` is `1:20.00`). These forms fail the step and name the value: minutes or seconds of 60 or more, an empty part, a fraction of three digits, and a sign. A game time beyond 1152921504606846975 ticks fails the same way. `winner` is the number of the player who won or `none`, and fails in the map view. In a game with an opponent, `fast-forward until winner = 0 max <ticks>` runs to a win of player 0. In a game without one, `winner` is 0 from the start, so that step runs no tick. `digest` is the game's digest as the dump writes it, 16 hex digits, and fails in the map view. `zoom` compares at four decimals.
- `expect-at <column> <row> <what>` checks that a thing at the node matches `what`. `what` is a kind (`object`, `settler`, `building`, `flag`, `road`), a name from the name table (`tree`, `carrier`), the stable name of a job, the stable name of a building type of the content set (`castle`, `charcoal-burner`), or one raw map object code (`object:0x0a`). A script is read before the content set is. So the game view checks a building type's name against the content set's catalog when it reaches the step. An unknown name fails the run there. A name several codes share, such as `tree`, matches any of them. A settler matches its job name and its state name (`carrier`, `waits-at-flag`). A failure states what the node holds. That is `the node holds nothing`, or the lines of its things. The node must lie inside the map. The run checks that against the map's size when it reaches the step.
- `expect-count <what> <op> <n>` counts the things that match `what` and compares the count with `n`. `n` is a whole number of zero or more, and the operators are those of `expect`. A failure states the actual count. Both checks fail in the map view for a kind it cannot list. Only the game view lists `settler`, `building`, `flag`, and `road`. Both checks also fail there for a name that is only a settler job, a settler state, or a building type. Examples are `carrier` and `castle`. The map view has no content set to check a building type's name against. It names such a text, and a misspelled one, as an `unknown name or building type`. So `expect-count settler = 0` and `expect-count carrier = 0` fail in the map view instead of passing for the wrong reason. `flag` and `building` are kinds before they are object names. The map view reaches the objects of those names only by raw code, such as `object:0x01`. These are problems in the script, and each names the line:
  - a column or row that is no whole number
  - a raw code that is malformed or over `0xff`
  - a bad count
  - a wrong number of arguments

Named things. These steps work in the game view and fail in the map view.

- `name <alias> <column> <row> <what>` saves the thing ID of the one thing at the node that matches `what` (the vocabulary and node rules of `expect-at`) under `alias`. It fails when no thing or several match, and lists what the node holds. Only a settler, building, or flag has an ID. An alias is letters, digits, `-`, and `_`, and is not a field of `expect`.
- `mark <label>` saves the game as it stands now under a label that is not a tick. A label of digits alone that fits in a 64-bit integer reads as a tick, and `mark` refuses it. A label that holds `:` reads as a game time, and `mark` refuses it too. After a `reload` every alias still names its thing. A step that reads a mark or a tick from before the `reload` fails, and its message says so. The game keeps its newest 500,000 events ([ADR 0011](docs/adr/0011-the-engine-records-what-changed-and-why.md)). A step that reads a mark or a tick from before them fails and names the tick the kept history starts at. A failing `expect-event` names that tick too, and it is the first line of a file that `events` writes.
- `expect <alias>.<field>[@<label>|@<tick>|@<game time>] <op> <value>` checks a field of the named thing now, at a mark, or at the end of a tick, with the operators of `expect`. A target that holds `:` is a game time (`f.x@1:20.00` is tick 1000). It must fall on a tick, so `@0:00.10` fails, naming `0:00.08 (tick 1)` and `0:00.16 (tick 2)`. The alias and the field split at the first dot, so `f.x@1:20.40` names field `x` at tick 1005. A tick target beyond 1152921504606846975 fails the step and names the value, as a game time beyond that span does. A failing step quotes the target as the script wrote it. Now, the fields are the thing's `list` fields, `x` and `y` included. At a mark or tick, the fields are those of the thing's state in its events: a settler's `job`, `state`, `player`, `mode`, `target`, `next`, `heading`, `frame`, `timer`, `stamp`, `x`, and `y`; a building's `type`, `constructing`, `x`, `y`, `flag`, `status`, `worker`, `stamp`, `fill`, and `progress`; a flag's `x`, `y`, `status`, `road0` to `road5`, and `good0` to `good7`. A building that holds a storage item (the castle, and a storehouse from its first turn on) also lists two kinds of fields, both now only. `stock:<good>` is the count of each good of the content set in its stock (`expect store.stock:plank = 3`). `waiting` is the count of settlers waiting in it. Values are decimal, `0x` hex, `true`, or `false`. The links `id`, `flag-id`, and `worker-id` take only `=` and show only now. They compare with a thing ID or with another alias. The text fields `carrying` (the good a settler carries) and `goods` (the goods on a flag, in the order of its places, joined by `,`) take only `=` and show only now (`expect rower.carrying = grain`). A check on any other field whose actual value is no number fails and names the value. An `expect <field>` line without a dot keeps its meaning.
- `expect-event <alias> <type> [cause <cause>]` passes when the thing has an event of that type, with that cause kind when given. A failure lists the thing's events. The types are those of `EventType.All` in `src/Application/History/EventType.cs`. The causes are `placed` and `razed` (a player's command), `layout`, and the rule areas `settlers`, `carriers`, `woodcutting`, `stonecutting`, `forestry`, `farming`, `fishing`, `geology`, `walk-home`, `goods`, and `removal`. The cause `restore` is that of the event `restored`, which a `reload` records.
- `expect-gone <alias>` passes only when no thing in the game has the alias's ID, which holds for a thing whose slot a new thing filled. Any other check on a gone thing (`expect` on a field, now, and `expect-event`) fails. It says `gone at <game time> (tick N), cause <cause>` from the thing's last event, such as `gone at 1:20.00 (tick 1000), cause razed flag#1.1`. `events` is an output step, not a check: it writes the history a gone thing keeps.
- `events <alias> <file>` writes `play-out/<script name>/<file>.events.txt`, one line for each event of the thing: `time=<game time> tick=<n> type=<type> cause=<cause> [other=<id>] <field>=<value> ...`. The game time is the tick's, written `m:ss.ss` below one hour and `h:mm:ss.ss` from one hour (a tick is 80 milliseconds: `time=1:20.00 tick=1000`). Two runs of the same script give equal files.

These are problems in the script, and each names the line: an unknown alias, mark, field, event type, or cause; an alias or mark given twice; a link value holding `@`. `play/named-woodcutter.play` names the woodcutter of `layouts/woodcutter.jsonc`, checks it now and at a mark, and checks an event.

#### Layouts

A layout (`layouts/*.jsonc`, [ADR 0009](docs/adr/0009-layouts-set-up-a-game-by-hand-drawn-map-and-commands.md)) is a JSONC file that sets up a game for the game view. The keys `size`, `seed`, `height`, `terrain`, and `objects` draw the map. The optional keys `terrainLower` and `lakes` refine it, where a `lakes` grid sets the lake flag by hand. The entries `castle`, `flags`, `roads`, `buildings`, `settlers`, and `goods` follow, and the game applies them in the file's order. A `buildings` entry is `{"type", "x", "y"}` and stands that building finished. The type is the stable name of a building type the content set can place, such as `woodcutter-hut` or `storehouse` ([Layouts](docs/rules/layouts.md#finished-buildings)). The `castle`, `flags`, `roads`, and `buildings` entries take `"player"` (0 to 3, 0 by default), and `castle` also takes a list of one castle per player ([Layouts](docs/rules/layouts.md#players); `layouts/two-players.jsonc`). The `castle` entry may name what the castle holds. Its `stock` names the goods, as in `{"scythe": 1}`. Its `settlers` names the settlers by job, as in `{"jobless": 1}`. Each replaces that part of the original's castle contents ([Layouts](docs/rules/layouts.md#the-castles-goods)). Its `stockLevel` and `rate` set its player's start stock level and settler rate. Each is a whole number from 0 to 40. A player whose entry names none takes the values that the layout's seed draws ([Layouts](docs/rules/layouts.md#the-castles-start-parameters); `layouts/start-parameters.jsonc`). The castle entry of player 1, 2, or 3 also takes `"computer": {"character": 1 to 11, "intelligence": 0 to 40}`. The key makes that player a computer player that builds, expands, and attacks through commands. See [Computer player](docs/rules/computer-player.md) and `layouts/computer-opponent.jsonc`. A game with a computer player runs 49 phases instead of 33.

`--layout <file>` starts the game view on a layout, either directly (`-- --game-view --content <folder> --layout <file>`, also with `--play`) or through the wrapper. An empty path is a bad argument and exits with code 4. The message is the single problem `--layout needs a value`. A file that does not load prints the file and the entry and exits with code 4. An entry the game refuses does the same. `layouts/woodcutter.jsonc` with `play/woodcutter-cut.play` shows a woodcutter at a tree he cuts. `layouts/carrier.jsonc` with `play/carrier-log.play` shows a carrier carrying a log toward the castle. Each runs in seconds with the `fast-forward` step. `layouts/head-on-pass.jsonc` with `play/head-on-pass.play` shows a carrier walking home along the first road once the second road is taken down. It waits 32 seconds, then fast-forwards to tick 1000, the game time 1:20.00. The head-on pass with a woodcutter is pinned by the golden scenario `head-on-pass-layout` and `HeadOnPassTests`, since a hut a layout stands has its worker inside from tick 0. Reuse a layout before writing one. `docs/agents/verification.md` has the format and `docs/rules/layouts.md` the settler and good entries.

```sh
sh tools/play-run.sh woodcutter-cut --content "$SIEDLER_DIR" --layout layouts/woodcutter.jsonc --fps 10
```

`play/military-settings.play` presses and sets the military settings of the Settings list on the History Edition set, from a fresh game (`sh tools/play-run.sh military-settings --content "$SIEDLER_DIR" --game-view --seed 1234567812345634 --size 1 --fps 10`; the basic set's counterpart is `play/basic-military-settings.play`): the program's start values, a press that moves a value by one, a press the kept minimum refuses, and the castle's defenders and the hinterland occupation, which change the knights that stand in the castle and the knights a guard hut asks for.

Every input step reaches the view's own handlers as a Godot input event at canvas coordinates, whose origin is the canvas's top-left corner below the seed bar; nothing calls the camera or the zoom. Keyboard steps act even when the seed field has focus at the start: the run releases its focus first.

A programming error in the browser does not close it. When the browser fails while it selects a kind or an asset, or while it draws a preview, it shows `<file or kind>: crashed: <Type>: <message>` in the preview pane and keeps the lists usable. A crash while the window opens shows that text in place of the window. Each crash also goes to stderr as `asset browser crashed`. A crash is a bug in the engine. A corrupt file is shown as a failure of that file, not as a crash.

No mode writes to the install.

To run Godot by hand, use `mise exec -- <godot>`, where `<godot>` is the name in the `GODOT` variable of `mise.toml` for your platform. Give the content folder with `--content <folder>` after the `--` that ends the Godot arguments. `mise run editor` opens the project in the Godot editor. The editor's Run button starts the project with no user arguments, so the launch exits with code 4: set the arguments in Project Settings, under Editor > Run > Main Run Args, for example `-- --map --content content/basic`.

## Layout

- `OpenSettlers.csproj`, `project.godot`: the Godot project.
- `mise.toml`: the pinned development tools and the tasks.
- `src/`: the engine code, in these folders:
  - `Domain/` holds the typed model and the random generator, in feature folders ([Feature folders](docs/agents/CODING_PATTERNS.md#feature-folders)).
  - `Application/` holds the game with its commands, roads, settlers, carriers, goods, and removal, in feature folders ([Feature folders](docs/agents/CODING_PATTERNS.md#feature-folders)). It also holds the job rules: woodcutting, stonecutting, forestry, sawmilling, fishing, farming, milling, baking, pig farming, butchering, boat building, mining, smelting, toolmaking, weaponsmithing, and the construction rules of `BuilderRules.cs`, `DiggerRules.cs`, and `ForesterRules.cs`.
  - `Adapters/Simulation/` holds the importers and exporters of the original's bytes, the seed, and the map generator. Domain, Application, and Adapters are three assemblies ([ADR 0013](docs/adr/0013-the-simulation-is-typed-and-the-original-s-bytes-stay-at-its-edge.md)).
  - `Generators/` holds the source generators that find the job modules ([ADR 0016](docs/adr/0016-jobs-are-types-and-each-layer-finds-its-job-modules.md)).
  - `Import/` holds the import ports, the interfaces through which the engine reads game data, and the terms they return ([ADR 0017](docs/adr/0017-install-data-enters-through-import-ports.md)): the rule tables, the walk steps, the assets, and the graphics source.
  - `Import.HistoryEdition/` is the source assembly for the install. It holds the file readers (`Formats/`), the asset kinds, the program tables importer, and the graphics reading and looks, and implements every port. Only this assembly reads the install. Its program tables importer builds the content catalog of the original's goods, building types, and jobs ([ADR 0020](docs/adr/0020-content-is-a-catalog-of-named-entries-and-the-original-s-codes-stay-at-its-edge.md)).
  - `Import.OpenSettlers/` is the source assembly for any folder in the content format, such as the basic content set (`content/basic/`). It implements the graphics source, the rule tables port (stand-in rules read from `content/basic/rules/`, with the basic set's own content catalog), and the walk steps port. The adapters take only the state names from the History Edition source.
  - `Assets/` holds the asset check and the asset browser state, which read assets through the assets port.
  - `Saves/` holds the file format of a save, its checks, and the save slots ([ADR 0030](docs/adr/0030-a-save-holds-the-full-game-state.md)).
  - `Launch/` holds the command-line arguments, the decision whether a map launch opens or exits, the load of a save, and the text of a crash.
  - `MapView/` holds the terrain, object, road, and settler drawing plans, the click handling, and the camera.
  - `Viewer/` holds the asset browser, the map view, the play driver, and the shaders. `MapViewControl.cs` also shows the game view.
- `.gdignore` files: the C# folders outside the Godot assembly carry one, so the Godot editor does not scan them. These are the libraries of `src/`, every test and helper project of `src/`, and `OpenSettlers.Tests/`. The editor writes a `.uid` file beside each script and shader it scans. Those files are committed with their source.
- `content/`: the content sets the repository ships (ADR 0015). `content/basic/` is the basic content set: a manifest, PNGs, and a `.gdignore`.
- `play/`: the checked-in play scripts ("Run a play script").
- `layouts/`: the checked-in layouts ("Layouts" under "Run a play script").
- `src/<Name>.Tests/`: the unit tests (MSTest) of the library `src/<Name>/`. It is the one assembly that sees the library's internals.
  - `src/Testing/` and `src/<Name>.Testing/` hold the shared and the per-library test helpers.
  - `OpenSettlers.Tests/` beside the Godot project holds the tests of the repository itself: the code-style build, the tools, the content set, the feature folders (`FeatureFoldersTests`), and the layout of the test projects (`TestPairTests`).
  - The projects also hold the `Install` and `Ghidra` test categories, which the unit commands filter out. The unit tests need neither Godot nor an install.
  - `src/Viewer/` has no test project (ADR 0019, INV-0012, INV-0013).
  - `docs/agents/verification.md` ("Where a new test goes") says where a new test goes.
- `docs/adr/`: decisions. `docs/invariants.md`: invariants. `CONTEXT.md`: domain terms.
- `docs/roadmap.md`: the milestone plan.
- `docs/controls.md`: the controls of the map view and the game view.
- `docs/rules/`: the rules recovered from the game's program, each with its address as evidence.
- `docs/install-data.md`: the data the engine reads from an install, its readers, and its typed results.
- `docs/agents/`: instructions for coding agents.
- `tools/play-run.sh`: the play-run wrapper ("Run a play script").
- `tools/basic-art.py`: writes the manifest and PNGs of `content/basic/`. A unit test runs it into a temporary folder and fails where the checked-in set holds a file it does not write the same.
- `tools/GhidraDump/`: Ghidra scripts that build a local Ghidra project and write a searchable dump of the game's program, and the emulator harness that runs the original's map-start code for reference values.
- `tools/WindowsCheck/`: the procedures that run the original in Windows: the check that confirms the emulator's values, and the probe `elapsed-probe.ps1` that tallies the clock units of the main loop's passes.

## Build and test

The full verification (`docs/agents/verification.md`) checks formatting, runs the unit tests, and builds the project:

```sh
mise run check
```

`mise run test` runs the unit tests alone, and `mise run format` formats the code. The unit tests need neither the install
nor Ghidra. `mise run test:integration` runs the integration tests, which need the install (`SIEDLER_DIR`) and Ghidra.
