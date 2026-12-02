# 22. An added converter runs on one generic job and a recipe

**Status:** Accepted

Builds on [ADR 0016](0016-jobs-are-types-and-each-layer-finds-its-job-modules.md) and
[ADR 0020](0020-content-is-a-catalog-of-named-entries-and-the-original-s-codes-stay-at-its-edge.md).

A content set is to add production chains that the original lacks without changing the original's buildings. So a
converter that a content set adds is a building type whose catalog entry carries a recipe: its one or two input
goods, its output good, the rank each input's request starts from, and the stretches of the work. A stretch is one span of the worker's work with its own time. Its worker is the
converter worker, one job type whose rules play every recipe. The original's converters keep their own jobs and job
modules. Tests run the converter worker's rules with the recipes of the sawmill, the mill, the bakery, the butcher's shop,
and the two smelters. They compare the result with those modules' emulator recordings, byte for byte.

## Considered options

The decision weighed these options:

- Replace the original's converter modules with the generic rule: one path for every converter, but the original's
  buildings would change, and the core game is to stay as it is.
- Data-defined jobs, one `Job` type with an instance per catalog name: each added converter could have a named job
  of its own, but the job registries, the looks, and the content readers would change, which is work of the mod
  architecture ([intent #366](https://github.com/Bomret/open-settlers/issues/366), the end-state design for content sets that add
  game data).
- A generic rule with code hooks that also plays the pig farm, the toolmaker, and the weaponsmith: their output is
  chosen by code (growth draws, tool weights, the sword and shield pair), so a hook could not come from data.
- A generic rule proven by its own tests only: no parity harness, but nothing would tie the rule to the original's
  mechanics.

## Consequences

The decision has these consequences:

- Every added converter shares the converter worker's look, which `ConverterWorkerLook` draws in the History Edition source.
- A recipe's input rank starts from a constant. The original's player settings (distribution settings) are
  named in code, so a recipe for a test of an original converter may name one, and a content set's own recipe
  states a number.
- Placement and the game view's build panel take the building types of the catalog, so an added type can be built.
