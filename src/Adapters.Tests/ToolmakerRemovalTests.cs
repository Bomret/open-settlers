using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The removal of a finished toolmaker against the emulator (toolmaker-removals.txt, the verb remove of tools/GhidraDump/emulate.py): the remove
// click on the building takes it down and its worker walks home, from where he stands: waiting, working, or on the flag with the tool; the
// planks and the irons on their way are counted back and the ones held on site are lost with the building. The replay is the removal tests'
// (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class ToolmakerRemovalTests
{
    const string Fixture = "toolmaker-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingTheToolmakerSendsHisWorkerHomeAndCountsNoGoodAsOnItsWayAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(Fixture, name, (_, _) => [CommandKind.RemoveBuilding], line => line["sound"] == "4");
}
