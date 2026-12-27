# Distribution settings

This note covers the player's distribution settings: 14 words of the player block that give the rank base of a building's request for a
good, and nine words that weigh the tools the toolmaker makes. It covers their defaults, the routines that read them, and what the
original's panels write. Addresses and routine names are in the [Program index](program-index.md#simulation). The ranks the words start
come out as ranks of requests in [Materials for a building site](construction-materials.md), [Milling](milling.md),
[Pig farming](pig-farming.md), and [Grain split](grain-split.md); the buildings that read the other words are in
[Mining buildings](mining-buildings.md).

**Emulated.** The harness verb `construct:` (`tools/GhidraDump/emulate.py`) takes the click `w@OFFSET,VALUE`, which writes a player word as
the panels' click does. Two fixtures hold the result, and the engine matches both:

- `construction-materials.txt`, the scenario `two-sites-planks-setting`: the word at `+0x148` is written `0x7fee` before two sites stand, and
  their requests for planks rank by `0x7f` in place of `0xff`.
- `grain-split-settings.txt`: the words at `+0x158` and `+0x15a` are written `0x7fee` and `0xffdc` at the pass 700, the reverse of the
  defaults, and the castle's grain goes to the mill first.

## The words

**Status:** confirmed for the offsets, the defaults, and the handlers that read them. The names of the four mines are
**inferred** ([Mining buildings](mining-buildings.md#the-evidence-for-the-names)). Their order and the tools of the weights are confirmed
([Mining](mining.md#the-deposit-each-mine-digs), [Toolmaking](toolmaking.md#the-pick-of-the-tool)).

The player setup `0x42055e` calls four routines that store the defaults: `Player_SetDefaults1` (`0x445716`, four words), `Player_SetDefaults2`
(`0x445752`, five), `Player_SetDefaults3` (`0x44579c`, five), and `Player_SetDefaults4` (`0x4457e6`, nine). Each word is 16 bits. A
building's handler reads one of them, takes its high byte, and shifts it right by the goods the building holds. That is the rank of the
building's request, as in [Milling](milling.md#the-rank-of-the-request-for-grain). The words are in the player block at the offsets
below, from the player pointer; the tool weights lie below the pointer.

| Offset | Setting (stable name) | Default | Read by | Request the rank goes to |
| --- | --- | --- | --- | --- |
| `+0x140` | granite-mine-food | `0x332c` | `Building_HandleGraniteMine`, `0x42db65` | the first request word's rank, `+0x43` of the flag |
| `+0x142` | coal-mine-food | `0xb31a` | `Building_HandleCoalMine`, `0x42dc43` | the same |
| `+0x144` | iron-mine-food | `0xb31a` | `Building_HandleIronMine`, `0x42dd21` | the same |
| `+0x146` | gold-mine-food | `0xffdc` | `Building_HandleGoldMine`, `0x42ddff` | the same |
| `+0x148` | construction-planks | `0xffdc` | `Building_HandleConstruction`, `0x42d786` | the planks request of a site |
| `+0x14a` | boat-builder-planks | `0x0ccb` | the handler of the type 3, `0x42e4f3` | the first request word's rank |
| `+0x14c` | toolmaker-planks | `0x4cc2` | `Building_HandleToolmaker`, `0x42e5ec` | the first request word's rank |
| `+0x14e` | toolmaker-iron | `0xb31a` | `Building_HandleToolmaker`, `0x42e65d` | the second request word's rank, `+0x45` |
| `+0x150` | weaponsmith-iron | `0xffdc` | `Building_HandleWeaponsmith`, `0x42e7b0` | the second request word's rank |
| `+0x152` | iron-smelter-coal | `0x7fee` | `Building_HandleIronSmelter`, `0x42dee1` | the first request word's rank |
| `+0x154` | gold-smelter-coal | `0xffdc` | `Building_HandleGoldSmelter`, `0x42e026` | the same |
| `+0x156` | weaponsmith-coal | `0xccb0` | `Building_HandleWeaponsmith`, `0x42e73f` | the first request word's rank |
| `+0x158` | pig-farm-grain | `0xffdc` | `Building_HandlePigFarm`, `0x42e184` | the first request word's rank |
| `+0x15a` | mill-grain | `0x7fee` | `Building_HandleMill`, `0x42e34f` | the first request word's rank |
| `-0x80` | shovel-weight | `0x2661` | the panel only (below) | not read by a fixed displacement |
| `-0x7e` | hammer-weight | `0xffdc` | the same | the same |
| `-0x7c` | fishing-rod-weight | `0x332c` | the same | the same |
| `-0x7a` | butcher-knife-weight | `0x1996` | the same | the same |
| `-0x78` | scythe-weight | `0x332c` | the same | the same |
| `-0x76` | hatchet-weight | `0x6658` | the same | the same |
| `-0x74` | saw-weight | `0x7fee` | the same | the same |
| `-0x72` | pickaxe-weight | `0xb31a` | the same | the same |
| `-0x70` | pliers-weight | `0x1996` | the same | the same |

- The type 3 is the building whose handler asks for a settler of job 17 with the hammer (`0x22`). The engine ports the handler's rank
  from this word (`BoatBuilderRules.Turn`, [The boat builder](boat-builder.md#in-the-engine)). The manual's distribution menus offer
  planks to a boat builder (`docs/manual-rules.md`, pages 81 to 82 of `THE SETTLERS - Manual-EN.pdf`), so the name of the word is
  **inferred**.
- A search of the whole program for an access to `+0x140` to `+0x15a` by a fixed displacement finds the stores of the four setup routines,
  the 14 reads above, and the reads of the panels' drawing (below). The reads of `+0x152` to `+0x156` are the smelters' (`0x42dee1`, `0x42e026`,
  [Smelting](smelting.md#the-handler)) and the weaponsmith's (`0x42e73f`), as the [grain note](grain-split.md#no-separate-split-of-grain) states.
- The smelters and the toolmaker also set the rank of the second request word (`+0x45`): the smelters' fixed `0xff` shifted like the other
  words (the ore), the toolmaker's and the weaponsmith's from the iron words.
- The tool weights have no read through a fixed displacement. The toolmaker's work reads them by an index ([Toolmaking](toolmaking.md#the-pick-of-the-tool)).
- The weight `-0x80 + 2k` weighs the tool of the good `16 + k` (the shovel to the pliers, [Goods](goods.md)): the toolmaker's pick walks
  the words from `-0x80` and counts the goods up from 16 ([Toolmaking](toolmaking.md#the-pick-of-the-tool)). The toolmaker's pick confirms this order. The panel draws the weights in a different order (below), and the defaults agree with the
  manual's statement that a default game makes many hammers and pickaxes and few of the others (`docs/manual-rules.md`, PDF pages 89 to 90).

## What the panels write

**Status:** confirmed.

The original shows the settings on four panels, each a column of bars. The routines that draw them read the words and draw each as a bar
through one routine, `0x455861`, which divides the word by `0x51e` (1310) and draws that many cells. So a word of `0xffdc` (65500) is 50
cells, the longest bar. The four panels are:

- the food to the four mines (`0x454cce`, `+0x140` to `+0x146`);
- the planks to a site, the boat builder, and the toolmaker, and the iron to the toolmaker and the weaponsmith (`0x454dcc`, `+0x148` to
  `+0x150`);
- the coal to the two smelters and the weaponsmith, and the grain to the pig farm and the mill (`0x454ee9`, `+0x152` to `+0x15a`);
- the nine tools (`0x4551d5`, `-0x80` to `-0x70`, drawn in the order of the offsets `-0x80`, `-0x7e`, `-0x76`, `-0x74`, `-0x78`, `-0x72`,
  `-0x70`, `-0x7a`, `-0x7c`).

The panels' drawing writes nothing. The click handlers write. A click on a bar picks the word by the zone of the click (`0x448daa` to
`0x448f2d` for the first three panels, `0x448abe` to `0x448b33` for the tools). It takes the click's position within the bar, less the
bar's left edge (7 cells for the first three panels, `0x27` for the tools), holds it to 0 to 50 (`0x32`), multiplies it by `0x51e`, and
stores the product as the word (`0x448f55`, `0x448b65`). So a panel writes only the multiples of 1310 from 0 to 65500, a step of the bar.
A default that is no multiple (`0x2661`, `0x0ccb`) stays as it is until a click writes the word. The original has no other write of these
words by a fixed displacement.

## In the engine

- `DistributionSetting` (`src/Domain/Goods/`) names each of the 23 settings and holds the offset of its word. `DistributionSettings` holds each
  player's words, starting from `RuleTables.DistributionDefaults`, and `Rank` is the high byte. Each player has its own
  (`PlayerBlocks.Distribution`); `Game.SettingsOf` reads a player's and `Game.Settings` player 0's. Each rule below reads the
  words of its building's player.
- The History Edition source reads the defaults from the four setup routines (`ProgramTablesImporter.DistributionDefaults`). The basic set
  states its own in `content/basic/rules/goods.jsonc` under `settings`, a **stand-in** for each word (ADR 0018).
- `SitePass` reads the plank setting, `MillerRules` the mill's, and `PigFarmerRules` the pig farm's. `MinerRules` reads
  the four mines' food settings ([Mining](mining.md)), and `SmelterWorkerRules` the two smelters' coal settings
  ([Smelting](smelting.md)). `ToolmakerRules` reads the toolmaker's plank and iron settings and the nine tool weights
  ([Toolmaking](toolmaking.md)). `WeaponsmithRules` reads the weaponsmith's coal and iron settings
  ([Weaponsmithing](weaponsmithing.md)). `BoatBuilderRules` reads the boat builder's plank setting ([The boat
  builder](boat-builder.md)). Each reads through `DistributionSettings`.
- `CommandKind.SetSetting` (8) takes a `Command.Setting` and a `Command.Value`, the step of the bar, 0 to 50 (`SetSettingHandler`). It aims
  at no node, so the map does not bound its `X` and `Y`. It sets the words of the command's player. A command with no setting, with a name that is no setting's, or with a step out of
  range changes nothing. Two commands of a tick both apply, in the order of the setting's name and then the step (`CommandQueue`). A command
  may carry `Command.Word`, an exact word 0 to 65535, in place of the step. The computer player's settings task sends its words so
  ([Computer settings](computer-settings.md#the-distribution-half)).
- The digest mixes each applied setting command, and each setting whose word differs from the content set's default, so a game that changes
  no setting keeps the digest it had. The history records the change as a `setting-set` event of the castle, with the setting's name and
  its new word. A setting changed before the castle stands, or after it fell, is applied and digested but leaves no event, since the history has no
  castle to hold it. The play script's `set-setting`, `expect setting:<name>`, and `expect flag-rank:<column>,<row>` and the game view's Settings
  list ([Controls](../controls.md#settings)) name the settings.
- **Stand-in:** the command takes the step of the bar, not the word. The panels' clicks are the original's only writes, and they write
  multiples of 1310.
