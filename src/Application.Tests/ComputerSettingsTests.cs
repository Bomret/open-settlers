using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-settings.txt holds the output of the emulator verb distribute (tools/GhidraDump/emulate.py, ADR 0008): the distribution half 0x473795 of the
// settings task on a seeded player block. The words the engine works out must equal the recorded ones.
[TestClass]
public sealed class ComputerSettingsTests
{
    const string Fixture = "computer-settings.txt";

    public static IEnumerable<object[]> DistributionCases =>
        EmulatorFixture
            .Load(Fixture)
            .Where(scenario => scenario.Command.StartsWith("distribute:"))
            .Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    [TestMethod]
    [DynamicData(nameof(DistributionCases))]
    public void TheDistributionWordsEqualTheRecordedOnes(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var stock = arguments[3].Split(',').Select(word => (ushort)Hex(word)).ToArray();
        var expected = scenario
            .Lines[0]["t"]
            .Split(',')
            .Concat(scenario.Lines[0]["r"].Split(','))
            .Select(word => (ushort)Hex(word))
            .ToArray();

        var words = ComputerDistribution.Words(
            long.Parse(arguments[1], NumberStyles.HexNumber),
            Hex(arguments[2]) >> 4,
            stock
        );

        words.Select(pair => pair.Word).Should().Equal(expected);
    }
}
