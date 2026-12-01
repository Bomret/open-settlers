using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The geologist against the emulator (geologist-walks.txt, the verb remove with the click g@x,y of tools/GhidraDump/emulate.py): a click on a
// flag of the player's sends him, he searches the mountain around it, shows the sign of each node's deposit (the types and amounts of the
// bands the fixture writes, and a node with none), and walks home; a click on a node with no flag, or on a flag no road reaches, or after the
// castle has no one left to send, changes nothing; and a flag taken down while he works or walks to it sends him home as the original does. The
// replay is the removal tests' (RemovalReplay.Replay).
[TestClass]
[TestCategory(Needs.Install)]
public sealed class GeologistWalkTests
{
    const string Fixture = "geologist-walks.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void AGeologistSentToAFlagSearchesTestsAndSignsTheMountainAsTheOriginalsDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (kind, _) =>
                [
                    kind switch
                    {
                        'g' => CommandKind.SendGeologist,
                        'p' => CommandKind.PlaceFlag,
                        _ => CommandKind.RemoveFlag,
                    },
                ],
            line => line["sound"] == "4"
        );
}
