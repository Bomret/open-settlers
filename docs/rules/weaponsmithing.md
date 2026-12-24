# Weaponsmithing

This note records the work of the weaponsmith (building type `0x14`, worker job 19): his building's two requests and their ranks, the start
routine of the worker, his work state `0x27`, the alternation between the two weapons, and the step out with the weapon. The building type, its
size, materials, and the worker's request are in [Mining buildings](mining-buildings.md). The ranks' words are in
[Distribution settings](distribution.md). The goods and their classes are in [Food buildings](food-buildings.md#the-goods). Addresses and routine
names are in the [Program index](program-index.md#simulation). The structure is the smelters' ([Smelting](smelting.md)).

**Emulated.** The weaponsmith was run in the emulator (`tools/GhidraDump/emulate.py`, the verbs `goods` and `remove`, with the building of type
`0x14` taken as a large building with a flag pointer) and compared with the engine: `src/Adapters.Tests/Jobs/weaponsmith-walks.txt`
(`WeaponsmithWalkTests`) and `src/Adapters.Tests/Buildings/weaponsmith-removals.txt` (`WeaponsmithRemovalTests`). The walk scenarios lay two coals and two
irons, one coal, and one iron on the castle's flag. The removal scenarios take the building down with the worker waiting, with a coal or an iron
on its way, with a coal held, at work, out with the sword, and at the shield. The tests that need no install are in `WeaponsmithTests`.

## The two requests

**Status:** confirmed.

The weaponsmith's flag asks for two goods at once, one in each of its two request words ([Construction materials](construction-materials.md)).

| First word: coal | Second word: iron |
| --- | --- |
| class 2, rank from player word `+0x156` (`0x42e73f`) | class 2, rank from player word `+0x150` (`0x42e7b0`) |

- Coal is good 13 and iron good 12. The classes are the table `Good_DestinationClasses` (`0x464117`): coal is class 2 of the first word and iron
  class 2 of the second. The start routine writes the class bytes `4` and `4` (class 2 in each word) with the ranks 0 (`0x43d6ba` to `0x43d6d5`).
- The building counts the coal it holds in its fill byte 8 and the iron in its fill byte 9. In each byte the high nibble counts the goods on site
  and the low nibble those on their way, as for the smelters. The two counts are kept apart.
- **The ranks.** `Building_HandleWeaponsmith` (`0x42e68c`) asks for a settler of job 19 with the hammer and the pliers
  ([Mining buildings](mining-buildings.md#the-workers-and-their-tools)); with the worker inside (status bit 6), or on the turn of a request that found none or made the worker, it keeps
  the ranks through the flag pointer at `+0xe`. Where the coal held (both nibbles of byte 8) is below 8, the rank of the first request word
  (flag `+0x43`) is the high byte of the player word at `+0x156` shifted right by that count, else 0. The iron is counted the same way in byte 9: the
  rank of the second word (flag `+0x45`) is the high byte of the word at `+0x150` shifted right by the iron held, or 0 at 8 or more. The two words are
  the distribution settings `weaponsmith-coal` and `weaponsmith-iron` (the program's start values `0xccb0` and `0xffdc`). The read of `+0x150` at
  `0x42e7b0` is verified: it is the iron, the second word.
- **The turn of the request.** The handler tests bit 6 of its scratch word after the request (`0x42e6f2`). The bit is set after a request that failed
  and after one that made the worker of a settler without a job ([The builder](construction.md#what-a-request-leaves)). The class bytes are 0 until
  the worker's start, so no good is sent for these ranks. **Emulated:** `builder-weaponsmith` of
  `src/Adapters.Tests/Buildings/construction-mining.txt`: from the pass 4190 on the coal's rank is `0xcc`, the iron's is `0xff`, and both classes are 0.

## The worker's start

**Status:** confirmed. The names are **inferred**.

The start routine of job 19 (`0x43d5fd`) runs when the settler has stepped through the door. With byte 11 `0xfe` he goes into the storage.
Otherwise his node is let go (its settler word is cleared), and where his byte 11 is not 0 (the first entry, not the return after a step out)
the flag's class bytes become the two above with the ranks 0. His byte 11 becomes 0 and his state `0x27` (`0x43d6d8`).

## The work, state 0x27

**Status:** confirmed.

State `0x27` (`0x4330be`) works in strokes. The settler's byte 11 is 0 while he waits and counts the strokes, 1 to 6, while he works. The bit 3 of
the building's status byte (byte 5) is the alternation.

- **Waiting, the first of a pair (bit 3 clear).** With no coal on site (the high nibble of the building's byte 8 is 0) or no iron on site (the high
  nibble of byte 9) he changes nothing. With both he takes one of each (each high nibble falls by one) and starts to work.
- **Waiting, the second of a pair (bit 3 set).** He takes nothing and starts to work at once.
- **Starting to work.** He sets bit 4 of the building's status, byte 11 to 1, the frame to `0x8f`, the timer to `0x23f`, the stamp to the clock, and
  claims his node.
- **Working.** The time since the stamp comes off the timer. Where the timer has run out, the strokes follow one after the other
  (`0x4331e6`): byte 11 rises by one; at 7 the work is over; else `0x240` is added to the timer, and the next stroke follows at once where that sum
  does not carry. So he works seven strokes of `0x240` clock units, the first of `0x23f`.
- **The end (`0x433202`).** Bit 4 of the building's status is cleared, his node is let go, and the bit 3 flips (`0x433273`). Where it was clear the
  weapon is good 25, where it was set good 26. Byte 11 becomes the good, the word at 12 becomes 0, byte 15 becomes `0xd`, and he goes on at
  `0x43e1d0` ([Sawmilling](sawmilling.md#the-step-out-and-the-plank)): in state `0xb` he steps onto the flag, lays the weapon on it (state `0xd`), and goes back in.
  At his next start his byte 11 is 0, so the flag's requests stay as they are.

So one coal and one iron make **a pair**: a weapon of good 25, then one of good 26, the second with nothing taken. The emulator's runs show it:
with two coals and two irons on the flag the castle's swords and shields each rise by 2, in the order sword, shield, sword, shield.

**Which is which.** Good 25 is drawn as a blade with a yellow hilt ([Food buildings](food-buildings.md#the-goods)), so it is the sword: the first of
a pair. Good 26 is the shield by elimination, the other weapon of the manual's weapon smith and the other good a new knight takes
([New settlers](new-settlers.md)). No sprite of good 26 was observed.

## In the engine

- `WeaponsmithRules` is the rules module of the weaponsmith: `Turn` keeps the two ranks, `Start` is the start routine, and the activity
  `MakesWeapons` is state `0x27` (`Stroke` is byte 11: 0 waits, 1 to 6 work with the node held). `EventType.MakesWeapons` is its event.
- `Building.SecondOfPair` is the alternation, bit 3 of the status byte, so it is part of the game state: the digest and the
  exporters carry it, and a removal clears it (`0x4617fd` clears bits 3 and 4).
- `TwoInputRequest` is the request of the two inputs ([Smelting](smelting.md#in-the-engine)): coal in the first word from `DistributionSetting.WeaponsmithCoal`,
  iron in the second from `DistributionSetting.WeaponsmithIron`.
- The sword and the shield reach the castle's stock, where the existing knight rule takes them ([New settlers](new-settlers.md),
  `CastleRoster.RequestKnight`): a military building that waits for a knight gets one once a sword and a shield are there.
- `Turn` keeps the ranks also while the worker is on the way (`FoodHutRequest.KeepsRankSinceRequest`), as the smelters' does
  ([Smelting](smelting.md#in-the-engine)). **Not ported:** a request that a waiting weaponsmith answers leaves the bit clear, so the program writes no
  rank on that turn, and the engine writes both. **Inferred** as unobservable: no class is asked before the start, which sets both ranks to 0.
- **Not ported:** the player's count of goods made, which the step out raises.
- The basic set asks coal in class 7 of the first word and iron in class 2 of the second word (**stand-ins**, `content/basic/rules/goods.jsonc`),
  with a step for each in the three distribution orders; its weapon pair follows the same alternation.
