# The content format

A content set in the content format is a folder that the Open Settlers source reads: its graphics, its rules, and its
walk steps ([ADR 0025](adr/0025-a-content-set-opens-from-its-folder-and-the-folder-says-what-it-is.md)). This document
is the contract that a modder's set meets. `content/basic/`, the repository's basic set, meets it.

A set holds these files, each by its path under the set's folder:

| File | What it holds |
|---|---|
| `content.json` | The content descriptor. |
| `manifest.json` | The manifest: the image and the anchor of every draw term. |
| PNG images | The art that the manifest names. |
| `rules/world.jsonc` | The world's rules. |
| `rules/goods.jsonc` | The goods' rules. |
| `rules/buildings.jsonc` | The buildings' rules. |
| `rules/jobs.jsonc` | The data of the jobs that the simulation reads. |
| `rules/walk-steps.jsonc` | The walk steps. |

## The content descriptor

The content descriptor `content.json` marks the folder as a set in the content format. The engine finds the file in
any letter case. Where names differ only in case, the exact spelling `content.json` wins, otherwise the first in
ordinal order. The descriptor of the basic set:

```json
{"format": "open-settlers", "version": 2, "name": "basic"}
```

The descriptor is strict JSON: no comments and no trailing commas. Its root is an object with these fields:

| Field | Type | Value |
|---|---|---|
| `format` | string | `open-settlers`, the name of the content format. |
| `version` | integer | The format version that the set meets. The engine reads version 2. |
| `name` | string | The set's name. It is not empty. |

The engine ignores a field that it does not know. It refuses the folder, with a message that names the file and the
fault, for each of these:

- text that is not strict JSON;
- a root that is not an object;
- a missing field, or a field of another type;
- a `version` that is not a whole number within the range of a 32-bit signed integer;
- an empty `name`;
- a key that the object holds twice;
- a `format` other than `open-settlers`;
- a `version` that the engine does not read. The message names the version found and the version that the engine
  reads.

`ContentDescriptor` in `src/Import.OpenSettlers/` reads the descriptor.

## The manifest

`manifest.json` is a JSON object. Each key names a draw term, and each value is
`{ "image": "<path>", "anchor": [x, y] }`. The path names a PNG image relative to the set's folder. The anchor is the
offset of the image's top left corner from the term's position. A few keys of burning buildings hold
`{ "flames": [{ "size": "small" | "large", "at": [x, y] }, …] }` in place of an image.

The manifest holds every key that the engine draws. The class comment of `OpenSettlersSource` in
`src/Import.OpenSettlers/OpenSettlersSource.cs` lists the kinds of key. Its key functions and constants build each
key, for example these:

- `TerrainKey`: `terrain/<code>/<upper|lower>`;
- `RoadKey`: a road strip by direction and height difference;
- `ObjectKey`: `object/<code>`;
- `GoodKey`: `good/<stable name>`. The boat that grows beside a boat builder's house is the image of `good/boat`. It is
  shown from its bottom by one eighth of its height for each step of its progress.
- `SettlerKey`: `settler/<job>/<kind>`;
- `BoatmanWalksKey` to `BoatmanWaitsKey`: the boatman's four frames, `settler/boatman/walks` (on land and handing a good
  over), `rows` (empty, and on the way ashore), `rows-loaded` (with any good), and `waits`.
- `FlameKey`, `MarkerKey`, and `MarkKey`: flames, build markers, and enemy marks.

The engine refuses a manifest that is not valid JSON, holds a key twice, names a missing or undecodable image, has a
missing or non-integer anchor, or names a path that is absolute or leaves the set's folder. A broken set draws nothing.

## The rule files

The rule files are JSONC: JSON that allows comments and trailing commas. A key that an object holds twice is refused.
Each value is the set's own; the basic set's values are stand-ins that the project invented, each with its reason in a
comment beside it.

- `rules/world.jsonc`: object classes, step times, scan windows, frame rows, road capacities, and walk rows.
  `scanWindows` names a window for each map size by its columns and rows. The sizes `32x32`, `64x32`, and `64x64` are
  required. The sizes `128x64`, `128x128`, `256x128`, `256x256`, and `512x256` are optional, and a size left out takes
  the window of the largest size named.
- `rules/goods.jsonc`: the goods, their counting and priorities, requests, the distribution orders, the start stock, and
  the request ranks.
- `rules/buildings.jsonc`: each building type's size, needs, door speeds, the builder's materials and blows, and the
  workers. A military building states its `attack` (the reach of the attack window and the most knights it offers). The
  castle holds no `knightRoom` and takes an optional `attack` too. In a set whose castle states none, no attack can
  capture a castle.
- `rules/jobs.jsonc`: the data of the builder, the digger, the geologist, and the pig farmer.
- `rules/walk-steps.jsonc`: the dx and dy of each step of each frame of a walking settler, as named sequences of 16
  offsets, and the frames that each sequence serves.

`OpenSettlersRuleTables.Files` and `OpenSettlersWalkSteps.WalkStepsFile` name the files. The class comments of
`OpenSettlersRuleTables` and `OpenSettlersWalkSteps` state the faults that each reader refuses, in the form
`<file>: <key>: <reason>`.

## The format version

The format version names the contract that a set meets. A change to the content format that an older set no longer
meets raises the version: a new required file, a new required key or field, or a changed meaning of a value. A change
that every older set still meets, such as a new optional field, keeps the version.

The engine opens only a set whose version it reads. A set of another version is no usable content, and the engine
names both versions.
