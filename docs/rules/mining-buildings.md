# Mining buildings

This note records the eight building types of the mining and metal chain: the four mines, the two smelters, the toolmaker, and the
weaponsmith. It covers their size, materials, doors, drawing, and workers, the mine site, the second tool of a worker's request, and the
five jobs the engine ports with them (the miner, the smelter worker, the toolmaker, the weaponsmith, and the geologist). The work of the
miner is in [Mining](mining.md), the smelter worker's in [Smelting](smelting.md), the toolmaker's in [Toolmaking](toolmaking.md), the
weaponsmith's in [Weaponsmithing](weaponsmithing.md), and the geologist's in [Geologist](geologist.md). Addresses and routine names are in the [Program index](program-index.md#simulation).
The placement, the materials, and the builder are in [Build sites](build-sites.md), [Materials](construction-materials.md), and
[Construction](construction.md).

**Emulated.** The sites of the eight types and the requests of the finished buildings for their workers were run in the emulator
(`tools/GhidraDump/emulate.py`, the verb `construct`) and compared with the engine: `src/Adapters.Tests/Buildings/construction-mining.txt` and
`src/Adapters.Tests/Buildings/worker-tools.txt`, replayed by `ConstructionBuilderTests`.

- The four mines stand on the mountain node 13,5 of the map of the seed `1234,5678,9ABC` (flag 14,6). The site takes the object code 2 and the
  progress word 1, no digger is asked for, and the builder takes the planks and the stone in the order of the type's table with the blows of
  its steps. Every mine stands at the pass 3841. The four large sites (node 14,8) wait for the digger first. They stall as the watchtower and
  the large castle do ([Military buildings](military-buildings.md)): the last plank is handed out and counted on the way but never reaches the
  site, so the fixtures end at the site's last change.
- A weaponsmith with no settler of his job waiting in the castle is made of a settler without a job and takes the hammer and the pliers (20 and 20
  after 21 and 21). With the pliers (or the hammer) missing the request fails at each turn (status bit 2 set, then cleared by the retry scan),
  nothing is taken, and once the tool is in the stock the request makes him. The toolmaker's request is met by the castle's own toolmaker, the
  smelters' by a settler without a job, and the mine's by one of the castle's two miners. A second toolmaker (the node 18,7, flag 19,8) finds
  the castle's toolmaker gone, so it is made of a settler without a job as the weaponsmith is: it takes the hammer and the saw (21 and 21 to 20
  and 20), and with the saw (or the hammer) missing nothing is taken until the tool is in the stock.
- Each worker walks to the door and takes the state of his job at the pass of the start routine. The start sets byte 11 to 0, and the smelter
  worker's byte 13 to 0 for the iron smelter and `0xff` for the gold smelter. The miner's start also writes the digging byte of the mine's
  type, the table at `0x43dc83` (4, 3, 2, and 1 for the types 5 to 8). The table at `0x434941` shows which deposit each byte digs, so the order of
  the four mines is confirmed ([Mining](mining.md#the-deposit-each-mine-digs)); the names stay **inferred** as names.

The table values of the next sections (sizes, doors, objects) were read from the program's tables, which the importer reads at run time;
the tests that read the install pin them (`ProgramTablesTests`, category `Install`).

## The eight types

**Status:** confirmed for the table values, the handlers, and the drawn objects. The names are **inferred** (INV-0006): the program
carries no name for a type. The next section gives the evidence.

The handler of a finished type is entry *type* of the jump table `Building_TypeJumpTable` (`0x42cd1d`), and the handler of a site is
entry *type* plus `0x20`.

| Type | Name | Size | Planks, stones | Door, standing and constructing | Order word, steps | Finished handler | Site handler | Finished object, scaffold object |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 5 | granite mine | mine | 4, 1 | 22 and 1 | `4`, `0x800` and `0x556` | `0x42dab6` | `0x42d55f` | 163, 185 |
| 6 | coal mine | mine | 5, 0 | 22 and 1 | `0`, `0x800` and `0x556` | `0x42db94` | `0x42d55f` | 164, 185 |
| 7 | iron mine | mine | 5, 0 | 22 and 1 | `0`, `0x800` and `0x556` | `0x42dc72` | `0x42d55f` | 165, 185 |
| 8 | gold mine | mine | 5, 0 | 22 and 1 | `0`, `0x800` and `0x556` | `0x42dd50` | `0x42d55f` | 166, 185 |
| 0x12 | iron smelter | large | 3, 2 | 15 and 1 | `0x14`, `0x800` and `0x556` | `0x42de2e` | `0x42d328` | 161, 182 |
| 0x13 | toolmaker | large | 3, 3 | 15 and 1 | `0x2c`, `0x800` and `0x400` | `0x42e522` | `0x42d328` | 153, 176 |
| 0x14 | weaponsmith | large | 2, 1 | 10 and 1 | `2`, `0x1000` and `0x800` | `0x42e68c` | `0x42d328` | 157, 184 |
| 0x17 | gold smelter | large | 4, 1 | 15 and 1 | `4`, `0x800` and `0x556` | `0x42df73` | `0x42d328` | 159, 180 |

- The size is the byte of `Building_SizeTable` (`0x42d307`): 0 mine, 1 small, 2 large. The planks and stones are the two bytes of
  `Building_NeedsTable` (`0x449f18`), the doors the bytes of `Building_DoorSpeeds` (`0x43c92b`), the order word the word of
  `Builder_MaterialOrder` (`0x43f0ba`), and the steps the two words of `Builder_BlowSteps` (`0x43f0fa`), all as for the other types
  ([Military buildings](military-buildings.md#the-three-types)).
- The finished objects are the bytes of the table at `0x44fd16` and the scaffold objects those of the table at `0x44fcfe`, both indexed by
  the type. The four mines share the scaffold object 185. The draw stubs of the sites (`0x44f96a` to `0x44f997` for the mines) set the type
  and jump to the common site routine `0x44fa79`, so a mine site is drawn as every site is: the base object, then the scaffold grown with
  the progress, then the finished object ([Construction](construction.md#drawing-a-site)). The burning draws the flame list of the type's
  number (`0x44e114`).
- A mine goes to `Building_HandleConstruction` (`0x42d55f`) and needs no digger. The four large types go first through
  `Building_HandleLargeConstruction` (`0x42d328`) and wait for one. The builder of the type `0x13` takes the second figure (the mask at
  `0x43ceb4`).

### The evidence for the names

**Status:** the names are **inferred**. The order of the four mines among the deposits is confirmed.

The manual of the install, `THE SETTLERS - Manual-EN.pdf`, lists the gold mine, the coal mine, the iron mine, the granite mine, the gold
foundry, and the iron foundry (PDF page 50), the tool maker (PDF page 65), and the weapons work of the blacksmith (PDF pages 52 and 58).
The four mine handlers differ only in the player word they read (`+0x140`, `+0x142`, `+0x144`, `+0x146`), so they do not show the
order. The miner's digging bytes 4, 3, 2, and 1 bring out stone, coal, iron ore, and gold ore, and that gives the order
([Mining](mining.md#the-deposit-each-mine-digs)). The engine calls the type 5 the granite mine, the type 6 the coal mine, the type 7 the
iron mine, and the type 8 the gold mine.

## The mine site

**Status:** confirmed.

`Building_Free` (`0x42cf9d`) judges the node again before it places a building (`0x42d207` to `0x42d274`). For the size 0 it needs the
site value 2 (the mountain site of `BuildSite_Evaluate`, `0x44b6e6`) and takes the object code 2; for the size 1 it needs a site of 3 or
more and takes the object code 2; for the size 2 it needs the site 4 and takes the object code 3. `Building_Place` (`0x449a63`) then writes
the progress word 1 for the object code 2 (`0x449c26`) and 0 for the object code 3. So a mine site takes the object code 2 and the
progress 1, like a small hut's, and is built at once, and the site 2 of the evaluator ([Build sites](build-sites.md#the-site)) is the
mine's: the build help draws it as a mine (marker 48).

The size 0 is a mine only for a type of the table. The first castle (type `0x18`) is in no size table, and a node with no building has no
type: the engine gives both the size `BuildingSize.None` (`RuleTables.SizeOf`), so the placement's test for a mine (`BuildingPlacement`,
`BuildingSize.Mine` on the site 2) matches neither.

## The workers and their tools

**Status:** confirmed.

Each handler loads the job, a first tool word, and a second tool word into the registers before it calls `Building_RequestWorker`
(`0x42be63`): the job at `[edi]`, the tools at `+0x18` and `+0x1c`. A tool word halved is the good.

| Type | Job | First tool (word) | Second tool (word) | Request |
| --- | --- | --- | --- | --- |
| 5 to 8 | 9, miner | pickaxe, good 23 (`0x2e`) | none | `0x42dae8`, `0x42dbc6`, `0x42dca4`, `0x42dd82` |
| 0x12, 0x17 | 10, smelter worker | none | none | `0x42de60`, `0x42dfa5` |
| 0x13 | 18, toolmaker | hammer, good 17 (`0x22`) | saw, good 22 (`0x2c`) | `0x42e554` |
| 0x14 | 19, weaponsmith | hammer, good 17 (`0x22`) | pliers, good 24 (`0x30`) | `0x42e6be` |

The manual (PDF page 58) names the same tools: the miner's pickaxe, the iron worker's hammer and saw, and the blacksmith's hammer and
pliers. A finished building asks only where its status bits 2, 6, and 7 are clear, as every handler does.

**The two tools.** Before it searches, `0x42be63` packs the two tool words into one register (`0x42bf5c`). In its way of making a worker
of a settler without a job, it needs the first word to be 0 or its stock to be above 0, and the same for the second (`0x42c4e1` to
`0x42c521`); with either stock 0 the way fails, the handler sets bit 2 of the status, and the retry scan clears it again so the building
asks again. The making takes one of each tool from the stock (`0x42c9a7` to `0x42c9d1`). Nothing is taken from a failed request.

## The jobs' start

**Status:** confirmed for the routines, the names are **inferred**.

The start routine of a job runs when the worker has stepped through the door (`Settler_PassDoor`, `0x43c96b`, the table at `0x43ca54`). With
byte 11 `0xfe` the worker goes into the storage as every job does. Otherwise it lets its node go and takes a state: the miner
`0x1d` (`0x43dae0`, set at `0x43dc62`), the smelter worker `0x1e` (`0x43d035`, `0x43d13c`), the toolmaker `0x28` (`0x43d511`, `0x43d5ec`), and the
weaponsmith `0x27` (`0x43d5fd`, `0x43d6d8`). The geologist's start (`0x43cc3f`) takes state `0x2a`. At the first entry the start routines also
write the building's flag request bytes and, for the miner, the digging byte of the mine's type and a status bit of the player. The
figure handlers add, for a byte below `0x80`, `0x1800` (miner), `0x1900` (smelter worker), `0x5800` (toolmaker), `0x5200` (weaponsmith), and
`0x3900` (geologist), and for a byte from `0x80` `0x2a80`, `0x2980`, `0x5880`, `0x5280`, and `0x4c80`.

## The castle's settlers

**Status:** confirmed.

The castle starts with a toolmaker (job 18), two geologists (job 20), and two miners (job 9) among its first settlers.
[Castle](castle.md) lists their job bytes 0x48, 0x50, and 0x24. A job byte is the job times 4, because the job lies in bits 2 to 6
of byte 0 ([Settlers](settlers.md)). The first settlers are the jobs' workers from the start. A waiting settler's turn in the castle (`Settler_WaitInStorage`,
`0x438eeb`) branches by job. Job 10 takes the entry that returns at once (`0x43910a`), where every other job but the knights stores its
slot in the castle's list of waiting settlers (`0x4390f3`). So a smelter worker in the castle is in no list, and no request takes him: a
smelter asks for its worker through the second way, which makes one of a settler without a job.

## In the engine

- `BuildingType.GraniteMine`, `CoalMine`, `IronMine`, `GoldMine`, `IronSmelter`, `GoldSmelter`, `Toolmaker`, and `Weaponsmith` name the
  types. `BuildingTables` gives them their codes and the evidence for their names, `ProgramTablesImporter` reads their size, needs, doors,
  order, steps, and workers, and `ObjectSprites` their objects. `BuildingPlacement.Types` lists them for the panel, the placement, and a layout.
- `BuildingSize.Mine` is the size of a mine; `BuildingSize.None` is the castle's and the empty node's. `BuildingPlacement` places a mine
  on the site 2 with the progress 1 and the object code 2, and a large type on the site 4.
- `WorkerRequest.SecondTool` is the second tool; `CastleRoster.RequestWorker` makes the worker only where the stock holds each tool.
- `Miner`, `SmelterWorker`, `Toolmaker`, `Weaponsmith`, and `Geologist` are jobs of the catalog; each job's rules run the start routine and
  give the worker his state's work: `MinerRules` state `0x1d` ([Mining](mining.md)), `SmelterWorkerRules` state `0x1e`
  ([Smelting](smelting.md)), `WeaponsmithRules` state `0x27` ([Weaponsmithing](weaponsmithing.md)), and `ToolmakerRules` state `0x28`
  ([Toolmaking](toolmaking.md)). **Not ported** (the miner, the toolmaker, and the weaponsmith): the flag's request bytes the start writes, the player statistic, and the figure frames of carried goods.
- `content/basic/rules/buildings.jsonc` states stand-in values for the basic set, and `content/basic/rules/jobs.jsonc` names its jobs. They
  are of the project's own making and differ from the program's. Its mine sites are drawn with the small scaffold, a **stand-in** for the
  original's scaffold object.
