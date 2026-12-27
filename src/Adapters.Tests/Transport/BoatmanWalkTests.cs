using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Transport;

// The boatmen of water roads against the emulator (boatman-walks.txt, the verb remove of tools/GhidraDump/emulate.py with the settings castle=,
// stores=, and tr=): the request for a boatman at each water road, the boatman's walk to it, his trips with goods, and his way back to a storage.
// The replay is the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class BoatmanWalkTests
{
    const string Fixture = "boatman-walks.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheBoatmenOfAWaterRoadWorkAsTheOriginalsDo(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (kind, nodeClass) =>
                kind switch
                {
                    'b' => [CommandKind.PlaceBuilding],
                    'd' => [CommandKind.BuildRoad],
                    _ => [],
                },
            _ => false
        );
}
