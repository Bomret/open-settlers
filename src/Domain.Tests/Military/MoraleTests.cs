using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Military;

// morale-formula.txt holds the output of the emulator verb morale (tools/GhidraDump/emulate.py, ADR 0008): the player routine 0x42b1ce run
// alone, for a player with the accumulators G (+0x17c, the gold the military buildings hold) and C (+0x180, the castle's gold), the total of
// resource 1 T (+0x4c), the share K (+0x5a), the adjustment A (+0x15e), the knight strength W (+0x11a), and the other players' strengths
// O1 to O3. The command's arguments are those nine words in hexadecimal, in that order. The domain's Morale must give the words the
// routine wrote: morale (+0x184), strength ratio (+0x186), and gold total (+0x188).
[TestClass]
public sealed class MoraleTests
{
    const string Recording = "morale-formula.txt";

    public static IEnumerable<object[]> Cases => Load().Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    static long[] Inputs(EmulatorFixture.Scenario scenario) =>
        [
            .. scenario
                .Command[(scenario.Command.IndexOf(':') + 1)..]
                .Split(',')
                .Select(word => long.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture)),
        ];

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheMoraleIsTheWordTheOriginalsRoutineWrites(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var input = Inputs(scenario);

        Morale
            .Of(input[0] + input[1], input[2], (int)input[3], (short)input[4])
            .Value.Should()
            .Be(Hex(scenario.Lines[0]["morale"]));
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheGoldTotalIsTheSumOfTheTwoAccumulatorsCappedToAWord(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var input = Inputs(scenario);

        Morale.GoldTotal(input[0], input[1]).Should().Be(Hex(scenario.Lines[0]["total"]));
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheStrengthRatioIsTheWordTheOriginalsRoutineWrites(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var input = Inputs(scenario);
        var morale = Hex(scenario.Lines[0]["morale"]);

        Morale
            .StrengthOf(input[5], new Morale { Value = morale }, input[6] + input[7] + input[8])
            .Should()
            .Be(Hex(scenario.Lines[0]["strength"]));
    }
}
