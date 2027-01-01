---
document: target-architecture
---

# Target architecture

The shape the engine's code follows. Terms are defined in `CONTEXT.md`.

## Modules

| Module | Paths | Responsibility | Interface |
|---|---|---|---|
| Domain | `src/Domain/` | The typed model: map, settlers, jobs, buildings, goods, roads, the content catalog, and the random generator | the model types, `RuleTables`, `ContentCatalog` |
| Game rules | `src/Application/` except `Computer/` | The rules that advance a game: the main pass, the command handlers, one folder per feature, the winner, the messages, the statistics, and the history; captures and restores the full game state | `Game`, `Command`, `GameParts`, `GameState`, read-only queries |
| Computer opponent | `src/Application/Computer/` | What a computer player surveys, scores, and decides | the survey, the tasks of its rotation, `CommandSink` for every change to the game |
| Adapters | `src/Adapters/` | Wires a new or a saved game, generates the map, loads layouts, and converts to and from the original's bytes, codes, and names | `GameFactory`, `MapGenerator`, `Layout`, `NameTable`, the encoders and exporters |
| Saves | `src/Saves/` | The save's file format, its version, the check of its content set, and the save slots | reading, writing, and listing the save slots |
| Import ports | `src/Import/` | The interfaces game data enters through, with the draw terms and the types they return | `IRuleTablesSource`, `IGraphicsSource`, `IWalkSteps`, `IAssetsSource`, `IImageDecoder`, and the ports of the Ui art, the texts, and the sounds |
| History Edition source | `src/Import.HistoryEdition/` | Reads an install: file formats, program tables, graphics, and assets | `Install`, `HistoryEditionSource`, `HistoryEditionRuleTables`, `HistoryEditionAssets`, `StepOffsets`, `JobTableNames` |
| Open Settlers source | `src/Import.OpenSettlers/` | Reads a content set in the content format | `ContentDescriptor`, `OpenSettlersSource`, `OpenSettlersRuleTables`, `OpenSettlersWalkSteps` |
| Ui | `src/Ui/` | The start menu, the frame, the button bar, the panels, and the developer bar, without Godot: what each page shows and what a click on it does | the pages, the named actions |
| Map view | `src/MapView/` except `PlayRuns/` | What the map shows, which sounds belong to it, and what a click on it means, without Godot: draw lists, picking, and camera | the draw-list builders, the sound cues, `ClickDecision`, `MapViewState` |
| Play runs | `src/MapView/PlayRuns/` | Reads a play script, steps it, and checks what it expects | `PlayScript`, `PlayRun`, `PlayState` |
| Launch | `src/Launch/` | Parses the arguments, opens the content folder, builds its sources, and moves a run between the start menu and a game | `LaunchArgs`, `LaunchInstall`, `MapLaunch`, `LayoutLoad` |
| Asset tools | `src/Assets/` | The asset check and the state of the asset browser | `AssetCheck`, `AssetBrowserState` |
| Godot host | `src/Viewer/`, `scenes/`, `OpenSettlers.csproj` | The main scene, the windows, the meshes and shaders, the sound players, and the input events; the only Godot code | the main scene and its command line |
| Job generators | `src/Generators/` | Finds each layer's job modules in the compiler and writes that layer's registry | the generated registries |
| Rule recovery tools | `tools/GhidraDump/` | Dumps and emulates the original's program for reference values | its command-line scripts |

```mermaid
flowchart TD
  host[Godot host] --> launch[Launch]
  host --> assets[Asset tools]
  host --> plays[Play runs]
  host --> ui[Ui]
  host --> view[Map view]
  host --> adapters[Adapters]
  host --> game[Game rules]
  host --> ports[Import ports]
  host --> domain[Domain]
  assets --> launch
  assets --> ports
  ui --> view
  ui --> saves[Saves]
  ui --> game
  ui --> ports
  ui --> domain
  saves --> game
  saves --> domain
  launch --> plays
  launch --> saves
  launch --> view
  launch --> adapters
  launch --> game
  launch --> he[History Edition source]
  launch --> os[Open Settlers source]
  launch --> ports
  launch --> domain
  plays --> view
  plays --> adapters
  plays --> game
  plays --> domain
  view --> adapters
  view --> game
  view --> ports
  view --> domain
  adapters --> game
  adapters --> opponent[Computer opponent]
  adapters --> he
  adapters --> domain
  opponent --> game
  game --> opponent
  opponent --> domain
  game --> domain
  he --> ports
  he --> domain
  os --> ports
  os --> domain
  ports --> domain
```

The job generators run in the compiler and the rule recovery tools run beside the engine, so neither has an edge. The
game rules reach the computer opponent in two places: the main pass runs it, and the player blocks hold its state.

## Rules

INV-0002, INV-0004, INV-0007, INV-0008, INV-0009, INV-0010, INV-0011, INV-0012, INV-0013, INV-0014, INV-0016,
INV-0017, INV-0020, INV-0022.

## Seams

| Seam | Module | Adapters | Why it is a seam |
|---|---|---|---|
| Rule tables | Import ports (`IRuleTablesSource`) | `HistoryEditionRuleTables`, `OpenSettlersRuleTables`, `UnusableContent` | whose rules a game plays by |
| Graphics | Import ports (`IGraphicsSource`) | `HistoryEditionSource`, `OpenSettlersSource` | whose art a draw term shows |
| Walk steps | Import ports (`IWalkSteps`) | `StepOffsets`, `OpenSettlersWalkSteps` | how far a walking settler moves in each frame |
| Assets | Import ports (`IAssetsSource`) | `HistoryEditionAssets`, `UnusableContent` | which assets the check and the browser list |
| Ui art | Import ports | the History Edition source, the Open Settlers source | whose art the Ui shows; a content set without it gives plain stand-ins |
| Texts | Import ports | the History Edition source, the Open Settlers source | whose words the Ui shows, and in which language |
| Sounds | Import ports | the History Edition source, the Open Settlers source | whose sounds play; a content set without them is silent |
| Image decoding | Import ports (`IImageDecoder`) | `GodotImageDecoder`, the test decoders | Godot decodes the PNG files, and the tests run without Godot |
| Command | Game rules (`ICommandHandler`) | one handler for each kind of command | what a player can do to the game |
| Job module | Game rules (`JobRules`), Domain, and both sources | one module for each job in each layer | how a job works, what its tables hold, and how it looks |
| Digest, random draws, and snapshots | Game rules (`IGameDigest`, `IRandomDraws`, `IThingSnapshots`) | `GameDigest`, `GeneratorDraws`, `SnapshotExporter`, the test doubles | the original's encoding stays out of the rules |

## Divergences

| Where | Target | Code today | Migrate by |
|---|---|---|---|
| `src/Application/Computer/RingSearches.cs`, `src/Application/Buildings/BuildSite.cs` | the build-site rules own the site classes and know nothing of the opponent | `SiteClass` is declared in the opponent's folder, and `BuildSite` calls `OpponentNumbering.IsMilitary` and writes `OpponentFields` | |
| `src/Application/Transport/FlagRoads.cs` | every task of the opponent lies in its module | the opponent's roads-and-flags task lies in the transport rules | |
| `src/MapView/Panels/CastleReadout.cs` | the map view does not depend on play runs | the readout takes its food names from `PlayFields` | the free-play release, which moves the readout to the Ui |
| `src/Viewer/AssetBrowserView.cs` | the launch builds every source | `RunMap` picks and builds the map view's sources, and `LaunchInstall` picks and builds those of the other modes | the free-play release |
| `src/Viewer/MapViewControl.cs`, `src/MapView/Panels/` | the Ui is a module of its own, and the host draws it | one Godot control creates the game view's controls, runs the game, and draws the map; the panel texts lie in the map view | the free-play release |
| `src/Saves/` | a file holds the full state of a game, and a game is loaded from it | the game rules give the state and restore a game from it, and no file holds it | the free-play release |
| `src/Import/` | Ui art, texts, and sounds enter through ports | the ports give none of them, and only the asset browser plays a sound | the free-play release |
| `src/Adapters/Simulation/SeedInfo.cs` | the adapters do not depend on the import ports | `SeedInfo.Run` reads the rule tables port and sets the exit codes of a launch mode | |
