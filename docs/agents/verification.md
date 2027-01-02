# Verification

The full command:

```sh
mise run check
```

The full command restores the local tools, checks formatting, runs the unit tests, and builds the project.
CSharpier names each unformatted file, and `mise run format` fixes them. `mise.toml` holds the steps.

The focused command, the selector of `## Complete selector`, takes the changed paths for `{paths}` and runs the unit-test classes they can affect, through
`tools/focused-tests.py`. The header of the script states the selection rules. The selection follows only the names a
test file holds, so the full command, which runs every unit test, is the check before a merge.
`mise run test` runs every unit test with no selection, and `python3 -I tools/focused-tests.py --list <path>...` prints
the selection without a run. The command runs every selected test project, whatever an earlier one returned, and
exits with the first non-zero status. It finds test projects (`*.Tests`) and helper projects (`*.Testing`) at any
depth, and reads the files in their subfolders at any depth. The command refuses to run without a path: it prints a
usage line and exits 2.
`FocusedTestsTests` pins the selection, and compares the test classes the script knows (`--classes`) with the test
classes of the root test assembly (`OpenSettlers.Tests/`).

Every build enforces the code-style rules of `docs/agents/CODING.md` ("What the build enforces" and "Document").
A violation fails the full command at its test step. That step builds every test project and the projects each
references. The focused command fails at its build on the same violations where it selects a test.

A violation in a file under `src/Viewer` fails only the build step of the full command, which builds
`OpenSettlers.csproj`: only that project compiles the folder. The focused command does not report it.

A violation prints as
`<file>(<line>,<column>): error <rule ID>: <message>`. A play run with a violation exits 3 and prints the build output.
`docs/agents/toolchain.md` says how to fix a finding. The rules follow the .NET SDK version that `mise.toml` pins.

The full command runs the unit tests: the tests that need neither the install nor Ghidra. The focused command runs
a part of them. Both skip the tests
with the MSTest category `Install` (they read `SIEDLER_DIR`, through `TestProgram.OpenInstall` or
`TestProgram.Tables`). Both also skip the category `Ghidra` (they run `analyzeHeadless`). The filter is
`TestCategory!=Install&TestCategory!=Ghidra`. Neither command needs the install, Ghidra, or Godot. The remaining tests
build their fixtures in code and pass with `SIEDLER_DIR` unset and no Ghidra on the path. The tests that run a Python tool need `python3`, which
`mise install` provides. Where it is missing, they fail with that hint, except `HeadlessEntryTests`, which reports
inconclusive. Each spawns
its tool through `PythonTool`. `PythonTool` removes `SIEDLER_DIR`, every `GIT_*` variable, and any host `analyzeHeadless` from the child's environment.
It starts python3 with `-X utf8` and reads the child's output as UTF-8, so a non-ASCII line reads back unchanged on every host.
`-X utf8` turns UTF-8 Mode on for the whole tool: `open()` and text-mode subprocess pipes default to UTF-8 under test as well, which a shell run on a non-UTF-8 locale does not, so the suite does not observe a tool's locale-dependent decoding.
`RepositoryContentTests` runs `tools/basic-art.py` into a temporary folder and fails where
`content/basic/` holds a file the generator does not write the same. Its test `EachScriptAndShaderGodotScansKeepsItsUid` lists the tracked files with git and reports inconclusive without git or outside a git work tree. The unit run also needs `git`: its test `TheRepositoryHoldsNoFileOfAnInstallsFileTypes` judges the files git would commit, the tracked files and the untracked files no ignore rule covers, and fails where git is missing, the repository is no git checkout, or git exits non-zero. `HeadlessEntryTests` runs
`tools/GhidraDump/headless.py` in a temporary folder on a path that holds only stand-in `analyzeHeadless` and `gradle`
shell scripts, so a Ghidra or Gradle of the host never runs. Its worktree cases build a git repository with a linked
worktree and add a stand-in `git` that runs the host's git. It reports inconclusive without python3, and its stand-in
runs report inconclusive on Windows. The worktree cases also report inconclusive without git. `EmulatorBoundTests` runs
`tools/GhidraDump/emulate.py` against stand-in `analyzeHeadless` scripts that hang, each case under a wait of its own, so a
bound that regressed fails the case instead of blocking the run. The hang tests of `EmulatorBoundTests` and `DrawVerbTests` give each step meant
to end within the bound at least 3 s of slack. Such steps are Ghidra's start and a command that ends. A stalled host
fails such a step only past 3 s. In a hang test, the bound plus the emulator's wait of up to 10 s for the launch to end
stays under the case's own wait. The shell stand-ins of
`EmulatorBoundTests` report inconclusive on Windows, its
`analyzeHeadless.cmd` case reports inconclusive on every other host, and its SIGINT and SIGHUP cases report inconclusive where
the test host started with that signal ignored. `PlayRunWrapperTests` reports its wrapper signal cases for a signal inconclusive
when the test host started with that signal ignored, such as under `nohup`, because a non-interactive shell cannot trap
a signal that was ignored on entry.

The category names are the constants of `src/Testing/Needs.cs`. Put
`[TestCategory(Needs.Install)]` (and `Needs.Ghidra` where the test runs `analyzeHeadless`) on every test
that needs one, on the class where every test in it does. A test without the category fails or reports
inconclusive in either command without the install. `NeedsTests` pins the filters to `Needs`.

No static field or static property initializer and no static constructor of a test class may reach the install
(`TestProgram.Tables()`, `TestProgram.OpenInstall()`). Without the install the `Assert.Inconclusive` they throw then fires
during type initialization, and MSTest fails every test of the class with a `TypeInitializationException`. Build the
value inside the test instead, and call it only from the test. The `Generated()` method of `ObjectDrawsTests` does so. A lambda, local function, or method group that runs only when called later is allowed, such as
`new Lazy<Map>(() => Generated())`. An instance initializer or constructor is allowed: it runs when MSTest creates the
instance for a test, which then reports inconclusive.

`InstallInitializerTests` fails naming the file and line of every static initializer and static constructor that
reaches one of them. Its header comment lists the forms of reach the check catches and the ones it misses.

## Where a new test goes

A test lives in the test project of the lowest library that reaches, through its own references, every type the
test uses (ADR 0019). For a library `src/<Name>/`, that project is `src/<Name>.Tests/`. A test of what no library
holds goes in `OpenSettlers.Tests/`: the code-style build, the tools, the content set, the test category filters,
and the layout of the test projects. Every other test goes in a library's test project.

- **Helpers.** A helper that names no library type goes in `src/Testing/`. A helper that names a library's types
  goes in `src/<Name>.Testing/` beside that library. A helper project holds no tests.
- **References.** A test project references its library and the helper projects of that library and of every library
  it references. It references no other library, so a test that needs one belongs in a higher library's test
  project.
- **Internals.** A test sees the internals of its own library only. A type that another library or its tests use is
  public (INV-0012, INV-0013).
- **Namespace.** A test class has the namespace `OpenSettlers.Tests`, whichever project holds it, followed by its
  folder path in that project. [Coding patterns](CODING_PATTERNS.md#feature-folders) says which folder a test or a
  recording goes to.
- **A new library** gets its test project at once. `TestPairTests` fails on a library with no sibling `.Tests`
  project and on a project that reaches beyond its allowed references.

## Emulator recordings

An emulator recording is a checked-in text file of lines that commands of the emulator harness
(`tools/GhidraDump/emulate.py`, ADR 0008) printed. Each block of it, the lines one emulator command prints, has the
emulator command that prints it on a `# <name> <command>` line above it. The command is the one `emulate.py` takes,
for example `# site-1-1234 site:1:1234,5678,9ABC`. A recording may keep only what its tests check, and then its
preamble states the reduction that turns the command's output into the block's lines, so that a reader runs the
command again, reduces its output as stated, and compares it with the block. A reader skips every line that starts
with `#`. A recording whose preamble is made of `//` lines has readers that skip those lines too, and keep its `# ` header
lines. The readers in the test projects take the skip from `RecordingLines` (`src/Testing/`). The exceptions are
`RecordedDraws`, because INV-0012 keeps `src/Domain.Testing` off `src/Testing`, and the readers with another rule.
The classes of those readers are these, and the list is not exhaustive: `EmulatorFixture`, the readers that select a
block by its header (`SiteDrawTests`, `EmulatorLaunchTests`), the readers that select lines by a prefix
(`FlagPlacementTests` by the run, `BuildSiteTests` by `castle-flags ` on `flag-verdicts.txt`), the readers that also
skip blank lines (`MapGeneratorTests`, `GoldenTests`, `WindowsRunTests`), and the readers of the repository-level
`OpenSettlers.Tests`. `EmulatorFixture` reads a `# ` line as a scenario header when its second token
holds a colon before any space, so a preamble line never takes that form. `EmulatorRecordingHeaderTests` lists the
recordings that tests read through `EmulatorFixture.Load` and checks that each header names a verb of the command switch
of `tools/GhidraDump/EmulateMapStart.java` and that no scenario is empty. A recording read another way is not covered.

## Run one test class

Every test project has its own folder (`src/<Name>.Tests/`, and `OpenSettlers.Tests/` for the repository's own tests), and
a test class has the namespace `OpenSettlers.Tests` followed by its folder path. `--project <folder>` with
`--filter 'ClassName=<Namespace>.<Class>'` runs exactly one test class of one project:

```sh
mise exec -- dotnet test --project src/MapView.Tests --filter 'ClassName=OpenSettlers.Tests.PlayRuns.ShotCropTests'
```

Two projects can each hold a test class of one name, such as `LayoutSettlersTests`. Their full names are equal only
where their folder paths are equal. Run the filter once per project, with the namespace of the class in that project.
`mise run test:focused -- <path>...` takes changed paths, not a class name, and runs the test classes those paths can affect.
`FullyQualifiedName~<Class>` matches by substring: `FullyQualifiedName~GameTests` also selects `RoadSplitGameTests`.
Without the install, add the category clauses, which run the class's unit tests alone:

```sh
mise exec -- dotnet test --project src/MapView.Tests --filter 'ClassName=OpenSettlers.Tests.PlayRuns.ShotCropTests&TestCategory!=Install&TestCategory!=Ghidra'
```

The test host (MSTest on Microsoft.Testing.Platform) has no `--filter-class`: it exits 5 and lists the test project under
`Handshake failures:`. A filter that matches no test exits 8.

## Continuous integration

GitHub Actions runs the full command on every pull request into `main` and on every push to `main`
(`.github/workflows/ci.yml`). Its job `check` runs on `ubuntu-latest`, `macos-latest`, and `windows-latest`. Each
platform posts one result: `check (ubuntu-latest)`, `check (macos-latest)`, and `check (windows-latest)`. A failure on
one platform does not stop the others. A new commit on a pull request cancels the run of its earlier commit, and every
run for a push to `main` finishes.

The job runs `mise run check` unchanged, with no filter of its own. It installs only the .NET SDK and the Python that
`mise.toml` pins: `MISE_DISABLE_TOOLS` leaves out Java, Gradle, Godot, and Ghidra. It sets no `SIEDLER_DIR` and uses no
secret, so the categories `Install` and `Ghidra` stay filtered out. A step before the full command prints the path and
version of the Python that the tests reach.

The integration command and play runs stay local, because they need the install, Ghidra, or Godot. Run them on your
machine as `## Integration command` and `## Map view Definition-of-Done lines` describe.

On Windows, a test reports inconclusive where it runs a shell-script stand-in, sends a POSIX signal, checks a Unix file
or folder mode, or needs a case-sensitive folder. A test of the first three kinds checks the platform through
`OperatingSystem` before its `Assert.Inconclusive`. A test that needs a case-sensitive folder takes it from
`CaseSensitiveVolume`, which reports the test inconclusive where the temp folder is not case-sensitive. An inconclusive
test does not fail the result. `PlayRunWrapperTests` does not run on Windows: its
`[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]` reports each of its tests skipped there.

`docs/agents/code-management.md`, "Merge gate", says which results a merge needs.

## Integration command

`mise run test:integration` runs only the tests of the categories `Install` and `Ghidra`. It needs the reference
install (`SIEDLER_DIR`) and Ghidra (`analyzeHeadless` on the path, which `mise install` provides). A test whose need is
missing reports inconclusive. An install whose `Siedler1.exe` holds no rule tables counts as missing. `mise` sets
`SIEDLER_DIR` from `mise.local.toml`, also in a worktree below the checkout. To run the tests without the install,
remove the variable inside `mise`:

```sh
mise exec -- env -u SIEDLER_DIR dotnet test --solution OpenSettlers.slnx
```

On Windows, run this with PowerShell 7 (`pwsh`). If only Windows PowerShell 5.1 is installed, write `powershell` for `pwsh`.

```powershell
mise exec -- pwsh -NoProfile -Command 'Remove-Item Env:\SIEDLER_DIR -ErrorAction SilentlyContinue; dotnet test --solution OpenSettlers.slnx'
```

Neither the full command nor the focused one runs these tests. Run the integration command for a change to what they
test: the install readers, the rules and the map generator (compared with the original's program in the emulator or run
on the install's tables), the drawing and the layouts on the install, and the emulator tools in `tools/GhidraDump/`.

## Timing command

`mise exec -- dotnet test --solution OpenSettlers.slnx --filter 'TestCategory!=Install&TestCategory!=Ghidra' --ignore-exit-code 8 --output detailed`

It runs the unit tests of the full command. Microsoft.Testing.Platform prints one `passed <test> (<duration>)`
line per test, then the total duration in the run summary.

## Complete selector

The focused command selects every test a changed path can affect.

```sh
mise run test:focused -- {paths}
```

- `tools/focused-tests.py`

## Test runners

- `mise run check`
- `mise run test`
- `dotnet test`
- `mise exec -- dotnet test`
- `python -I tools/focused-tests.py`

## Prepare command

`mise run restore`

It restores CSharpier, the local dotnet tool the full command's format check runs. `dotnet test` restores the NuGet
packages itself.

## Test paths

- `**/*.Tests/`

## CI

- `check (ubuntu-latest)`
- `check (windows-latest)`

The macOS result is left out, because its job can end without a runner: see "Merge gate" in the code management
document. The automated workflow takes every backticked text in this section as a required check, so this section
puts nothing else in backticks.

## Verify skill

`.claude/skills/verify/SKILL.md`

## The measurement of a late game

`--measure <seconds>` measures whether a late game keeps normal speed, 12.5 ticks a second, while it is drawn. Run it
on a change that can slow a tick or a frame, and compare the report with the table below:

```sh
mise run game -- --content "$SIEDLER_DIR" --size 8 --seed 1234567812345634 --opponents 2:40:40:40,3:40:40:40,4:40:40:40 --saves <folder> --measure 60
```

It takes about 20 minutes on an Apple M1: some 4 minutes to bring the game to its late state, and a minute for each of the 15
zoom levels. To measure the same game again, go on with its save, which skips the first part. A smaller number of
seconds gives a shorter run:

```sh
mise run game -- --content "$SIEDLER_DIR" --load 1 --saves <folder> --measure 2
```

The run has these steps:

1. It places a castle for player 0 and plays the game without drawing until it is late: at least 5,000 settlers, 500
   buildings, and 900 flags at a whole thousand of ticks. The window shows a notice with the tick and the counts.
2. It saves the game over slot 1 of the `--saves` folder and loads it from there. Each run saves, so a run with `--load` also writes over slot 1. Keep a copy of a save that other runs start from.
3. It shows each zoom level for the given seconds of game time, over the castle of each player in turn. It counts the ticks
   the pacer drops (`TickPacer.Dropped`). It compares the ticks with a clock of its own, because Godot shortens the
   time it reports for a long frame.
4. At the widest zoom level it places a building and a road for player 0 and measures the frames after each. Build help is off, in this step and the others.

It fails with exit code 1 in these cases:

- A tick was dropped.
- The game is more than one tick behind the clock.
- Saving or loading took 5 seconds or more.
- A frame after a placing took more than 100 ms.
- The window could not draw every frame, or was closed before the end.

These notes apply to a run:

- Keep the window in view. While it is covered or minimized, Godot draws no frame. The game goes on at normal speed, but the
  report tells nothing of the drawing and fails. A frame without the focus is drawn and does not fail it.
- Close other programs that use the processor. Another program's load shows in the longest frame first.
- The command makes a debug build, whose C# code the compiler does not optimize. The report names the build. A person who starts the game with
  `mise run game` plays the same build.

The table shows the result of the command at the commit `da6d9ed5`. The machine was an Apple M1 (8 processors), with a load average of 1.9 at the start.
The window was 1152 x 648, and the build was a debug build. A commit
that changes a rule plays another game from the same seed, so its counts can differ:

| What | Result |
|---|---|
| Game | seed `1234567812345634`, size 8, from tick 238,000 |
| Settlers, buildings, flags | 6,960, 573, 900 |
| Drawn | 11,250 ticks in 900 s, none dropped, not behind the clock |
| A tick | 4.0 ms on average, 99 in 100 within 12.1 ms, longest 26.6 ms |
| A frame | 16.7 ms on average, 99 in 100 within 33.0 ms, longest 42.7 ms |
| Frames after placing a building, a road | longest 39.6 ms, 38.6 ms |
| Saving, loading | 0.80 s, 0.50 s |

With Build help on, the view judges every node it shows again on each redraw. A probe on the same machine measured this at the widest zoom level: a frame
takes 44 ms on average and 117 ms at the longest. The longest frame after placing a building is 74.0 ms, and after a road 67.0 ms.

## Map view Definition-of-Done lines

Verify a Definition-of-Done line about what a player sees in the map view with a play run, and judge
the result yourself. Do not ask the operator to play. Write a play script in `play/` that sets up the
situation and takes named screenshots and dumps, then run it under Movie Maker through the play-run
wrapper, from the repository root:

```sh
sh tools/play-run.sh <stem> --content <folder> [--game-view] [--layout <file>] [--seed <seed>] [--size <n>] [--opponents <list|seed>] [--load <slot>] [--saves <folder>] --fps <fps> [--fresh] [--repro] [--timeout <s>]
```

Without `--game-view` the wrapper runs the map view. `--game-view` runs the game view on `--seed` and `--size`.
`--layout <file>` runs the game view on a layout and implies `--game-view`. A layout holds its own seed and size.
The wrapper exits 2 on `--layout` with `--seed` or `--size`, on an empty value, and on a missing file.
`--opponents <list|seed>` names the computer players of a seeded game, or takes them from the seed (`README.md`). The wrapper passes the
value on unchecked. A bad value, or a value without `--game-view` or with a layout, ends the run with exit 4.
`--load <slot>` runs the game view on the save in a slot of the folder `--saves <folder>` names, and implies `--game-view`. A save comes
from an earlier run: `play/basic-save.play` saves into `play-out/basic-save/saves/`, and `play/basic-load.play` loads from there.
The wrapper exits 2 in these cases:

- `--load` without `--saves`
- `--load` with `--seed`, `--size`, `--layout`, or `--opponents`
- a `--saves` folder inside the run's own `play-out/<stem>/`, which the wrapper clears.

An empty slot and a refused save end the run with exit 7, and nothing is stored.
A run without `--saves` keeps its slots in `play-out/<stem>/saves/`. They are part of the stored result. Saves written to a `--saves` folder
are not, so pass `--fresh` where the run has to write them again.
`--content <folder>` names the content folder of the run: `content/basic` for the basic set, `"$SIEDLER_DIR"` for the
install. The wrapper reads no `SIEDLER_DIR` itself. It resolves the folder to its physical absolute path and passes that
path to Godot, so `content/basic`, `./content/basic`, `content/basic/`, the absolute path, and a symlink to the folder
share one result. A missing or empty `--content`, a repeat, and a folder that does not exist exit 2.
`mise run play -- <stem> ...` runs the same wrapper. The wrapper clears `play-out/<stem>/`, builds
`OpenSettlers.csproj`, and runs the Godot command `README.md`'s "Run a play script" gives, through
`mise exec`. Read the dumps and open the screenshots in `play-out/<stem>/`. Exit 0 is a finished run, 1 a
failed `expect` or a problem in the script.
A Godot run that has not ended after `--timeout` seconds, 1800 by default, is stopped with its child processes. The
call then prints that it was stopped, stores nothing, and exits 6. Bad `--timeout` values (empty, 0, not a whole
number) exit 2.

Every frame and shot of a play run is 1280 x 720. `project.godot` sets that window and frame size under Movie Maker
(`window/size/window_width_override.movie`, `window_height_override.movie`). A run whose window starts at another
size, such as on a display that clamps or scales the window, exits 4 and stores no result.

- The wrapper stores the result under a hash of the run's inputs in `play-out/.cache/<hash>/` and reuses
  it on the next call whose inputs hash the same: no Godot run, the stored dumps and screenshots copied
  back into `play-out/<stem>/` (no Movie Maker frames: the store leaves them out, and `--fresh` writes them again), the stored `WARN`/`ERROR` lines printed under a `reused` line that ends
  with the stored exit status, which the wrapper exits with. Only a run that exits 0 or 1 is stored. `--fresh` always runs and replaces the
  stored result.
- The hash covers every tracked or untracked, not ignored file under `src/`, `scenes/`, and `content/` (content and
  path). It also covers these inputs:

  - `project.godot`, `OpenSettlers.csproj`, `global.json`, and `Directory.Build.props`
  - the play script, the mode, and the frame rate
  - the layout's path and content
  - the seed, the size, and the opponents
  - the loaded slot, its folder, and its save's content
  - the content folder's resolved path
  - the Godot version.

  It leaves out `.godot/` and the files of a content folder outside `src/`, `scenes/`, and `content/`, such as the
  install. After a change to such a folder, run with `--fresh`.
- A failed build prints the build output, starts no Godot, stores nothing, and exits 3. Bad arguments
  exit 2 with a message and run, store, and log nothing.
- Each call appends one tab-separated line of 13 fields to `play-out/runs.log`. The fields are the UTC time, the
  input hash, `HEAD`, `clean` or `dirty` (an untracked file counts), the stem, `mode=<map|game-view>`,
  `layout=<file>` (empty without a layout), `seed=<s>`, `size=<n>`, `fps=<n>`, `content=<path>` (the content folder's resolved path), `exit=<status>`, and `run`,
  `reused`, `build` (a failed build), `timeout` (a run stopped by `--timeout`), or a `repro-` outcome (Repro mode below). A line proves a run at a tip when its `HEAD` equals the tip and it reads
  `clean`.
- Calls for one stem run one at a time. A second call waits on the lock directory `play-out/.lock-<stem>`, says so
  once on stderr, then hashes its inputs and reuses what the first stored. Other stems run in parallel.
- The lock holds its owner's pid. A call takes over the lock of a dead owner, and a lock with no pid older than
  5 seconds. A process of another user counts as live.
- The liveness check is `ps -p <pid> -o pid=`, which needs no locale. A pid reads as dead only when that `ps`
  exits 1 with no output and the same `ps` lists the call's own pid. A missing `ps`, a `ps` without `-p`, and
  any other result make a call wait.
- The takeover happens under the mutex `play-out/.lock-<stem>.takeover`, which holds its holder's pid. The mutex
  is stale when that pid reads as dead, or when it holds no pid and is older than 5 seconds. A stale mutex is
  cleared. A call waits on a mutex of a live holder. The wait message names the lock and the mutex.
- A call removes a lock only while its own pid is in the mutex. It first judges the lock dead a second time
  under the mutex and finds the pid it judged still in it. It never moves a lock off its path. The lock's own
  call removes it on exit only while it holds that call's pid.
- A stale mutex is cleared in place and never moved, by one reaper per holder. The directory
  `play-out/.lock-<stem>.takeover.reap.<holder>` holds the reaper's pid. `<holder>` is the pid in the mutex, or
  `nopid`. The reaper judges the mutex stale again with the same holder in it before it removes it.
- A reap directory is stale by the mutex's rule. The next call that judges a mutex of that holder removes it. A
  reap directory whose mutex is gone stays until removed by hand, and blocks nothing. A call removes a mutex
  that holds its own pid outside its critical section instead of waiting on it.
- Two gaps are left, and each needs a call that stalls or is killed.
  - A holder that stalls more than 5 seconds between creating the mutex and writing its pid reads as holding
    none. A reaper can then remove the mutex, and a third call can take the path. Two holders result, and one
    can remove a lock another took.
  - A reaper killed inside its step leaves its reap directory. Two calls that both judge it stale can remove it
    one after the other's new reaper has made it. Two reapers of one holder result, and the one that finishes
    second can remove a mutex a live holder took.
- Remove the lock, the mutex, and the reap directories by hand only when no run is live.
- An empty `--size` or `--seed` exits 2 with the usage message, as an empty `--fps` or `--layout` does.

When a line is about one place, take a cropped shot, `shot <name> <column> <row> [radius] [scale]`, rather
than the whole frame: it keeps the tiles within `radius` steps of the tile (default 1) and the room above them
for the tallest object sprite, enlarged by the whole factor `scale` (default 1). The tile is placed as
`click-tile` places it and fails with its messages, except the one for a tile under another tile's flag, which
the crop places as usual; a crop is clipped to the canvas, and one over 16384 pixels
on a side once enlarged fails the step. README.md's "Run a play script" lists every step. The named-thing steps (`name`, `mark`, `expect <alias>.<field>`, `expect-event`, `expect-gone`, `events`) check one thing's fields and events in the game view; `play/named-woodcutter.play` shows them on `layouts/woodcutter.jsonc`.

### Pinned digests after a change

CI runs no play script, so a pinned digest (`expect digest`) fails only where someone runs its script. After a change
to one of these paths, run every play script of that content set that pins a digest, fresh:

- The rules or the catalog of the set. The History Edition reads them from `src/Import.HistoryEdition/Tables/`. The
  basic set reads them through these paths:
  - `content/basic/rules/`
  - `src/Import.OpenSettlers/OpenSettlersRuleTables.cs`
  - `src/Import.OpenSettlers/RuleNode.cs`
  - `src/Import.OpenSettlers/StandIn*.cs`

  `src/Import.OpenSettlers/OpenSettlersWalkSteps.cs` only places a walking settler on screen. It moves no digest.
- The engine code that runs for the set: `src/Domain/`, `src/Application/`, and `src/Adapters/Simulation/`. A ported
  job counts too, because `GameDigest.MixWaiting` mixes the waiting list of each storage by job. A ported job whose catalog
  entry carries an original code keeps its numbered slot. A ported job whose entry carries none, as in the basic set,
  moves to a slot by name, and the digest changes.
- The code from a click or a button press to `Game.Enqueue`, in both sets. It decides the applied commands, and the
  digest covers them. These paths hold it, for example:
  - `src/Viewer/PlayDriver.cs`, which aims a play script's clicks
  - `src/MapView/Input/MapPicking.cs`, which aims a click and picks its node
  - the flag box `FlagGeometry` in `src/MapView/Drawing/ObjectDraws.cs`
  - `src/MapView/Input/ClickDecision.cs`, which chooses the command from the pressed buttons
  - `src/MapView/Panels/SettingPresses.cs`, which builds the commands of the setting buttons
  - `src/Viewer/MapViewControl.cs`, which enqueues the commands
- The layouts that the run lines load, `layouts/*.jsonc`. A change to a layout counts for every script that loads it.

Find the scripts by the content set that the run line in their header names. The file name does not tell the set:
`*-basic` scripts and scripts without a `basic-` prefix also run on the basic set. The first line lists the scripts of
the basic set, and the second line lists the rest:

```sh
grep -l -- '--content content/basic' play/*.play | xargs grep -l 'expect digest'
grep -L -- '--content content/basic' play/*.play | xargs grep -l 'expect digest'
```

Before you re-pin a digest, run the script fresh before the change and after it, with the same arguments. Compare the
two runs until you can name the part of the game state that moved and the change that moved it. Equal dumps and lists
do not justify a re-pin. `Game.Digest()` also covers this state, which no dump shows:

- the random generator and the settler supply;
- the waiting lists of the storages, the stock of goods outside the list of the dump, and the storages' switches;
- the request words of the flags and the applied commands.

To name the part, add a temporary probe to `GameDigest.Of` that writes each part. Apply the same probe in both trees,
and never commit it. If the change moves the part on purpose, re-pin the digest. Then state in the header of the script
which rule produces the value. Otherwise, fix the code.

### Repro mode

Two fresh play runs of one commit with the same arguments write the same frames, shots, and dumps. This holds
whether the Godot window stays visible or is covered or minimized while the run records. The play driver forces each
frame's draw for this. `PlayDriver`'s class summary states the rule.

Platform-layer finding, Godot 4.7.2 on macOS, the only host checked: when the window cannot draw, Godot skips the
frame's draw (`main/main.cpp:5081`). Movie Maker still writes a frame from the last drawn viewport texture
(`main/main.cpp:5151`). A `shot` reads that same texture. The driver forces its draw after the tree has deleted the
nodes queued with `QueueFree`, as Godot's own draw does. A forced draw before that shows replaced nodes beside the new
ones.

`--repro` checks the rule on a script:

```sh
sh tools/play-run.sh head-on-pass --content "$SIEDLER_DIR" --layout layouts/head-on-pass.jsonc --fps 10 --repro
```

- It holds the stem's lock across both runs and builds once. It runs Godot twice with the same arguments. The second
  run, the hidden run, adds the launch flag `--minimized`.
- It neither reads nor writes `play-out/.cache`, and `--fresh` beside it changes nothing. A repeated `--repro` exits 2.
- `play-out/<stem>/` holds the visible run's output afterwards. `play-out/.repro/<stem>/hidden/` holds the hidden
  run's output. A stem starts with no dot, so no stem's output or lock names that folder.
- A signal (INT, TERM, HUP) during the hidden run puts the visible run's output back in `play-out/<stem>/`. It then
  exits 130.
- It compares the exit statuses. It also compares every file of the two folders, in byte order of the file name:
  frames, `frame.wav`, shots, dumps, lists, and events.
- Exit 0 is a match. Exit 5 is no match. It names the first difference: the two exit statuses, a file one run lacks,
  or a file whose bytes differ.
- A hidden run whose window could draw on every frame prints the line `WARN play run: the window was never hidden`.
  When the hidden run prints that whole line, repro mode reports that the window was never hidden and exits 5. The
  runs compared nothing. On macOS, unlock the screen before a `--repro` run: Godot 4.7.2 reports a minimized window as
  drawable while the screen is locked.
- A failed build exits 3 and runs nothing. A run that exits with neither 0 nor 1 ends repro mode with that status and
  reports no comparison.
- It logs one line to `play-out/runs.log`. Its last field is `repro-match`, `repro-differ`, `repro-never-hidden`,
  `repro-build`, or `repro-run` (a run that exited with neither 0 nor 1).

### Layouts: reach a moment without clicks

Do not click a situation together in a play script. A layout (`layouts/*.jsonc`,
[ADR 0009](../adr/0009-layouts-set-up-a-game-by-hand-drawn-map-and-commands.md)) draws the map and sets the game up.
The `fast-forward` step then runs the game to the moment under test.
**Reuse a layout before writing one.** `layouts/` holds them, and a new play script on an existing layout costs a
script alone. Add a layout only where none of them holds the situation.

- `layouts/woodcutter.jsonc` and `play/woodcutter-cut.play`: a woodcutter in his hut beside trees,
  fast-forwarded to the cut (state `0x11`).
- `play/woodcutter-figures.play` on the same layout: crops of the woodcutter at his door, on the way out, at the cut, and on the way back with the log.
- `layouts/fisher.jsonc` and `play/fisher.play`: a fisher in his building beside a hand-drawn lake. The script fast-forwards to his
  walk out (state `0x10`) and to his cast (state `0x20`) and takes cropped shots of each. The lake holds a lake detail of 0, so he
  catches nothing.
- `play/fisher-catch.play` on the game view with seed `4455544685788642` and size 1: the castle's click places it at 15,5, a fisher's site
  at 18,5 joins it by a road, and the fisher fishes at the generated lake to the east. The script fast-forwards to his cast, to his first
  catch (he carries the fish), and to the fish on his flag, with a shot of each and one of him on the way back.
- `play/border-posts.play` on the game view with seed `4455544685788642` and size 1: the castle's click places it at 15,5, and the
  shots show its border posts, poles on land and posts in the lake to the east. It runs with the install and with
  `--content content/basic`; the script's header holds both run lines.
- `play/build-help.play` on the same layout checks the build markers of the castle's territory, on and off. It checks their
  change after a flag is placed.
- `play/build-help-start.play` runs on the game view of the default seed. It checks the castle sites before the castle stands.
- `play/road-markers.play` on the game view with seed `1234567812345678` and size 1, under either content set: cropped shots of the road
  markers at the castle's flag, after a step, after the step back, and none after the road is built.
- `play/woodcutter-log.play` on the same layout: crops of the woodcutter cutting, the woodcutter walking back with his log, and the road's carrier carrying that log toward the castle.
- `layouts/busy-road.jsonc` and `play/busy-road.play`: a carrier on a road of six steps from the castle's flag, and five logs on the
  far flag. Three or more goods for one road make the road busy, so the castle sends a second carrier. The script fast-forwards to
  the second carrier (`count carrier = 2`) and shoots it on its way. It runs with the install and with `--content content/basic`.
- `layouts/butcher.jsonc` and `play/butcher.play`: a finished butcher's shop with its butcher inside, a road to the castle, and two pigs on the castle's flag,
  fast-forwarded to the castle's second meat beyond its start stock (`meat >= 27` from a start of 25).
- `layouts/mill.jsonc` and `play/mill.play`: a finished mill with its miller inside, a road to the castle, and two grains on the castle's flag,
  fast-forwarded to the castle's first flour.
- `layouts/baker.jsonc` and `play/baker.play`: a finished bakery with its baker inside, a road to the castle, and two flours on the castle's flag,
  fast-forwarded to the castle's first bread.
- `layouts/pig-farm.jsonc` and `play/pig-farm.play`: a finished pig farm with its pig farmer inside, a road to the castle, and two grains on
  the castle's flag, fast-forwarded to the pig on the step out and then to the castle's first pig.
- `play/military-sites.play`, `play/military-build.play`, and `play/military-large-castle.play` on the game view with the install: the guard hut, the
  watchtower, and the large castle placed as sites and built from the castle's stock, each with a pinned digest. The sites use seed
  `1234567812345678`, the builds seed `1234567812345634`. The run line is in each script's header.
- `layouts/storehouse-game.jsonc` with `play/storehouse-game.play` (the install) and `play/basic-storehouse-game.play` (`--content content/basic`, no install):
  a storehouse built, its switches set in its panel, and its stock and waiting settlers checked. Then the storehouse is taken down and the second
  party's castle is taken. Each script ends on a pinned digest.
  `play/basic-storehouse-refuses-settlers.play` (`--content content/basic`, no install) shows a storehouse whose settlers switch refuses still
  giving the carrier a road asks for.
- `layouts/storehouse-goods.jsonc` with four scripts, all with `--content content/basic` and no install:
  - `play/storehouse-goods.play`: goods go to and come from the nearest storage.
  - `play/storehouse-takedown.play`: the Remove button razes a storehouse and refuses the castle.
  - `play/storehouse-slot-goods.play`: a good in an outstanding slot, in these cases:
    - its storehouse is razed
    - the castle's goods switch refuses
    - the site it is bound for is razed.
  - `play/storehouse-keeper-outside.play`: a storehouse is razed while its keeper stands on the flag with a good. The good goes with his job, and the
    site it was bound for stays a site.
- `layouts/four-castles.jsonc` with `play/basic-four-keepers.play` (`--content content/basic`, no install): four players on mirrored ground. Each
  castle's keeper waits at the door with a log while eight goods lie on his flag, and lays it once a carrier has taken one.
- `layouts/land-roads.jsonc` with `play/land-roads-basic.play` (`--content content/basic`, no install): a water road and a longer land road join two
  flags. A carrier takes the land road and turns back to the castle once that road is taken down. The road gets its carrier once
  it is built again. Then the settlers beside a flag with a water road alone walk on past it to a flag with a land road.
- `layouts/boatman.jsonc` with `play/boatman-basic.play` (`--content content/basic`, no install): two water roads. The layout stands a boatman on
  one and the other asks the castle for its own. Each carries a log from its far flag to the castle.
- `layouts/boatman-removal.jsonc` with `play/boatman-removal.play` (`--content content/basic`, no install): a water road over a lake and one along
  a strip of water. The remove click and the flag button refuse what the original refuses. A flag on a shore node
  splits a water road. The boatman of the road that is taken down rows ashore and walks to the castle.
- `play/basic-knight-road-gone.play` on `layouts/military-border.jsonc` with `--content content/basic` and no install: the road of a
  knight on his way to a guard hut is taken down. The hut counts him no longer, and once the road is drawn again it asks for a knight
  and gets one. The run line is in the script's header.
- `layouts/boatman-drawn.jsonc` with `play/boatman-drawn.play`, with the install or `--content content/basic`: the boatmen of two players walk
  to their water roads, wait in their boats, row empty, and row with a good. The shots show how each set draws them.
- `play/basic-keeper-waits.play` on the game view with `--content content/basic` and no install, seed `1234567812345634`, size 1: the castle hands out nothing
  while it rises, because the road's carrier waits in it and a hand-out goes only over roads that hold a carrier. Its keeper stays inside while a geologist leaves, and waits at the door while a settler stands on the flag's node.
- `play/basic-storehouse.play`, `play/basic-storehouse-split.play`, `play/basic-storehouse-switches.play` (with a pinned digest), and
  `play/basic-storage-panel.play` on the game view with `--content content/basic` and no install, seed `1234567812345634`, size 1. They cover a storehouse built
  from a fresh game, the new settlers over two storages, the switch commands, and the storage panel.
- `play/basic-pause.play` on the game view with `--content content/basic` and no install, seed `1234567812345634`, size 1: the game is paused, and a shot and a
  `fast-forward` leave it paused. Two switches, ten presses of one setting, and a flag given in the pause all apply after it. The script checks
  one switch, and `castle.events.txt` shows both.
- `layouts/many-flags.jsonc` with `play/basic-flag-limit.play` (`--content content/basic`, no install): four castles and their players' flags fill the
  first 285 slots of the flag table. A flag placed by a click takes the next slot. A hut at a flag of a late slot is built with the castle's planks.
- `play/basic-one-step-roads.play` on the game view with `--content content/basic` and no install, seed `1366635253361177`, size 1: a carrier works a road of
  one step between two flags, and one of the flags is taken down under him. In a second game two flags with such a road lose their land with a guard hut.
- `layouts/computer-opponent.jsonc` with `play/basic-reload.play` (`--content content/basic`, no install) and `play/reload.play` (the install): the `reload`
  step takes the state of the running game during an attack and goes on in a game restored from it. Each script ends on the digest that the run without a
  `reload` ends on. The basic script also reloads a paused game with an open storage panel.
- `layouts/computer-opponent.jsonc` with `play/basic-save.play` (`--content content/basic`, no install) and `play/save.play` (the install): the
  game is saved during an attack, with the `save` step and with `F5`, and ends on the digest of a run without a save. `play/basic-load.play` and
  `play/load.play` then go on with `--load` in a new process and end on the same digest. The basic scripts also save in a pause, fill all ten slots, and
  refuse a new seed.
- `play/save-size-8.play` and then `play/load-size-8.play` on the game view, with the install or `--content content/basic`: a game of three computer players on
  the largest map is saved and goes on in a new process. Both write the same `end.things.txt` and the same digest. The run lines are in each script's header.
- `play/basic-goods-empty-out.play` on the game view with `--content content/basic`, seed `1234567812345634`, size 1: a castle with no road empties its
  goods out. The flag fills up, the keeper waits at the door, and the stock stays once both outstanding slots are taken.
- `layouts/castle-falls.jsonc` with `play/castle-falls.play` (the install): a castle falls and its owner plays on with a storehouse.
- `play/basic-computer-storehouse.play` on `layouts/computer-storehouse.jsonc` with `--content content/basic`: the computer opponent builds a storehouse.
- `play/geologist.play` on the game view with the install, seed `1234567812345634`, with a pinned digest. It builds a road to a flag on the mountain,
  presses the Geologist button, and shows the signs of type 1 that the geologist puts around the flag.
  `play/basic-geologist.play` does the same on `--content content/basic` with no install.
- `play/geologist-limits.play` with the install and `play/basic-geologist-limits.play` with `--content content/basic` show the limits of the geologist's work.
  A click on a road node sends nobody, and a flag takes the node over a sign.
  `play/basic-geologist-limits.play` also places a mine site whose door flag stands on a former sign node.
  The run line is in each script's header.
- `play/military-settings.play` on the game view with the install (seed `1234567812345634`, size 1): the military settings of the Settings list, pressed and set, and the castle's defenders and the hinterland occupation changed. The basic set's counterpart is `play/basic-military-settings.play`, listed below.
- `layouts/war.jsonc` with `play/war.play` (the install) and `play/basic-war.play` (`--content content/basic`, no install): the whole war. The castle sends gold to a border guard hut, the attackers setting is raised, knights attack a second party's guard hut, the fight is won, and the hut is captured, each script ending on a pinned digest. The territory is no play field; the captured hut's owner is the check. The run line is in each script's header.
- `layouts/game-won.jsonc` with `play/basic-game-won.play` and `layouts/game-lost.jsonc` with `play/basic-game-lost.play` (`--content content/basic`, no install):
  one side holds the land and all knights. It wins once the buildings it builds in the game bring the weights of all buildings to 50. The scripts read `winner` and
  show the text of the result. `play/basic-game-alone.play` on the game view shows that a game without an opponent tells none.
- `layouts/two-players.jsonc` with `play/two-players.play` (the install) and `play/basic-two-players.play` (`--content content/basic`, no install):
  two players with the same economy on mirrored ground, player 1's castle 16 rows south of player 0's. Both castles draw, each
  woodcutter and sawmill has its worker, and each sawmill saws logs of its own woodcutter into planks for its own castle. The run line is in each
  script's header.
- `layouts/start-parameters.jsonc` with `play/basic-start-parameters.play` (`--content content/basic`, no install): three players with their own
  start stock levels and settler rates. Each castle holds the goods of its own level, or the exact goods it names. The settlers of all players by
  tick 800 are those their own rates give.
- `layouts/military.jsonc` with `play/military-layout.play` (the install) and `play/basic-military-layout.play`
  (`--content content/basic`, no install): the three military types standing finished from a layout, a finished large castle
  taken down with the Remove button, and a large castle site and a watchtower site built to their ends from a castle stock of 20 planks and 20 stones.
- `play/basic-construction.play`, `play/basic-production.play`, `play/basic-military-sites.play`, `play/basic-mining-sites.play`, `play/basic-geologist.play`, `play/basic-geologist-limits.play`, `play/basic-setting-presses.play`, `play/basic-military-settings.play`, `play/basic-military-build.play`, and `play/basic-large-castle-build.play` on the game view with `--content content/basic` and no install.
  The construction loop uses seed `1234567812345634`. The castle's materials build the sawmill and the woodcutter's hut. The woodcutter's logs reach
  the sawmill, and its planks build a stonecutter's hut. The production chains use seed `4455544685788642` and one game each for bread, meat, and fish. In the bread game, farm, mill, and baker give
  bread from the farm's grain. The chain needs more settlers without a job than the castle's five. The settler supply adds them. Butcher and pig
  farm give meat, and a fisher gives fish, each in a fresh game started by `seed`. The run lines are in each script's header. The other
  game-view scripts run with the install: their `expect` values are the History Edition's.
- `layouts/charcoal-burner.jsonc` with `play/charcoal-burner.play`, and `play/basic-charcoal-burner.play` on the game view (seed `1234567812345634`,
  size 1), both with `--content content/basic` and no install. They play the basic set's charcoal burner, the building type only that set
  adds. The layout stands these things:
  - a finished burner;
  - a settler without a job of the castle's, who takes the converter worker's job;
  - a road to the castle;
  - two logs on the castle's flag.

  The script expects the burner by its stable name and shoots it standing and at work. It expects the converter worker's `converts` event
  and the castle's first coal. It then razes the burner to shoot it burning. The game-view script presses the Charcoal burner button and
  builds the site. It runs on to the same event and coal. A script names the building type by its stable name, as in
  `expect-at <x> <y> charcoal-burner`. The game view checks that name against the content set's catalog when the step runs.
  `CheckedInLayoutsTests` loads this layout under the basic set only.
- `play/boat-builder.play` on the game view (seed `1234567812345634`, size 1) and `play/boat-builder-layout.play` on
  `layouts/boat-builder.jsonc`, each with the install or `--content content/basic`: a boat builder placed with its button and refused on a
  flag's node, its site, and its house and waiting worker. From the layout, a finished one with its worker is taken down to
  show it burning. The run lines are in each script's header.
- `play/boat-builder-boat.play` on `layouts/boat-builder-boat.jsonc`, with the install or `--content content/basic`: a boat builder makes a
  boat of each of two planks. It shoots the growing boat and the boat on the flag, and checks the castle's stock and panel. The run lines are
  in the script's header.
- `play/boat-builder-takedown.play` on the same layout, with the install or `--content content/basic`: with no plank left in the castle the
  flag's rank is 0. A take-down removes a working boat builder's growing boat and lets the worker out. A castle that empties
  its goods out lays its boat on its flag. The run lines are in the script's header.
- `play/computer-boat-builder.play` on `layouts/computer-boat-builder.jsonc`, with the install or `--content content/basic`: the computer
  opponent places a boat builder, and a boat reaches its castle. The run lines are in the script's header.
- `play/computer-water-road.play` on `layouts/computer-water-road.jsonc`, with the install or `--content content/basic`: the computer
  opponent lays a water road over a lake, and its boatman carries a log across. The run lines are in the script's header.
- `play/seeded-opponents.play` on the game view with `--opponents 3:40:40:40`, seed `8765432187654321`, and size 1, with the install or
  `--content content/basic`: a computer player sites its own castle with no layout. A person builds a guard hut near it, and the computer player
  attacks the hut and captures it. A new seed starts a new game with the same computer player. The run lines are in the script's header.
- `play/derived-opponents.play` on the game view with `--opponents seed`, seed `1234567812345678`, and size 1, with the install or
  `--content content/basic`: the seed gives three computer players. A new seed starts a new game with the one computer player that it gives.
  The dumps list the computer players. The run lines are in the script's header.
- `play/waterways.play` (the install) and `play/waterways-basic.play` (`--content content/basic`, no install) on
  `layouts/waterways.jsonc`: the whole boat chain through the game view's controls. The computer player's boatman carries
  a log. A person builds a boat builder, raises its planks in the Settings list, and draws a water road with the Road
  button. A boatman carries grain over the lake, and a carrier takes it into the mill. A water road with no road on land
  stays without a boatman. A flag splits the first water road. A half is taken down under its boatman, who walks into
  the castle.
- `play/map-size-8.play` on the game view with seed `1234567812345634` and size 8, on the basic set or with the install: a castle in the last
  row of the 512 x 256 map, a woodcutter's hut, and the road between them over the map's edge. It pins no digest.
- `play/mining-site-history.play` on the game view with the install, seed `4455544685788642`: a coal mine site on the mountain, drawn with the original's scaffold object 185.
- `play/mining-chain-basic.play` on the game view with `--content content/basic`, seed `4455544685788647`, size 1, and no install.
  `play/mining-chain.play` runs the same seed with the install. Both play the milestone's chain from a fresh game.
  - Geologists sign the mountain north of the castle.
  - An iron mine is built within reach of the iron signs, the first 32 entries of the spiral around it, and fed. Each script checks an iron sign
    in that reach. The basic script also builds a coal mine, whose territory two guard huts widen.
  - An iron smelter smelts, and the toolmaker makes the tools that the player's weights choose.
  - A weaponsmith's forge gets its worker. On the basic set, whose start stock holds 12 swords and 12 shields, the castle first makes 11 knights of the stock, and the forge's sword and shield make the 12th.
  - The History Edition's start stock holds 30 iron ore and 197 swords and shields. Its script asserts only what that stock cannot give.
    These are the ore, the pliers, and the sword on their buildings' flags, and castle iron above what the 30 ores make.
    It also asserts one more sword than shields in the castle once the forge's sword arrives, before the knight rule takes one of each.
  - Each script pins its digest. The run line is in each script's header. Run each twice with `--fresh` to see the digest hold.
- `play/burning.play` on `layouts/woodcutter.jsonc` and `play/basic-burning.play` on the same layout with `--content content/basic`: the
  woodcutter's hut is razed with the Remove button, shots show it with its flames twice, then nothing once the burn frees its node.
  The first shows the original's flames, the second the basic set's.
- `play/food-chain.play` on the game view with seed `4455544685788642` and size 1: the fisher, the butcher, and the baker are built one after
  the other and joined by roads from the castle, and the script runs to 8 breads in the castle (it starts with 4), with fish and meat
  beyond their start stock too. The three buildings are the ones the castle's 5 first jobless settlers staff. The settler supply adds
  more as the game runs. The play shows the stock's pigs and flour moving to the butcher and the baker. The roads and the next site are placed after a `shot`, since
  the game's ticks run only after the first `shot` that follows a `fast-forward`.
- `play/castle-growing.play` on the game view with seed `4455544685788642` and size 1, and `play/castle-growing-basic.play` on the
  basic set with seed `1234567812345634` and size 1: each script places the castle with a click. It fast-forwards to ticks 20, 30, 31, 32, and 45, while
  the castle grows, and to tick 200, after it stands. A cropped shot of the castle follows each. The shots of ticks 30 to 32 show the castle grow each pass.
- `play/work-areas.play` on the game view with seed `1234567812345678` and size 1: the castle's click places it at 24,19. A
  stonecutter's site goes to 28,18, near the heaps at 26,17 and 24,15. The script shoots the work-area tint around the site with
  Work areas on and off. It checks that the digest is the same before and after the press. It checks that a new seed turns the
  button off.
- `play/reach-markers.play` on the game view with seed `1234567812345678` and size 1: the castle's click places it at 24,13.
  With Work areas on and the Stonecutter button pressed, the shots show green discs near the heaps at 24,15 and 26,17. They show
  red rings around 24,9. Both kinds lie over Build help's markers. None shows once the button is released.
- `layouts/carrier.jsonc` and `play/carrier-log.play`: a carrier on a road with logs on its far flag,
  fast-forwarded to the carrier carrying a log.
- `layouts/head-on-pass.jsonc` and `play/head-on-pass.play`: two roads with their carriers. The script takes the
  second road down, so its carrier walks home along the first road, and checks that it enters the castle. The pass with a
  woodcutter walking out is pinned by the golden scenario `head-on-pass-layout` (it puts a finished hut down at tick 401)
  and by `HeadOnPassTests`: a hut a layout stands has its worker inside from tick 0.
- `layouts/castle-contents.jsonc` and `play/castle-contents.play`: a castle that names its settlers and goods, two carriers and
  one settler without a job, and two sawmills. The first sawmill takes the settler without a job, and the second finds no settler. It runs on the install and with `--content content/basic`.
- `layouts/hut-flag.jsonc`, `layouts/hut-on-road.jsonc`, and `layouts/two-logs.jsonc` with `play/hut-flag.play`,
  `play/hut-on-road.play`, and `play/two-logs.play`: a finished hut whose flag the entry puts down, a hut whose flag splits a
  road, and a woodcutter's flag whose road no carrier works until the castle's settler supply makes a settler: the play run
  shows in the game view the supply's new settler taking the road ([New settlers](../rules/new-settlers.md#in-the-engine)). `play/first-loop.play` and
  `play/settler-bodies.play` run on `layouts/woodcutter.jsonc`.

```sh
sh tools/play-run.sh woodcutter-cut --content "$SIEDLER_DIR" --layout layouts/woodcutter.jsonc --fps 10
sh tools/play-run.sh carrier-log --content "$SIEDLER_DIR" --layout layouts/carrier.jsonc --fps 10
```

Each run takes a few seconds once the build is warm. `CheckedInLayoutsTests` reads every `layouts/*.jsonc` and
applies it to a game. A layout that does not load therefore fails the unit tests.

**The format.** A layout is JSONC, so it allows comments. Its keys draw the map:

- `size`: 1 to 8.
- `seed`.
- `height` and `terrain`, and optionally `terrainLower`.
- Optionally `lakes`, a grid of `.` and `L` that sets Flags bit 6 and replaces the derived lake rule.
- `objects`, a list of `{"x","y","code"}`.

The entries follow, and the game applies them in the file's order:

- `castle`: `{"x","y"}`, optionally with `stock`, the goods it holds by name, and `settlers`, the settlers that wait in it by job name
  ([The layout rules](../rules/layouts.md#the-castles-goods)). `stockLevel` and `rate`, each 0 to 40, set its player's start stock level and
  settler rate ([The castle's start parameters](../rules/layouts.md#the-castles-start-parameters)).
- `flags`.
- `roads`: `{"x","y","directions"}`, the start flag and one direction for each step.
- `buildings`: finished-building entries `{"type","x","y"}`. The type is the stable name of a building type the content set can place,
  such as `woodcutter-hut` or `storehouse`. [The layout rules](../rules/layouts.md#finished-buildings) state which buildings
  stand with their worker inside.
- `settlers`: a carrier waiting on a land road, or a boatman waiting on a water road.
- `goods`: `{"x","y","place","good"}` on a flag.

A refused or repeated entry fails the load with `<file>: <entry>: <reason>`. [The map form](../rules/map-form.md#a-hand-drawn-map)
holds the grid letters. [The layout rules](../rules/layouts.md) hold the entry states.

**The step.** `fast-forward <job> state <n> max <ticks>`, `fast-forward <job> carrying max <ticks>`, and
`fast-forward until <condition> max <ticks>` tick the game without drawing until the condition holds. The bound is whole
ticks, or a span of game time that rounds up to the next whole tick (`max 0:30` is 375 ticks). An `until`
condition is an `expect` on a game field, `time` included (`fast-forward until time >= 1:20.00 max 1:30`), or `count`
followed by the arguments of `expect-count`. Every `wait` draws every
frame, so wait for a state many ticks away with `fast-forward until`. The game then holds its ticks until the next `shot` (`README.md`'s "Run a play script").
Zoom in with `scroll` before the shot where the figures are small.
