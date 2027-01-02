# 29. The game shows the original's interface and opens on its start menu

**Status:** Accepted

Amends [ADR 0025](0025-a-content-set-opens-from-its-folder-and-the-folder-says-what-it-is.md).

A person plays the game through the original's interface: its start menu, frame, button bar, and panels, with the
art and the texts of the install. A content set without interface art shows plain stand-ins in the same places. The
interface replaces the engine's own controls in the game view. Some tools only the engine has, such as the tick
display and the work-area overlay. They sit in a developer bar that is hidden until asked for.

`--content <folder>` without a mode opens the start menu, for an install and for a set in the content format. The
asset browser has a flag of its own.

## Considered options

The decision weighed these options:

- Add the missing panels as controls of the engine's own. Each panel is cheaper to build, and the release would lack
  the original's look.
- Keep the engine's controls beside the original's. Play scripts stay unchanged, and every action has two places to
  build and test.

## Consequences

The decision has these consequences:

- A play script's `button` step triggers the matching action of the original's interface.
- A launch line that names only `--content` opens the start menu, where ADR 0025 opens the asset browser.
