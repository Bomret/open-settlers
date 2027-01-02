# Gold and morale

This note records what a military building does with gold, how a player's knights are counted and weighed, and how the phase routine forms
a player's morale, gold total, and strength from them. Addresses and routine names are in the [Program index](program-index.md#simulation).
The buildings that ask for knights are in [Military buildings](military-buildings.md). The castle's own handler is in
[Military settings](military-settings.md).

**Emulated.** The gold request, its capacity, the knights' counts, and the morale words were emulated (`src/Adapters.Tests/Military/military-gold.txt`,
the verb `gold:`; `src/Domain.Tests/Military/morale-formula.txt`, the verb `morale:` of `tools/GhidraDump/emulate.py`, ADR 0008). The verb `gold:`
runs the original's passes over a castle and a military building and lists the words of the players' blocks. The verb `morale:` runs the
routine `0x42b1ce` alone on words it writes into a player's block. The verb `knights:` is `gold:` without the phase routine, so only the
knights' own routines draw from the generator: it records a promotion's effect on the strength and the counts (`knights-promotion` of
`military-gold.txt`). The verbs have no input that the program does not give itself, except the share word, which the setup of `gold:` and
`knights:` lacks (below).

## What a military building holds

**Status:** confirmed. The names are **inferred** (INV-0006): the program holds no text for them.

The handler of each military type (`Building_HandleGuardHut` at `0x42ef4c`, `Building_HandleWatchtower` at `0x42efd0`, and
`Building_HandleLargeCastle` at `0x42f054`) loads, at the gold-request sites `0x42efa9`, `0x42f02d`, and `0x42f0b1` inside them, with its table of the room for knights, one more number into the
scratch word of the shared tail (`0x42f0d5`): 2 for the guard hut, 4 for the watchtower, and 8 for the large castle. The word is the number
of pieces of gold the building holds, its **gold room**. It is no smaller room for knights: the manual (`THE SETTLERS - Manual-EN.pdf`, page
79) names the same 2, 4, and 8 for the gold a building keeps. The engine holds it as a fact of the type's catalog entry
(`BuildingEntry.GoldRoom`, INV-0014): the History Edition's importer reads the number from the handler's instruction that loads it, and the
basic set states `goldRoom` for each type with a `knightRoom`, one to fifteen, and refuses the key on any other type.

A building keeps its gold in byte 9 of its item, the high fill byte: the high nibble is the gold inside, the low nibble the gold on its way.
The castle's hand-out (`0x42a0ad`) adds one to the byte as it hands a piece of gold out, so the piece counts on its way; the carrier's
handover at the building's door moves one from the low nibble to the high nibble (`0x43c4ea`, [Goods](goods.md)).

## The request for gold

**Status:** confirmed, **emulated**.

The first knight that enters a military building (`0x43d6e9`, where bit 4 of the building's status is clear) writes the request words of the
building's flag: the first word asks for no class, and the second asks for the class bit `0x08`, the class of gold, both with rank 0. The
class table of the goods (`0x464117`) gives gold (good 15) that class in the second word.

The tail of the military handler (`0x42f33c`) runs after its part for the knights, whatever that part did. Where bit 6 of the building's status
is set (the worker inside, which a military building sets when its first knight reaches its door) it does three things:

- It adds the gold inside (the high nibble of byte 9) to the player's sum of the gold the buildings hold (`+0x17c`), and the building's gold
  room to the player's sum of the room (`+0x178`).
- It adds the gold inside and the gold on the way. Where that sum has reached the room, it writes rank 0 into the second request word of the
  flag.
- Where the sum is below the room, it writes the rank of the request: the byte `0xfe` shifted right by the sum, plus one, without bit 0. The rank
  is `0xfe` for no gold, `0x80` for one, `0x40` for two, and so on, so a building with less gold ranks above one with more.

The request is served as the other requests of the flags are: the castle's hand-out of the phase routine (`0x42965c`, [Construction
materials](construction-materials.md)) searches the flags for the class of gold, hands out one piece to the flag whose second request word
ranks highest above `0xf`, and sets that word's rank to 0 until the next tail writes it again. The castle's keeper carries the
piece out, and the carriers bring it to the building. In `gold-total-zero` the castle hands the first piece out at the pass 427, the keeper has
laid it at 462, and it is in the watchtower at 813.

**In the engine:** `CastleRoster.HandleGold` is the tail's part and `KnightRules.AskForGold` the first entry's write. A set whose catalog gives
gold no request class asks for none. A handed-out piece goes through the castle's outstanding slots as every good does
([Storehouse](storehouse.md#the-outstanding-slots)). `MilitaryGoldTests` runs the hand-out: the castle's keeper, its stock of gold, its
outstanding slots, and the building match the original's to the end of each game.

## The knights' counts and their weight

**Status:** confirmed, **emulated** (the words `w` and `k0` to `k4` of `military-gold.txt`).

A player's block counts its knights by level in five words (`-0xe`, `-0xc`, `-0xa`, `-8`, `-6`) and holds their **strength** in the dword
`+0x11a`: a knight weighs 2 to the power of its level. A knight's creation adds one to the count of its level and the weight to the strength; a
promotion from level L to L+1 moves one from the count of L to the count of L+1 and adds 2 to the power L to the strength (the routines of
the castle's idle knights, `0x439192`, `0x439272`, `0x439352`, `0x439432`, and of the knights inside a building, `0x4396b0`, `0x43975d`,
`0x43980a`, `0x4398b7`). Creations count at `Player_MakeSettlers` (`0x428cc7`), at the castle's first settlers (`0x44302e`, `0x443077`,
`0x4430c0`), where a request or the castle's handler makes a waiting jobless settler a knight (`0x42c893`, `0x42e9dc`), and at the mission
start's placement (`0x41f485`). The knights' promotion is otherwise as [Military buildings](military-buildings.md#the-knights-inside)
describes it.

A knight's loss. Two places subtract a knight's weight from the player's strength (`+0x11a`): `0x431fcd` and `0x461bdf`. The first
is the fight's resolution: it lowers the strength by the loser's weight and the count word of the loser's level by one (`0x431fe7`), as
[The fight](military-fight.md#the-resolution-who-wins) records (emulated, ported in `FightBehavior.Resolve`). The second is the castle branch of
`Building_Remove` (the loop of `0x461b22` to `0x461c3e`, as [The capture](military-fight.md#the-capture) reads it): the take-down of a hut loses no
knight. The castle's take-down is ported (`Removal.TakeDown`, `FightBehavior.CaptureCastle`) and replays in `CaptureEmulatorTests`.

## The morale step

**Status:** confirmed for the routine, **emulated** (`morale-formula.txt`, 24 runs of `0x42b1ce`, and the words of `military-gold.txt`).

The phase routine (`0x42965c`, at the last phase of each cycle, before the settler cap and the hand-out) calls `0x42b18d`, which calls the
player routine `0x42b1ce` for each of the four player blocks. The routine reads two sums that the handlers wrote since the last step: the
gold the military buildings hold (`+0x17c`) and the gold the storages hold (`+0x180`). The tail of
every storage's handler (`0x42edb9`) adds the item's gold word `+0x22`, for the castle (`0x42e7e0`) and a storehouse (`0x42ecc7`). The routine writes three words and clears the sums and the room (`+0x178`):

- **The gold total** (`+0x188`): the two sums added, capped at `0xffff`. Gold on its way to a building is in neither sum, so it counts for
  nothing until it is inside.
- **The morale** (`+0x184`): the base `0x400` plus the player's share of the gold of the whole game. The game's gold is the total of
  resource 1 (state `+0x4c`, which the map generator counts and every lost piece of gold lowers, below). The routine halves the player's gold
  and the total together until the total fits a word, keeps the gold below the total, takes the fraction of the two as a 16-bit number, and
  multiplies it by the state's share word (`+0x5a`) and takes the high word of the product, which it adds to the base. With a total of 0
  the morale is `0x1000`, whatever the player holds. The player's adjustment (`+0x15e`) then moves it: a positive adjustment adds that many
  1024ths (up to `0xffff`), a negative one takes `0x3ff` off, and a morale that would fall below that is 1.
- **The strength ratio** (`+0x186`): the player's strength, weighed by its morale (the morale divided by 32), against the sum of the other three
  players' strengths, as a 16-bit fraction. A player with no strength has 0, a player against no strength has 0, and a player ahead has `0xffff`
  (the routine reads the sign of the 16-bit difference, so a gap of `0x8000` or more also reads as ahead).

The state's share word is set once at the game's start (`0x421cdc`): `0x2800` for each player in the game, counted from four bytes of the state
(`+0x1d6`, `+0x1da`, `+0x1de`, `+0x1e2`), the start bytes of the four players. It counts only the players in the game: a mission's second
party is not one, because the record of training mission 6 gives player 1 a start byte of 0 ([New settlers](new-settlers.md#the-cap)).
So a game of player 0 and mission 6's second party has the share `0x2800`, confirmed (the engine's `PlayerBlocks.Share`). The verb's
setup lacks the word and the scenarios write it (the click `z@`). A world that replays such a scenario states the same word in its setup
(`GameStart.MoraleShare`). Its player is out of the game ([The emergency program](emergency-program.md)) and counts in no share.

**Edges.** The emulated cases are: castle gold only, gold in buildings, no gold, no castle (the second party, whose block holds no gold and a
morale of `0x400`), a total of 0, and the morale after a building holding gold burns. A knight count alone makes strength.

**In the engine:** `Morale` (`src/Domain/Military/Morale.cs`) holds the arithmetic, `PlayerBlocks.StepMorale` runs it for the four players at the phase
`MainPass` calls the routine, and the readouts (`morale`, `gold-total`, and `strength` of the game view, each building's `gold` and
`gold-coming`) name the words. The engine's morale adjustment (the word `+0x15e`, `PlayerBlocks.MoraleAdjustment`) is 0 until a castle falls: the capture of a castle
raises the conqueror's by 1 and the take-down lowers the owner's by 1 where the castle's byte 5 bit 6 is set ([The capture](military-fight.md#the-capture)), both ported.
The statistics scale the strength by the morale ([Statistics](statistics.md#the-shares)).

## The gold a building loses

**Status:** confirmed, **emulated** (`gold-burns` of `military-gold.txt`).

When a military building is taken down (`0x4617fd`), the routine subtracts the high nibble of the building's byte 9 from the total of resource 1
(`0x46199c`), before it clears the fill: the gold inside is lost with the building, and the game's gold falls by it. The gold on its way is counted
back where it is lost on a road or a flag (`0x462c8d`, [Removal](removal.md#a-good-that-is-lost)). The next morale step reads the lower total.
