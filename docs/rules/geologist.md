# The geologist

The rules of the geologist (job 20): how a player sends him, how he searches, tests, and signs the mountain, and how he goes home.
Addresses refer to the reference build (`docs/rules/AGENTS.md`).

## Sending

**Status:** confirmed, emulated (`EmulateMapStart.java`, verb `remove`, click `g@x,y`, from `0x447d21`).

The player's click in the geologist mode runs from `0x447d21`: it reads the flag item of the node under the cursor (the node's link word
times 0x46 into the flag table) and calls the request `0x42bdab`. That loads job 20, the tool word `0x22` (the hammer, good 17, as the
builder's) and no second tool (`0x42bdd6`), and enters the worker request `Building_RequestWorker` at its second entry `0x42be14`, which
skips the lookup of a building's flag. The sound request after it is 2 for a sent geologist and 4 for a refusal.

The request takes the castle's waiting geologist, or makes one of a settler without a job and a hammer ([The worker
request](construction.md#the-worker-request)). Where the job is 20 the settler leaves the castle in state 15 with the mode 6 (the others
have `0xff`) and the target the flag's slot (`0x42c8c4`).

**Emulated** (seed 1234,5678,9ABC, castle 15,5, flags 14,6, 18,6, 15,9 and the castle's flag 16,6, roads from 16,6 west and east): a click on
the flag 14,6 sends a geologist (sound 2); a click on the mountain node 13,5 with no flag is refused (4); a click on the flag 15,9 that no road
reaches is refused (4); a click on the castle's own flag sends one (2). A third request on the flag 18,6 is refused at the passes 41 and 42
and sent at the pass 300 (the cause of the refusal, the manual's gap of two seconds or the jobless settlers not yet waiting, is **open**).

**Emulated, byte for byte** (`geologist-walks.txt`, the same game): a click on a flag the land roads reach sends a geologist at the pass of the click.
The castle's list names one geologist per turn (`CastleRoster.CastleJobs`, slot 17), and the first click takes him with no tool, so the stock of
hammers stays as it was (scenarios `refusals-and-flags`, `refusal-when-none-is-left`). A second click at the same pass finds the list empty and makes
a geologist of a jobless settler (slot 3) and a hammer: with a hammer in stock it sends him (`refusals-and-flags`, the clicks `g@16,6` and `g@18,6` at
the pass 500), and with the stock at 0 it is refused (4) (`refusal-when-none-is-left`, after `k@17,0` took the hammers down to 0). A refusal leaves
only the route counter of the castle's flag item changed. A
click on a node with no flag (13,5), a road node, or an empty node is refused. A click on a **building's** node is the exception: the castle's node
15,5 sends a geologist, since the request reads the node's link word as a flag slot and the castle's building slot is the castle flag's slot. The
engine refuses every node that holds no flag of the player's and does not port that reading of a building's link (it needs a building's link word
and a flag slot to be the same number by chance).

## Search

**Status:** confirmed for state `0x2a`; the arrival at the flag is emulated.

At the flag (arrival with mode 6, `0x4398ea` to `0x43b3f2`) the geologist takes state `0x2a`, timer 0, on the flag's node. State `0x2a`
(`0x432a3d`) reads no timer. Each turn it draws up to eight times (`0x44257a`) a node of the spiral entries 1 to 64 around his node (the
draw's bits 2 to 7 plus the first entry). A drawn node that holds an object of the codes `0x70` to `0x78` (a sign) counts one of two; the
second ends the search. A node with no object whose tile, or the tile north-west of it, has a triangle of the terrain codes 11 to 14
(mountain) ends it with a hit; any other node uses up the draw. A hit sets the free walk's vector to the spiral's offset, the way back to
its negation (bytes 13 and 14), and state `0x10`. Two signs or eight draws without a hit send him home: state 2, mode `0xfe`, target 0.

The view pass (`0x42f4f1`) gives a settler in view his turn before it builds his draw record. State `0x2a` always ends in one turn.
So a geologist in view spends at most one pass in that state ([Settlers](settlers.md#the-pass)).

**Inferred:** the original never draws him standing on his flag. This holds only where he reaches the flag in his slice turn, before the
view pass. Where he reaches it in the view pass's own turn, he is still in state `0x2a` at the start of the next pass.
The original may draw him in that pass. The program does not show it. A `draw:` recording of a geologist at his flag would settle it
(issue #566 defers it).

## The test

**Status:** confirmed for states `0x2b` (`0x4328a9`) and the arrival (`0x43848f`).

At the end of the walk out, where an object now stands on the node, he turns back at once; else he waits `0x30f` units (frame `0x8d`, state
`0x2b`). When the timer runs out he reads the deposit byte of the node (the byte the road link and the lake detail share). A node with an object
turns him back. A byte of 0 puts the sign `0x78` (nothing found) and turns him back. Any other byte puts the sign `0x6e` plus twice the type
(bits 5 to 7) plus one where the amount (bits 0 to 4) is below 12: the codes `0x70` to `0x77`, the even code the larger amount. He shows frame
`0x8e`, reports the find, waits `0x40` units more (he turns back at once where that does not wrap the timer), and walks back (byte 13 `0x80`).

Each deposit type 1 to 4 stands for a good: gold ore, iron ore, coal, and stone. The miner's output table at `0x434941` gives it
([Mining](mining.md#the-deposit-each-mine-digs)). This note names the types by number.

The report (`Msg_Post`, `0x431c31`) is posted with the message kind `0xc` plus the type less one only where no object within the spiral entries
1 to 60 around the node has the code of the sign but for its lowest bit. The engine records the find in the settler's history and posts no message.

## Return

At the flag on the way back (`0x43848f`) he searches again where the node holds the object 1 and the owner bits of the node equal his player's
low bits; else he takes state `0x19`, mode 0 (a walk home). So a flag taken down sends him home when he comes back to it. The signs are cleared by the object pass
(`MapObject.FirstDecayingCode`); the program's class table gives them class 0, so a flag or a building takes the node over them.

## In the engine

`CommandKind.SendGeologist`, `SendGeologistHandler`, `CastleRoster.RequestGeologist`, `GeologistRules`, `MapObject.SignOf`, `ToFlag`, `ToDeposit`,
`LooksForDeposit`, `TestsGround`. **Not ported:** the message panel and its sound, and the reading of a building's link word as a flag slot. **Emulated:** the walks, tests, signs, the
signs fading and giving way to a flag, the walk home, and a flag taken down while he walks out or works (`geologist-walks.txt`,
`GeologistWalkTests`): the removal click on his flag sends him home at once (state 2, mode `0xfe`) while he walks out to it, and leaves him as he
is while he works, so he walks home from the node, where he reaches the flag's node, as [Return](#return) states.

`LooksForDeposit` is not drawn. It takes the game view's every-pass turn (`LooksForDeposit.TakesEveryPassTurn`), as the castle's settler
does. So in the game view he spends at most one pass in the search. **Departure from the engine:** the engine gives that turn to every
geologist in the search, in view or not; the original gives it only to one in view ([Settlers](settlers.md#the-pass)).
`GeologistTests` holds the one pass, on his arrival and on his return from a tested node.
