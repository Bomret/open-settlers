# 26. The engine does not reproduce a defect of the original

**Status:** Accepted

**Amends:** [ADR 0003](0003-rule-fidelity-not-state-identity.md)

Some behavior of the original is a defect of its program: the code does something by accident that no rule of the game
asks for, for example a pointer that it overwrites and then uses again. The engine does not reproduce such a behavior.
The rule note names the defect, its cause with its address as evidence, and its effect in the original's game, and it
marks the engine's behavior there as a **stand-in**. The stand-in follows the rule the code most likely intends, for
example the path that the routine's other cases take.

## Considered options

The decision weighed these options:

- Reproduce every defect where the engine's state can hold the result, so that the same seed and the same commands give
  the original's game. A defect can leave the game in a state that no rule makes, such as a flag without its flag mark,
  and every rule that later reads that state would have to follow the original's handling of it.
