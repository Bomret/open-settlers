# Toolchain

## `.` — C# / Godot 4 .NET

- Tools: `mise.toml` pins every development tool, and `mise install` installs them on macOS, Linux, and
  Windows. Run each command through its mise task (`mise run <task>`; `mise tasks` lists them), so the
  pinned tools and `SIEDLER_DIR` are on hand. Nothing comes from Homebrew.
- SDK: .NET SDK `11.0.100`, pinned in `global.json` (`rollForward: latestFeature`) and `mise.toml`.
  Projects target `net11.0`. Godot 4.7.2 starts the runtime the game's `runtimeconfig.json` names, so it runs
  the game on .NET 11 although GodotSharp is built for `net8.0`.
- Engine: Godot 4.7.2 .NET build, from the official release through mise. The SDK version in
  `OpenSettlers.csproj` (`Godot.NET.Sdk/4.7.2`) must match it. The executable name differs per platform;
  the `GODOT` variable in `mise.toml` holds it, and the tasks call `{{ env.GODOT }}`.
- Game files: a History Edition install the user owns (the folder that holds `Siedler1.exe`), passed as
  `--content <folder>`; the basic set is `--content content/basic`. The engine reads no environment variable for
  it. `mise` reads `SIEDLER_DIR` from the gitignored `mise.local.toml`, and the `assets` and `browser` tasks pass it
  as `--content`. The repository ships no game content.
- Commands:
  - Tests — see `docs/agents/verification.md`
  - Restore the formatter — `mise run restore` (needs NuGet access the first time)
  - Format — `mise run format`
  - Check formatting — part of `mise run check`
  - Build — `mise run build`
  - Unit tests — `mise run test` (skips the `Install` and `Ghidra` test categories, MSTest on Microsoft.Testing.Platform, selected in `global.json`)
  - Focused unit tests — `mise run test:focused -- <path>...` (the unit-test classes the changed paths can affect)
  - Integration tests — `mise run test:integration` (runs only the `Install` and `Ghidra` test categories; needs `SIEDLER_DIR` and Ghidra)
  - Asset check, asset browser, Godot editor — `mise run assets`, `mise run browser`, `mise run editor`
  - Map view, game view — `mise run map -- --content <folder>`, `mise run game -- --content <folder> [--seed <seed>]
    [--size <n>] [--opponents <list|seed>] [--layout <file>] [--load <1..10>] [--saves <folder>]`
  - Run the project with program arguments — `mise run godot -- <args>`
  - Seed digests and counts — `mise run seed-info -- --content <folder> --seed <seed> [--size <n>]`; on an install it
    imports the tables of `Siedler1.exe`, and on `content/basic` it reads only the rule files.
  - Play run — `mise run play -- <stem> ...`, the play-run wrapper; see `docs/agents/verification.md`
  - Ghidra dump — the `ghidra:*` tasks run the scripts in `tools/GhidraDump/`, which build a local Ghidra
    project of `Siedler1.exe` and write a searchable dump into `re-local/`. See `tools/GhidraDump/README.md`.
  - Program index — `mise run index`
- Packages: `Directory.Packages.props` holds the version of every NuGet package (central package management), and a
  project reference names no version. `global.json` pins the MSTest SDK (`MSTest.Sdk`). `Directory.Build.props` gives
  every test project (`*.Tests`) and helper project (`*.Testing`) AwesomeAssertions and NSubstitute (ADR 0023).
- Line endings: `.gitattributes` keeps every text file LF on every platform.
- Formatter: CSharpier `1.3.0`, a local dotnet tool pinned in `dotnet-tools.json`;
  `.csharpierrc.json` sets `printWidth: 120` and leaves every other option at its default. CSharpier
  reads `.gitignore`, so `.godot/`, `bin/`, `obj/`, and `.superdev/` are skipped.
  `// csharpier-ignore` keeps a hand-laid-out fixture, such as a pixel grid, as written.
- Code style in the build: the root `.editorconfig` sets the code-style rules that `docs/agents/CODING.md` ("What the
  build enforces") lists, each at warning severity. It sets no formatting rule. `Directory.Build.props` sets
  `EnforceCodeStyleInBuild` beside `TreatWarningsAsErrors`. It also sets `GenerateDocumentationFile` for every project
  except the test projects (`*.Tests`) and helper projects (`*.Testing`).
  A violation fails every build of the project that holds it. `mise run check` builds every project. `mise run build` and
  a play run build the Godot project and the libraries it references, and leave out the test and helper projects.
  A doc-comment diagnostic in a library is reported by the build of the library's own project, which generates a
  documentation file. The build of a test project reports none.
  The analyzers ship with the .NET SDK. The rules follow the SDK version that `global.json` and `mise.toml` pin, and a
  new SDK can report new findings. No other linter is wired.
- A code-style finding prints as `<file>(<line>,<column>): error <rule ID>: <message>`. Fix it by hand, or apply the
  rule's code fix to the whole solution. Run
  `mise exec -- dotnet format style OpenSettlers.slnx --diagnostics <rule ID> --severity warn`, then `mise run format`.
  IDE1006 (naming) has no solution-wide fix. Rename the symbol in an editor.
  `dotnet format` cannot apply the fix for IDE0130 (namespace): it throws `System.NotSupportedException`. Correct the
  `namespace` line and the `using` lines that name it by hand, or move the file. CS1591 needs a doc comment written by
  hand.
- Style prose: `docs/agents/CODING.md` and `docs/agents/CODING_PATTERNS.md`.
