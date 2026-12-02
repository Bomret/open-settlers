# 22. Tests assert with AwesomeAssertions and double with NSubstitute

**Status:** Accepted

The test projects run on MSTest.Sdk and keep MSTest's attributes (`[TestClass]`, `[TestMethod]`, `[DataRow]`). Every
check of a test is an AwesomeAssertions `Should()` chain. MSTest's `Assert` serves only `Assert.Inconclusive`, which
marks a test whose precondition is absent, and `Assert.Fail`. No test calls `CollectionAssert` or `StringAssert`.

A test double that answers a call or records the calls it receives is an NSubstitute substitute. A fake with logic of
its own, such as a decoder that parses a file or a source that caches images, stays a class. So do the shared helpers
of the `*.Testing` projects, which many tests name.

Central package management holds every package version in `Directory.Packages.props`.

The rule is written in `docs/agents/CODING_PATTERNS.md`. No analyzer enforces it; review does.

## Considered options

- **MSTest's `Assert` alone.** It needs no package. Its argument order (expected before actual, lower bound before
  value) is easy to swap, and its collection and string checks are spread over three classes with uneven messages.
- **A banned-API analyzer on MSTest's assert classes.** It would hold the rule without review. Its symbol list would
  have to track MSTest's `Assert` surface on every upgrade, and keep `Inconclusive` and `Fail` open.
- **Every interface fake as a substitute.** Fakes with logic would move into `Returns` lambdas at each call site, and
  the shared helpers would lose the names tests share.
- **Package versions in each project file.** No other project would change. The versions of one package could drift
  between projects.

## Consequences

AwesomeAssertions (Apache-2.0) and NSubstitute (BSD-3-Clause) are referenced by every test and helper project. An
assertion over a collection of a complex type compares members structurally under `BeEquivalentTo`, where MSTest's
`CollectionAssert.AreEquivalent` used `Equals`.
