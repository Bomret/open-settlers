using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The removal of a finished smelter against the emulator (smelter-removals.txt, the verb remove of tools/GhidraDump/emulate.py): the remove
// click on the building takes it down and its worker walks home, from where he stands: waiting, working, in the last stretch, or on the
// flag with the iron; the coal and the ore on their way are counted back and the ones held on site are lost with the building. The replay is
// the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class SmelterRemovalTests
{
    const string Fixture = "smelter-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingASmelterSendsItsWorkerHomeAndCountsNoGoodAsOnItsWayAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(Fixture, name, (_, _) => [CommandKind.RemoveBuilding], line => line["sound"] == "4");

    // The same recordings with the converter worker playing the smelters' recipes: the bytes match but for the settler's job field.
    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingASmelterWorkedByTheConverterWorkerSendsItsWorkerHomeAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (_, _) => [CommandKind.RemoveBuilding],
            line => line["sound"] == "4",
            converter: ConverterParity.Smelters
        );
}
