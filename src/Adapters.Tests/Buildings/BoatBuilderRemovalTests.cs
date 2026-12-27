using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Buildings;

// The removal of a finished boat builder against the emulator (boat-builder-removals.txt, the verb remove of tools/GhidraDump/emulate.py): the
// remove click on the building takes it down while its worker waits, works, or steps out with the boat, and he walks home from where he
// stands. The replay is the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class BoatBuilderRemovalTests
{
    const string Fixture = "boat-builder-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingTheBoatBuilderLeavesNoSettlerPlankOrHalfABoatAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(Fixture, name, (_, _) => [CommandKind.RemoveBuilding], line => line["sound"] == "4");
}
