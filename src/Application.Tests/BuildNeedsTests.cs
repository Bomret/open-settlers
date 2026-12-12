using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-needs.txt holds the output of the emulator verb needs (tools/GhidraDump/emulate.py, ADR 0008): the build task's need routines
// (0x470b74 to 0x473504) run alone or in the task's order on made-up words of a player block. A scenario is "# name needs:ADDRESSES:WORDS"
// (words OFFSET=VALUE, hexadecimal, a dword OFFSET/d=VALUE, a negative offset written -80); its line holds the 25 need words after the run (n=)
// and every other changed word below +0x900 outside the needs (d=). The port must leave the same words.
[TestClass]
public sealed class BuildNeedsTests
{
    const string Fixture = "computer-needs.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    static readonly Dictionary<int, System.Action<NeedWords>> Routines = new()
    {
        [0x470b74] = BuildNeeds.Goal25,
        [0x4736a1] = BuildNeeds.Goal24,
        [0x470bee] = BuildNeeds.Goal1,
        [0x47108c] = BuildNeeds.Goal2,
        [0x471401] = BuildNeeds.Goal3,
        [0x4714e2] = BuildNeeds.Goal4,
        [0x471799] = BuildNeeds.Goal5,
        [0x471c69] = BuildNeeds.Goal8,
        [0x471a01] = BuildNeeds.Goal6,
        [0x471b35] = BuildNeeds.Goal7,
        [0x471dab] = BuildNeeds.Goal9,
        [0x4721b5] = BuildNeeds.Goal11,
        [0x4722ea] = BuildNeeds.Goal12,
        [0x4724e1] = BuildNeeds.Goal14,
        [0x47282a] = BuildNeeds.Goal15,
        [0x471eaf] = BuildNeeds.Goal10,
        [0x472383] = BuildNeeds.Goal13,
        [0x4728a5] = BuildNeeds.Goal16,
        [0x4729d0] = BuildNeeds.Goal17,
        [0x472b6f] = BuildNeeds.Goal18,
        [0x472d0c] = BuildNeeds.Goal19,
        [0x472f7c] = BuildNeeds.Goal20,
        [0x473181] = BuildNeeds.Goal21,
        [0x4733ef] = BuildNeeds.Goal22,
        [0x473504] = BuildNeeds.Goal23,
    };

    static int OffsetOf(string text) => text.StartsWith('-') ? -Hex(text[1..]) : Hex(text);

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheNeedRoutinesLeaveTheRecordedWordsOfTheBlock(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var words = new NeedWords();
        if (arguments[2] != "-")
        {
            foreach (var item in arguments[2].Split(';'))
            {
                var pair = item.Split('=');
                if (pair[0].EndsWith("/d"))
                {
                    var offset = OffsetOf(pair[0][..^2]);
                    var value = (uint)long.Parse(pair[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    words[offset] = (ushort)value;
                    words[offset + 2] = (ushort)(value >> 16);
                }
                else
                {
                    words[OffsetOf(pair[0])] = (ushort)Hex(pair[1]);
                }
            }
        }

        var before = Enumerable.Range(0, 0x480).Select(index => words[2 * index]).ToArray();
        foreach (var routine in arguments[1].Split('+'))
        {
            Routines[Hex(routine)](words);
        }

        var recorded = scenario.Lines.Single();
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
}
