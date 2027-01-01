# 31. Loading the original's saves is planned

**Status:** Accepted

Amends [ADR 0003](0003-rule-fidelity-not-state-identity.md) and
[ADR 0004](0004-history-edition-is-the-reference-install.md): the engine is to load the original's saves, after the
free-play release. One reader serves both releases. The save and load routines of `SIED.EXE`
and `Siedler1.exe` match byte for byte apart from relocated addresses and the file's path, and the file's six records
are known ([program index](../rules/program-index.md#save-format)).

A loaded original save goes on under the engine's rules from the saved state. The engine does not promise that the
game then equals the original's tick for tick, as ADR 0003 states for every game.

## Consequences

The decision has these consequences:

- The roles of the remaining header and player block fields must be recovered first.
- The comparison covers one version of `SIED.EXE`, built in February 1994. No save written by the DOS release has been
  read.
