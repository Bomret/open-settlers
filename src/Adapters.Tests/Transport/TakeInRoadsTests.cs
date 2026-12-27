using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Transport;

// takein-roads.txt is the emulator's output for a flag (0x442244) and the follow-up the computer player runs after a flag it placed (0x4655d4 with
// 0x465d55, docs/rules/computer-roads.md, "The follow-up of a placed flag") beside a road of a game with carriers. The replay checks the map bytes,
// the settlers, and the flag items after each click and after each pass: with a carrier walking, one waiting,
// a road that passes the flag twice, and a building at the flag.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class TakeInRoadsTests
{
    const string Fixture = "takein-roads.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void ARoadThatPassesAroundAFlagIsLedThroughItAsTheOriginalDoes(string name) =>
        RemovalReplay.Replay(
            Fixture,
            name,
            (click, _) =>
                click switch
                {
                    'a' => [CommandKind.TakeInRoads],
                    'h' => [],
                    _ => [CommandKind.PlaceFlag],
                },
            line => false
        );
}
