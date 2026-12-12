using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-entry.txt holds the output of the emulator verb entry (tools/GhidraDump/emulate.py, ADR 0008): the build task's entry 0x469a7a run on made-up
// words of a player block, its placement (call=p:GOAL) and its survey (call=s) recorded and skipped. The port must make the same call and leave the
// same need words and the same other words (the goal timers).
[TestClass]
public sealed class BuildEntryTests
{
    const string Fixture = "computer-entry.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheEntryMakesTheRecordedCallAndLeavesTheRecordedWords(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        var words = new NeedWords();
        var setting = scenario.Command[(scenario.Command.IndexOf(':') + 1)..];
        if (setting != "-")
        {
            foreach (var item in setting.Split(';'))
            {
                var pair = item.Split('=');
                if (pair[0].EndsWith("/d"))
                {
                    var offset = Hex(pair[0][..^2]);
                    var value = (uint)long.Parse(pair[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    words[offset] = (ushort)value;
                    words[offset + 2] = (ushort)(value >> 16);
                }
                else
                {
                    var negative = pair[0].StartsWith('-');
                    words[negative ? -Hex(pair[0][1..]) : Hex(pair[0])] = (ushort)Hex(pair[1]);
                }
            }
        }

        var before = Enumerable.Range(0, 0x480).Select(index => words[2 * index]).ToArray();
        var call = "-";
        BuildNeeds.Entry(words, goal => call = $"p:{goal}", () => call = "s");

        var recorded = scenario.Lines.Single();
        call.Should().Be(recorded["call"]);
        words
            .Needs()
            .Should()
            .Equal(recorded["n"].Split(',').Select(Hex).Select(value => (ushort)value), because: "the need words");
        var changed = Enumerable
            .Range(0, 0x480)
            .Where(index => (2 * index < 0x3d0 || 2 * index >= 0x402) && words[2 * index] != before[index])
            .Select(index => $"{2 * index:x}={words[2 * index]:x}");
        string.Join(';', changed).Should().Be(recorded["d"], because: "the other changed words");
    }

    // The restricted program (flags 0x40) with a building possible and the goal 2's need at 0xffff: nothing else needs a thing in a bare block.
    static NeedWords Restricted()
    {
        var words = new NeedWords();
        words[0x162] = 0x4000;
        words[0x390] = 3;
        words[0x3bc] = 1;
        words[0x3c4] = 1;

        return words;
    }

    [TestMethod]
    public void TheEntryPlacesTheGoalWithTheLargestNeed()
    {
        var words = Restricted();
        words[0x404] = 0x1000;
        var placed = -1;

        BuildNeeds.Entry(words, goal => placed = goal, () => { }, _ => true);

        placed.Should().Be(2);
        words[0x404].Should().Be(0x800, because: "the chosen goal's timer is halved");
        words[0x3d2].Should().Be(0xffff);
    }

    [TestMethod]
    public void TheEntryNeverChoosesAGoalTheContentTurnsAway()
    {
        var words = Restricted();
        words[0x404] = 0x1000;
        var placed = -1;

        BuildNeeds.Entry(words, goal => placed = goal, () => { }, goal => goal != 2);

        placed.Should().NotBe(2, because: "the goal 2 has the largest need but the content turns it away");
        words[0x404].Should().Be(0x1000, because: "the timer of a goal that is not placed is not halved");
    }
}
