using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using static OpenSettlers.Testing.EmulatorFixture;

namespace OpenSettlers.Tests.Buildings;

// The lines of military-removals.txt are the output of the emulator verb remove (tools/GhidraDump/emulate.py, ADR
// 0008): the original's remove click (0x4615cf, the building's take-down 0x4617fd) on a finished guard hut,
// watchtower, or large castle that knights occupy or are on their way to (and, in knight-road-gone, its road click on a knight's way), in the passes of the original's main loop
// (docs/rules/removal.md, "Taking a military building down"). The routine sends the knights inside home, runs the
// territory update (0x45e375), and the update's pass 0x45ed5f takes down what stands on each node that loses its
// owner. A scenario starts with a "#" line that names its verb command. The lines give, for each click and each pass
// where something changed, the map bytes (flag, object, and link) that changed (m=), the nodes whose owner changed
// (o=, "x,y:old>new", 0 for nobody and 4 for the player), the nodes the player owns (own=, hexadecimal), the settlers
// (s<slot>), the flag items (f<slot>), the building items (b<slot>), the counts of the tables (c=), and the generator
// (rng=). The clicks p@x,y (the flag button), d@x,y,D (a road drawn from the flag x,y along the directions D), and
// b@x,y (a building site) lay a flag, a road, and a site on nodes that only the military building's territory holds,
// and h@x,y,T stands a finished building of type T north-west of the flag x,y there (guard-hut-chain: a second guard
// hut in the first's territory, whose own node and flag lose their owner when it goes). The engine runs the same
// commands in the same passes and must hold the same bytes and the same owners after each click and each pass. The
// slots of the original's tables are the engine's plus one.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class MilitaryRemovalTests
{
    const string Fixture = "military-removals.txt";

    public static IEnumerable<object[]> Scenarios => Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void RemovingAMilitaryBuildingSendsItsKnightsHomeAndShrinksTheTerritoryAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (click, _) =>
                click switch
                {
                    'p' => [CommandKind.PlaceFlag],
                    'b' => [CommandKind.PlaceBuilding],
                    'd' => [CommandKind.BuildRoad],
                    'h' => [],
                    'r' => [CommandKind.RemoveRoad],
                    _ => [CommandKind.RemoveBuilding],
                },
            line => line["sound"] == "4"
        );
}
