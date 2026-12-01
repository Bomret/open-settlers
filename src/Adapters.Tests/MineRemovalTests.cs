using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The removal of a finished mine against the emulator (mine-removals.txt, the verb remove of tools/GhidraDump/emulate.py): the remove click
// on the building takes it down and its miner walks home from where he stands; the food on its way to the mine is given back and the food
// the mine held is lost with it (docs/rules/mining.md, docs/rules/removal.md). The replay is the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class MineRemovalTests
{
    const string Fixture = "mine-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingAMineSendsItsMinerHomeAndTakesBackTheFoodOnItsWayAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(Fixture, name, (_, _) => [CommandKind.RemoveBuilding], line => line["sound"] == "4");
}
