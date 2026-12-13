using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-canbuild.txt holds the output of the emulator verb needs for the can-build check 0x46d652 (docs/rules/computer-build.md, "The can-build
// check"): its result register (r=0 where a build is possible, r=ffffffff where not) for made-up words of a player block.
[TestClass]
public sealed class CanBuildTests
{
    const string Fixture = "computer-canbuild.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheCheckGivesTheRecordedResult(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        var words = new NeedWords();
        foreach (var item in scenario.Command.Split(':')[2].Split(';'))
        {
            var pair = item.Split('=');
            words[int.Parse(pair[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture)] = (ushort)
                int.Parse(pair[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        BuildNeeds.CanBuild(words).Should().Be(scenario.Lines.Single()["r"] == "0");
    }
}
