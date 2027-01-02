using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using static OpenSettlers.Testing.EmulatorFixture;

namespace OpenSettlers.Tests.Buildings;

// one-step-roads.txt holds the output of the emulator verb remove for games with roads of one step between two flags: a flag at the end of such a road
// that a click takes down, and such flags on nodes that lose their owner with a guard hut (docs/rules/removal.md). The engine runs the same commands in
// the same passes and must hold the same bytes after each click and each pass.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class OneStepRoadRemovalTests
{
    const string Fixture = "one-step-roads.txt";

    public static IEnumerable<object[]> Scenarios => Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void ATakeDownAtARoadOfOneStepLeavesTheGameAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (click, expectedClass) =>
                click switch
                {
                    'p' => [CommandKind.PlaceFlag],
                    'd' => [CommandKind.BuildRoad],
                    _ => [expectedClass == 2 ? CommandKind.RemoveFlag : CommandKind.RemoveBuilding],
                },
            line => line["sound"] == "4"
        );
}
