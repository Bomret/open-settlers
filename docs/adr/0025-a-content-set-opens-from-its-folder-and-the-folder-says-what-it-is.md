# 25. A content set opens from its folder, and the folder says what it is

**Status:** Accepted

**Amended by:** [ADR 0029](0029-the-game-shows-the-original-s-interface-and-opens-on-its-start-menu.md)

Amends [ADR 0015](0015-the-repository-ships-content-sets.md) and
[ADR 0018](0018-a-content-set-carries-its-own-rules-and-one-flag-picks-it.md).

Modders are to bring content sets of their own, and a contributor runs the engine on the install, on the basic set,
and on test sets. A run therefore opens a content set from any folder. The launch flag `--content <folder>` names it
and replaces `--content-set` and `--game`; every mode that opens content requires it. A relative path resolves
against the process working directory, as every path a user types does. Godot sets that directory to the folder its
`--path` names.

The folder says what it is through a marker, and each source recognizes its own. The History Edition source opens a
folder that holds `Siedler1.exe` in any letter case. The Open Settlers source opens a folder that holds a content
descriptor, `content.json`, whose content format and format version it reads. The launch opens the one source whose
marker matches. A folder that is missing, matches no marker, matches both, or holds a descriptor of a format version
the engine does not read is no usable content and exits 2. Nothing falls back to another set. The asset browser and
the asset check read only the install; a content-format folder there is a bad argument and exits 4.

The content format is the contract a modder targets, written in `docs/content-format.md`. Both sources stay: the
original's formats belong to the install alone.

## Considered options

The decision weighed these options:

- Pack custom content in the History Edition's formats, so one importer reads every set. The rules live in the
  tables of `Siedler1.exe`, the formats cap goods at 26 with numeric codes, and the images are 8-bit indexed (ADR
  0014, ADR 0018, ADR 0020). A pack could neither add an entry nor ship without a program shaped like the original's.
  Rejected.
- Keep a type flag beside the folder path. The type is always stated. It brings back two flags and combinations that
  disagree, which ADR 0018 removed.
- Default to the folder `SIEDLER_DIR` names when no `--content` is given. No caller changes. A launch would depend on
  the environment, and a missing flag would not show.
- Read the descriptor in the launch code. One place decides. The launch would read a format of the Open Settlers
  source, against ADR 0017.
- Keep the retired flags as aliases. Stale scripts would keep running, and the aliases would need tests and a removal.
- Convert an install to the content format offline, so the engine runs on one importer. It writes the original's
  values to disk (ADR 0001) and risks losing rule detail in the conversion.

## Consequences

The decision has these consequences:

- `--content-set`, `--game`, and `--graphics` are unknown flags. The engine does not read `SIEDLER_DIR`; the mise tasks
  of the asset check and the asset browser pass it as `--content`, and every other caller names its folder.
- `--play` resolves a relative script path against the working directory as well. `play-out` stays under the project
  folder.
- A content set outside the repository is keyed in the play-run cache by its path alone. An edit there needs `--fresh`.
- Exit code 2 means no usable content, for the install and for a content-format set alike.
