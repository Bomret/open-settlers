# Patterns (LLM Reference)

Target audience: LLMs working in this repo. The folder layout is in `README.md` (Layout).

## Namespace

`OpenSettlers.<Folder>`, one namespace per folder of `src/`. For example, `OpenSettlers.Import.HistoryEdition`. A folder
below it adds its name, so `src/Import.HistoryEdition/Formats/` is `OpenSettlers.Import.HistoryEdition.Formats`
([Feature folders](#feature-folders)). Tests use `OpenSettlers.Tests`, in every test project, followed by the folder
path. `src/Import.OpenSettlers/` is `OpenSettlers.Import.ContentSet`, which its project file states as the root
namespace, because `OpenSettlers.Import.OpenSettlers` would shadow the root namespace inside `OpenSettlers.Import`.

## Simulation layers

The simulation is three class-library assemblies under `src/` that depend only inward (INV-0008, ADR 0013):

- `Domain/` (`OpenSettlers.Domain`): the typed model. The map, flag table, road network, building and settler
  tables, `Job`, `Activity`, `RuleTables`, and the value types they use. It references no other project.
- `Application/` (`OpenSettlers.Application`): `Game`, the coordinator, the `ICommandHandler` of each command, the
  `CommandQueue`, the history, and the rules as behaviors (`CarrierBehavior`, `GoodsTransport`, `Removal`,
  `WalkHomeBehavior`, `HutWork`, `SettlerMovement`). It references the domain. A behavior takes its parts
  through its constructor. `GameParts` holds them wired, and `GameFactory` in the adapters builds them.
- `Adapters/Simulation/` (`OpenSettlers.Adapters.Simulation`): the edge. Importers (`MapImporter`, `MapGenerator`, `Layout`),
  exporters (`GameDigest`, `SnapshotExporter`, `FlagEncoder`, `SettlerEncoder`, `BuildingEncoder`,
  `MapLayerExporter`), and `GameFactory`. It references the domain, the application, and the History Edition source,
  of which it names only `JobTableNames`, for the state names (INV-0011). `ProgramTablesImporter` is internal to the
  History Edition source (`src/Import.HistoryEdition/Tables/`, ADR 0017).

The content catalog (`ContentCatalog`, ADR 0020) is built by a rule tables source, in the History Edition source by
`ProgramTablesImporter.Catalog` and in the Open Settlers source by `StandInRules`, and every layer reads it as
`RuleTables.Catalog`. A rule identifies a good, building type, or job by its stable name and never reads an original
code (INV-0014). The adapters take only the state names from the History Edition source (`JobTableNames`).

A type that holds game state gives its part of it as values (`State()`) and takes it back: a table, a settler, or a building
through a constructor, a class of the application through an internal `Restore`. `Game.State()` collects the parts into a
`GameState`, and `GameFactory.Restore` builds a game from one (ADR 0030). A new mutable field joins the state of its type
([Fields of the game state](#fields-of-the-game-state)).

Place new code by what it does: a rule goes in the application, a type that states what a rule reads goes in the
domain, and a conversion from or to the original's bytes goes in the adapters.

### Fields of the game state

The domain, the application, and the adapters each have a test `TheStateHoldsEveryMutableFieldOf…`. It fails and names a
mutable field of its library that the state leaves out. The test changes the field in a sample and restores the sample from
its state. Then it compares the field at every place that holds an object of the type. It covers these fields:

- An instance field that is not `readonly`, and a property with a `set` accessor, a private one included.
- A parameter of a primary constructor that a method, a lambda, or an iterator writes.
- A `readonly` field, a property without a `set` accessor, or a parameter that holds an array or a collection by a writable
  type. Examples are `List<T>`, `HashSet<T>`, and `Queue<T>`. A tuple or an immutable list of such collections counts too.
- The mutable fields of an object that a `readonly` field holds. Where another library declares the object's type, the
  type needs a public `State()` or a public member that can be set.
- A `readonly` field that holds an object in the sample, and nothing or an object of another type in the restored sample.
- A static field that is not `readonly`, and a static `readonly` list, dictionary, set, or queue. Such a field fails the test
  by itself, because no state of a game can hold it. Make it an instance field, or an immutable collection.

The test also names a field that it cannot try: no object of the type is in the sample, the field holds nothing that the check
can change, or the state refuses the changed value. Give the sample a value there, or use one of the test's lists:

- `Exempt`: a field that holds no game state or that nothing writes, with the reason.
- `Values`: two values of a type that the check cannot make one of, such as an abstract record, an interface, or a set.
- `Changes`: a change to an object of another library that holds state, through its public members. The check reads no other
  member of such an object (INV-0013).

The test does not see a field of these shapes:

- A part of a field beside the one that the check changes, where the sample holds the value of a new object in it. The check
  changes one entry of a collection and one member of a record.
- An object in a collection after the first one whose field the check can change, and every object after the first 16.
- An element of an inline array (`[InlineArray]`) after the first.
- A number that the state holds in a smaller type. The check sets a number to 0 or 1.
- The order of a dictionary's entries.
- A value more than 12 levels deep in the field.
- A field that holds nothing to change at one place, such as an empty collection, and something at another place.
- A `readonly` field that is null in the sample.
- A `readonly` field that holds a plain value, such as a number, which the restored game is built with another value of.
- A `readonly` field that holds an object of another library, such as `Random` or `Lazy<T>`. The object has neither a public
  `State()` nor a public member that can be set.
- What an object of another library keeps without a public member that shows it, and what a base type of another library keeps.
- A `readonly` field with the type of an interface that only reads, such as `IReadOnlyList<T>`, whose collection changes.
- A `readonly` field with the type `object` or a type parameter that holds a collection, such as a `List<T>`.
- The fields of an object that stands in a set, a queue, or a stack, or that is the key of a dictionary.
- Two `readonly` fields that hold two objects in the running game and the same object in the restored one.
- A static `readonly` field that holds an array or one object.
- A local variable that a stored lambda or iterator keeps.
- A field whose state holds the live array or object itself in place of a copy.
- A field in `Exempt`.

For a field of such a shape, do one of these:

- Give it a shape that the test covers. For example, use a `List<T>` in place of an `IReadOnlyList<T>` as the type of a
  private field. Or use a field in place of a local variable of a lambda.
- Change the sample, so that it holds a value there that no new object has.
- Write a test of the field itself: give it a value that no new object has, restore the object or the game from its state, and
  compare what the public members show. `AFreeSlotBetweenUsedOnesIsTheNextOneTakenAfterARestore` is an example.

`src/Saves/` writes each public member of the state records to the save file, so a new member is saved with no code there. Two
steps go with it:

- Give a whole number its range in `StateRanges`. A save with a number out of its range is refused when it is written and when it is loaded. A
  test names an `int` or `long` member without a range. Bind a slot by the length of its table only where a rule finds the thing by
  it unchecked. A table gets shorter where its last thing goes. A slot that is kept after its thing went thus takes the range the table can
  ever hold (`FormerFlag`). Show with a test that the kept slot is saved and loaded.
- Raise `Envelope.Version` when a released engine wrote saves without the member. Do the same for every other change of the
  form of a save.

## Feature folders

`src/Domain/`, `src/Application/`, `src/MapView/`, their test projects, and `src/Adapters.Tests/` are sorted into
feature folders. A feature folder is part of the namespace (ADR 0028), such as `OpenSettlers.Domain.Transport`,
`OpenSettlers.MapView.Drawing`, and `OpenSettlers.Tests.Transport`. The map view and its tests use the
[view folders](#view-folders) in place of the game features.

The build refuses a namespace that does not follow its folder (IDE0130), and `NamespaceFolderTests` covers the cases
that the build accepts ([`CODING.md`](CODING.md), "What the build enforces"). `FeatureFoldersTests` compares the two
lists below with the tracked top-level folders of the sorted projects. A new feature folder therefore gets its item in a
list. The test fails and names each offending folder. These are:

- A folder that its project's list does not hold.
- A listed folder that no project holds.
- A folder of the History Edition tests that their library lacks.

These rules place a file in a folder of the sorted projects:

- A source file goes to the feature whose rules it states, even when other features use it. Every job module and job
  type goes to `Jobs`. A file that belongs to no single feature stays in the project root.
- A test goes to the feature whose behavior it checks. A test over several features stays in the root, and so does a
  helper that several features use. The removal of a building is behavior of `Buildings`, whatever the building: every
  removal test and every recording of a removal goes there.
- A recording goes to the feature whose behavior it records, inside the test project that holds it. Its project item
  has a `Link` with the bare file name, and every test opens it by that name.

The two import source libraries are sorted by their parts: `Assets`, `Formats`, `HistoryEditionLooks`, `Tables`, and
`Tables/Jobs` in `src/Import.HistoryEdition/`, and `OpenSettlersLooks` in `src/Import.OpenSettlers/`. The tests of the
History Edition source mirror the folders of their library:

- A test goes to the folder of the class it tests, and so does a helper of that folder's tests alone.
- A test of a class in the library's root, and a test over the whole source, stay in the root of the test project.
- A recording goes to the folder of the test that reads it, with the same `Link`.

Each project imports the feature namespaces it needs with `<Using>` items in its project file. The Godot root
project has no such item for `OpenSettlers.Domain.World`, because `Node` clashes with `Godot.Node`. A view imports
or aliases that namespace in its own file. A folder never has the name of a type that its project imports.

### Game features

- `Military`: fights, attacks, knights, morale, military settings, and territory
- `Computer`: the computer player
- `Buildings`: buildings, their sites, sizes, needs, and worker requests
- `Transport`: flags, roads, the road network, and the goods that wait and travel on them
- `Goods`: goods, their classes, recipes, and distribution settings
- `Storage`: castles, storehouses, and what they hold
- `Settlers`: settlers, their activities, errands, figures, and walks
- `Jobs`: every job module and job type, and what only one job holds
- `World`: the map, its nodes, terrain, objects, and deposits, and the geometry on it
- `Commands`: the commands of a game and their handlers
- `History`: the events of a game and their causes.

### View folders

- `Drawing`: what the map view draws, the draw lists, quads, images, and markers
- `PlayRuns`: play scripts and their runs, the fast forward, the named things and their readouts, and shot crops
- `Panels`: the panels, their buttons and readouts, the seed bar, and the view's messages
- `Input`: clicks, gestures, map keys, the picking of nodes, and road drawing
- `Measuring`: the measurement of a late game, its steps, counts, times, and report.

The camera, the map view state, the tick pacer, and the zoom stay in the project root. A map view test that checks a
game feature through the view goes to the view folder of the type it exercises. A test that exercises types of several
view folders, or no map view type, stays in the root.

## Job modules

A job is a type (ADR 0016) and each layer holds its code for the job in a job module. A source generator in each
layer finds the modules and writes the layer's registry. No list of jobs exists, so adding a job edits no shared file
of the jobs. A building the job works in has its own list, in step 5. A caller names a job by its type
(`new Woodcutter()`, `is Woodcutter`), never by a static accessor or a number constant of `Job`. Add a job as its own
files, layer by layer:

1. Domain, `src/Domain/Jobs/X.cs`: `public sealed record X : Job` with `public const int Number = <n>;` (a literal),
   `public override int? OriginalCode => Number;`, and a `[JobName("x", "<evidence>")]` stable name (INV-0006; a ranged
   job names each level with `Level = n`). Override `ArrivesHomeGenerically` for a job that has a branch of its own in
   the original's table at `0x437dfb`. The data the original holds for the job (`FigureAdds` and its relatives, a
   `WorkerRequest`) is a record of the domain that the rules read through `RuleTables.Get<T>(new X())`. Declare the
   record types the job owns in `public override IReadOnlyList<Type> Data => [typeof(...)]`: the importer refuses a
   program whose tables module leaves one unread, so a job's data is never a silent default, and a test builds the same
   data with `TestProgram.MadeJobData()`. `Job.Of(int)` finds the job of a number and is generated from the sealed job
   types.
2. Application, a file of `src/Application/Jobs/`: `public sealed class XRules(JobParts parts) : JobRules<X>(parts)`. Override
   the hooks the job needs (`CanStandInHut`, `Cause`, `Search`, `SiteWorker`, `Register`, `Start`, `Arrive`, `WalkTurn`, `Pass`,
   `Turn`); a hook left alone keeps the shared default. A gatherer declares its range and target test once in `Search`
   (INV-0017), and its search loop draws and tests through it. `SiteWorker` names the request a building site makes for the
   job's worker at a `SiteStage`, so the shared site pass names no job. A job needing a part `JobParts` lacks extends `JobParts`, and the
   `new JobParts { ... }` initializers of the tests. It never reaches into a shared behavior. The shared states of the workers who
   go out from a building are the step out, the entry, and the arrival home. A module reaches them through `Parts.Hut`
   alone.
   `JobModules.Build(parts)` builds every module.
3. History Edition source, `src/Import.HistoryEdition/Tables/Jobs/XTables.cs`: `sealed class XTables : JobTables<X>`
   (internal, as are `JobTables<TJob>` and its attributes) with `[StateName]` (each carries its evidence,
   INV-0006) and a `Read` override that adds the job's data records from `Siedler1.exe`. The generator writes
   `JobTablesRegistry`, which holds the modules and the state names; `NameTable` in the adapters reads the state names
   through `JobTableNames`.
4. Looks: `src/Import.HistoryEdition/HistoryEditionLooks/XLook.cs` with the internal
   `XLook(RuleTables tables) : HistoryEditionLook<X>` for the History Edition source and
   `src/Import.OpenSettlers/OpenSettlersLooks/XKey.cs` with the internal
   `XKey() : OpenSettlersLook<X>("x")` for the content set (`HistoryEditionLookRegistry`, `OpenSettlersLookRegistry`).
   A job without a look draws nothing; `JobCoverageTests` fails a job that has rules and no look under a source.
5. Building: a job whose worker the handler of a building type asks for is a building concern too. Add the address of
   that handler's request to `ProgramTablesImporter.WorkerRequestAddresses`, the hand-written list of the building
   handlers that ask for a worker.

A job without a module of some kind builds and keeps the shared defaults. The carrier's, the castle roster's, and the walk
home's rules stay hand-wired core. The domain, application, and adapter generators do not find test doubles in the test assembly. They write a
registry only into the compilation that declares their base type. A test proves those generators on fixture jobs
compiled through `CSharpGeneratorDriver` (`FixtureJobTests`). A look declared in a test assembly that runs the looks generator over library sources
therefore enters that test compilation's look registries.

A malformed module fails the build with a message that names the class:

| Id | Cause |
| --- | --- |
| `JOB001`–`JOB004` | A job type is not sealed. Two job types share one number. A job type has no `public const int Number` the generator can read. A job type has a `LastNumber` below its `Number`. |
| `TAB001`–`TAB008` | A tables module has no parameterless constructor. Two tables modules serve one job. Two name one job. Two name one state. One names a state twice. One names a state of the core, which `NameTable` names itself (`CoreStateCodes`). A tables module is generic. A tables module is private or protected, or nested in such a type. |
| `RUL001`–`RUL004` | A rules module has no constructor that takes the `JobParts` alone. Two rules modules serve one job. A module is generic. A module is private or protected, or nested in such a type. |
| `LOOK001`–`LOOK004` | A look has no constructor the registry can call. Two looks serve one job under one graphics source. A look is generic. A look is private or protected, or nested in such a type. |

## Typed vocabulary

Rules read and write typed state: `Settler` with a `Job` and one `Activity`, `Flag` with its `FlagSide`s and
`WaitingGood`s, `Road`, `Good`, `BuildingType`, `Terrain`, `MapObject`, `ObjectClass`, `Direction`, and `Heading`.
Never read a packed byte, a bit mask, a map layer, or a bare code in the domain or the application, except where a
recovered rule depends on the original's form. The exceptions are:

- The fill counters of a building (`Building.FillLow`, `Building.FillHigh`) keep two counts in one byte. The rules that
  compare them, such as `SitePass` and `Removal`, read them by nibble.
- The computer opponent keeps the original's numbering in its own state words. Its ring searches test the owner, terrain,
  and object bytes of a node by bit, and its census counts the waiting settlers by job number (ADR 0024, INV-0014).
- Some rules compare the code of a map object, an owner, or a terrain, as the original's test does.

`OriginalCodeBoundaryTests` lists each allowed read of a code, with its reason. A new one needs an entry there. The test
does not see a nibble or a bit read from another field, so state the reason in a comment beside it.

Everywhere else, the original's codes sit at the edge: an importer turns them into the typed model and an exporter turns
the typed model back, so `Game.Digest()` and the events keep the original's encoding. A field with no recovered meaning stays a named raw
field, so the exporters lose nothing. A test of a rule asserts typed state. Only a test of an importer or exporter
asserts bytes. A rule reads what it needs through a typed accessor or a port (`IThingSnapshots`, `IRandomDraws`),
and a test builds a `RuleTables` or a flag table by hand instead of importing the install's.

## Game clock

The game clock is a 16-bit count of clock units that wraps every 8,192 ticks (`CONTEXT.md`, **Game clock**). Only
`ClockUnits.Since(now, stamp)` in the domain subtracts two game-clock values. A rule, a figure, a test, and a test
helper take the time since a stamp through it. None writes `(ushort)(clock - stamp)`. `Since` returns the unsigned 16-bit
difference. A caller compares it with a `ushort` countdown, subtracts it in `int`, or shifts it. The stamp fields stay raw
`ushort`. A countdown beside the clock (`Timer - delta`, `Countdown = left - elapsed`) keeps its own arithmetic.

## Godot boundary

Keep logic that needs no engine in Godot-free folders of `src/`. Each such folder is a library with its own project and
test project (`src/<Name>/`, `src/<Name>.Tests/`), so the tests run without Godot. A `using Godot` in such a folder
breaks the test build. The libraries use the plain .NET SDK with no Godot type.

- When Godot-free code needs an engine service, pass it in as a delegate.
- Only the folders that build scenes or views reference Godot.

## Format readers

A format reader parses bytes into plain data. It does not read files or know where an asset is installed.

- Throw `InvalidDataException` for a corrupt asset. The message names what is wrong and, where known,
  the offset.

## Gaps never stop the engine

An asset that is missing or fails to parse is reported with its name and reason and then skipped. Do not
let such an exception escape a load loop or a scene build.

Such a gap is one of three cases: a file that cannot be read (`IOException`), a file that cannot be opened
(`UnauthorizedAccessException`), or corrupt data (`InvalidDataException`). The asset check and the browser
catch these three when they turn an asset into an unreadable entry. A reader may catch another exception and
rewrap it as `InvalidDataException` when its cause is corrupt data: `ArchiveEntryKind.PaletteOf` does so for
an `ArgumentOutOfRangeException` from a palette lookup. Any other exception is a bug: let it propagate. Two
entry points catch what propagates. The asset check (`AssetBrowserView.RunCheck`) catches whatever escapes
`AssetCheck.Run`, prints `asset check crashed` to stderr, and exits 1. The asset browser
(`AssetBrowserView.Guard`) catches whatever escapes `AssetBrowserState` while it selects a kind or an asset or
draws a preview, prints `asset browser crashed` to stderr, and shows `<file or kind>: crashed: <Type>: <message>`
in the preview pane, or in the window when it fails on opening. A Godot callback exception only reaches the log,
so the view catches it to show anything.

## Stand-ins

A value that the install defines is read from the install at run time. A value that the engine supplies
itself is a stand-in. Mark each stand-in with a `stand-in:` comment where it is used. The comment says what
the value replaces.

```csharp
/// The most pixels a side of a preview image holds, 2048 (stand-in: the program builds no image; the bound is
/// below the texture size Godot uploads and above every graphic of the reference install).
public const int MaxSide = 2048;
```

## Tests

Tests use MSTest (`[TestClass]`, `[TestMethod]`, `[DataRow]`). A test method name is a sentence that
states the behavior (`TheRepositoryHoldsNoFileOfAnInstallsFileTypes`).

Every check uses AwesomeAssertions (`actual.Should().Be(expected, because: "...")`; ADR 0023). Use the
MSTest `Assert` class only for `Assert.Inconclusive` and `Assert.Fail`. Do not use `CollectionAssert` or
`StringAssert`.

Use an NSubstitute substitute for a test double that only answers calls or records them
(`Substitute.For<IRoadCarriers>()`, then `Received(1)` to check a call). Write a fake by hand for a double
with logic of its own, and for the shared helpers in the `*.Testing` projects.

The repository holds no bytes from an install (INV-0001). Build every fixture in code.

## Common pitfalls

- Use `partial` only for a type that code generation completes: a Godot view, a class with a
  `[GeneratedRegex]` method, and the `Job` record that the job generators extend. A hand-written type lies in one
  file, nested types included, and `OneFilePerTypeTests` fails for a type that is declared in several files. Do not
  split a large class into files to manage its size. Compose it instead: extract cohesive responsibilities into
  separate collaborator types.
- Do not hard-code a value that the install defines.
