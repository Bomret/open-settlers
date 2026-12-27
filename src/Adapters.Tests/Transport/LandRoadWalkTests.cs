using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Transport;

// Settlers that a water road cuts off against the emulator (land-road-walks.txt, the verb remove of tools/GhidraDump/emulate.py with the
// setting tr=): a geologist, a worker, a carrier, and a knight lose their land way, give up what their walk was for, walk on over land to a
// storage, and are asked for again once a land road joins the flags. In two scenarios with no water, the road a worker walks on is taken down.
// The replay is the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class LandRoadWalkTests
{
    const string Fixture = "land-road-walks.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void ASettlerWhoseRoadIsTakenDownWalksAsTheOriginalsDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (kind, nodeClass) =>
                kind switch
                {
                    'g' => [CommandKind.SendGeologist],
                    'd' => [CommandKind.BuildRoad],
                    'h' => [],
                    _ => [RemovalReplay.CommandOfClass(nodeClass)!.Value],
                },
            _ => false
        );
}
