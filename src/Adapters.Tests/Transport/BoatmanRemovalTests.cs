using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Transport;

// A water road that is taken down, lost, or split against the emulator (boatman-removals.txt, the verb remove of
// tools/GhidraDump/emulate.py): the boatman's way ashore (states 0x1a and 0x1b), the goods of the road, and a flag put on it.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class BoatmanRemovalTests
{
    const string Fixture = "boatman-removals.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheBoatmanOfARoadThatGoesComesAshoreAsTheOriginalsDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (kind, nodeClass) =>
                kind switch
                {
                    'p' => [CommandKind.PlaceFlag],
                    'r' => [CommandKind.RemoveRoad],
                    'f' => RemovalReplay.CommandOfClass(nodeClass) is { } command ? [command] : [],
                    'd' => [CommandKind.BuildRoad],
                    _ => [],
                },
            // A flag the original refuses changes nothing: its line lists no map byte.
            line => line["click"].StartsWith("p@", StringComparison.Ordinal) && !line.ContainsKey("m")
        );
}
