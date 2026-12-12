# Computer build task

The build task of a computer player is the entry `0x469a7a`, slots 2, 6, 10, 11, and 14 of the executor's rotation
([Computer executor](computer-executor.md)). It weighs 25 needs, picks the largest, and places the goal's best site.

**Status:** the 25 need routines are **confirmed** against emulator recordings (`src/Application.Tests/computer-needs.txt`, 330
vectors, `needs` verb of `tools/GhidraDump/EmulateMapStart.java`). The entry, the can-build check, and the placement are read from
the program and **not yet ported**; their description below is **inferred** from the disassembly.

## The needs

Goal k (1 to 25) owns the need word at `+0x3d0 + 2 * (k - 1)` of the player block. Goals 1 to 23 are building types; goal 24 is
the geologist and goal 25 the flag. Each routine reads the player's per-type building and site counts (`+2 + 2t`, `+0x30 + 2t`),
the census arrays (ratios `+0x33c`, waiting `+0x366`, stock `+0x39c`), the goal timer `+0x400 + 2k`, and the goal's site list
(`+0x434 + 48 * goal`), and writes the word. All arithmetic is 16 bit with saturating steps.

| Goal | Routine | Goal | Routine | Goal | Routine |
|---|---|---|---|---|---|
| 25 | `0x470b74` | 7 | `0x471b35` | 15 | `0x47282a` |
| 24 | `0x4736a1` | 9 | `0x471dab` | 16 | `0x4728a5` |
| 1 | `0x470bee` | 10 | `0x471eaf` | 17 | `0x4729d0` |
| 2 | `0x47108c` | 11 | `0x4721b5` | 18 | `0x472b6f` |
| 3 | `0x471401` | 12 | `0x4722ea` | 19 | `0x472d0c` |
| 4 | `0x4714e2` | 13 | `0x472383` | 20 | `0x472f7c` |
| 5 | `0x471799` | 14 | `0x4724e1` | 21 | `0x473181` |
| 8 | `0x471c69` | 6 | `0x471a01` | 22, 23 | `0x4733ef`, `0x473504` |

Oddities the port keeps:

- The need words of goals 8 and 10 are the census's plank sum (`+0x3de`) and stone sum (`+0x3e2`): the build task zeroes them, the
  goals rewrite them, and the census adds to them.
- Goal 3 also writes the boat-builder-planks distribution word `+0x14a`.
- Goals 21 and 22 read `+0x1aa` (at least 8 and 0xa), a word the settings task `0x46d550` writes. Goal 11 is limited by the
  character word `+0x198`.
- `0x4740e4`, the list-top helper of goals 5 to 8, compares the first score of the list eight times and returns it with its low bit
  cleared. `0x47403d` averages the eight scores of a list (sum of the words at offsets 0, 6, ... 42, shifted right by 3).
- Where the list-sum words `+0x3e6` and `+0x3ea` are zero the task zeroes them instead of running goals 10 and 13.
- Need word 25 (`+0x400`) is not cleared per call and persists.

## The entry (inferred)

1. `0x46d652` decides whether a build is possible. With the word `+0x36c` zero it needs `+0x3bc` and `+0x390` non-zero and
   `+0x390 + +0x366` at least 3, otherwise `+0x366 + +0x390` at least 2. The sum of the site words `+0x32` to `+0x5e` must not
   exceed the least of `((+0x16 + 3) << 2)`, `(+0x3aa >> 2) + 6`, and `(+0x3ae >> 1) + 8`.
2. Possible: the needs 1 to 23 are zeroed. Without byte `+0x163` bit 6 (not restricted) all needs run in the order goal 25, 24, 1,
   2, 3, 4, 5, 8, 6, 7, 9, 11, 12, 14, 15, then 10, 13, 16 to 23. Restricted, only goal 2 (bit 3 and `+0x166` clear), goal 17
   (bit 4 and `+0x168` clear), and goal 4 (bit 5 and `+0x16a` clear) run (the emergency state's flags).
3. The largest need (the first of equals) names the goal; it must be at least the threshold word `+0x1b8`. The goal's timer is halved
   and the placement `0x46d832` runs.
4. Not possible: goal 25 runs, and where `+0x400` is non-zero the flag is placed; otherwise goal 24 runs and where `+0x3fe` is at
   least 10000 the geologist is sent; otherwise the survey runs.

## The placement `0x46d832` (inferred)

The goal picks a mode and a site-class mask (building goals: small or large site; flag: flag site; geologist: mine site). The best
entry of the goal's list is taken and evaluated until the site class fits the mask; a military building is skipped where player
byte 3 bit 0 is set (goals 11, 21, 22). The rescore table `0x4709c6` (jump table `0x4709e4`, one entry per goal) re-weighs the site.
After a building is placed the threshold `+0x1b8` rises by `0x3000 - 2 * min(owned nodes, 0xfff)`, saturating at `0xffff`
(`0x46def0`, `0x46df00`). The road search follows with the settings `+0x1ba` 0x46, `+0x19c` 0xc; where it fails the building is
removed. The threshold falls by `+0x28a` per decay call (`0x42a7ac`) and is reset at the end of executor state 1 (`0x474bb8`).

## The writer of player byte 3 bit 0

Not recovered. No instruction in `0x469000` to `0x475000` sets it; the writer lies elsewhere.
