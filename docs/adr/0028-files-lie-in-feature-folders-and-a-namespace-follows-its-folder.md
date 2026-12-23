# 28. Files lie in feature folders, and a namespace follows its folder

**Status:** Accepted

Amends [ADR 0017](0017-install-data-enters-through-import-ports.md).

The layers of ADR 0013 say what a file may depend on. They do not say which files belong to one feature, and a flat
project of a hundred files hides that from a reader. The assemblies and their references stay as they are. Inside a
large project, each file lies in the folder of the feature whose rules it states. The simulation's projects share one
list of feature names. The map view has a list of its own, because most of its files serve the view and no single
feature of the game. A file that belongs to no single feature lies in the root of its project.

A namespace is the root namespace of its project followed by the folder path, in every project. The build refuses
another one where IDE0130 judges it. The simulation's namespaces therefore start with the name of their layer:
`OpenSettlers.Domain`, `OpenSettlers.Application`, and `OpenSettlers.Adapters`. The format readers are in
`OpenSettlers.Import.HistoryEdition.Formats`, where ADR 0017 kept them in `OpenSettlers.Formats`. The Open Settlers
source keeps the root namespace `OpenSettlers.Import.ContentSet`, for the reason ADR 0017 gives.

## Considered options

- Feature folders with one flat namespace for each project. No `using` changes. The build could not check where a
  file lies, and a type's full name would not say which feature it belongs to. Rejected.
- Aliases for the old namespaces. No code outside the repository uses them. Rejected.

## Consequences

- A folder never has the name of a type that its project imports, because the namespace would hide the type.
- Exemptions stand for the Godot views and for the init marker of the generators. The views compile in the root project,
  and the compiler fixes the namespace of the marker.
- IDE0130 does not judge every file. [`CODING.md`](../agents/CODING.md), "What the build enforces", names the cases that
  the build accepts and the unit tests cover.
- The generators find types by their full name, so a move of such a type changes its generator with it.
