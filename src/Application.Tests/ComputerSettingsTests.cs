using System;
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

    public static IEnumerable<object[]> MilitaryCases =>
        EmulatorFixture
            .Load(Fixture)
            .Where(scenario => scenario.Command.StartsWith("settings:"))
            .Select(scenario => new object[] { scenario.Name });

    static ushort[] Words(string list, int count) =>
        [.. list.Split(',').Select(word => (ushort)Hex(word)).Concat(Enumerable.Repeat((ushort)0, count)).Take(count)];

    [TestMethod]
    [DynamicData(nameof(MilitaryCases))]
    public void TheMilitaryPlanEqualsTheRecordedWrites(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var block = arguments[2].Split('/');
        var counts = new ushort[12];
        foreach (var item in arguments[3] == "-" ? [] : arguments[3].Split(';'))
        {
            var bytes = System.Convert.FromHexString(item.Split('=')[1]);
            var type = bytes[4] >> 2;
            if ((bytes[4] & 3) == 1 && Array.IndexOf([11, 21, 22], type) is >= 0 and var kind)
            {
                counts[(kind * 4) + (bytes[5] & 3)]++;
            }
        }

        var storages = (arguments[5] == "-" ? [] : arguments[5].Split(';'))
            .Select(item => item.Split('=')[1].Split('-'))
            .Where(parts => Hex(parts[0]) == 1)
            .Select(parts => Words(parts[1], 4))
            .Select(words => new StorageSummary
            {
                Swords = words[0],
                Shields = words[1],
                Jobless = words[2],
            })
            .ToList();
        var characters = Words(block[1], 2);
        var first = Words(block[2], 2);
        var expected = scenario.Lines[0]["r"].Split(',');
        var generator = Words(scenario.Lines[0]["g"], 3);

        var plan = ComputerMilitary.Plan(
            generator[0],
            characters[0],
            characters[1],
            first[0],
            first[1],
            Words(block[3], 5),
            Words(block[4], 27),
            Words(block[5], 3),
            counts,
            storages
        );

        var after = Hex(expected[0]);
        plan.Strong.Should().Be((after & 2) != 0);
        plan.StartSurge.Should().Be(Hex(expected[1]) != first[1]);
        plan.Recruit.Should().Be(scenario.Lines[0]["n"] == "-" ? 0 : Hex(scenario.Lines[0]["n"]));
        plan.Defenders.Should().Be(Hex(expected[3]));
        plan.Level.Should().Be(Hex(expected[4]));
        plan.KnightTotal.Should().Be((ushort)Hex(expected[5]));
        var lines = System.Convert.FromHexString(expected[6]);
        plan.Occupation.Should().Equal(lines.Select(line => line >> 4));
        plan.Kept.Should().Equal(lines.Select(line => line & 0xf));
    }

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
