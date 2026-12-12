using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-prune.txt holds the output of the emulator verb prune (tools/GhidraDump/emulate.py, ADR 0008): the pruning task 0x46bab8 on the seven site
// lists of player 1 on a 32 by 32 map of recorded owners and objects. The task must leave the entries the original leaves marked.
[TestClass]
public sealed class SitePruningTests
{
    const string Recording = "computer-prune.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void ThePruningLeavesTheEntriesTheOriginalLeavesMarked(string name)
    {
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var tables = MadeProgram.MadeTables(
            objectSizes: [.. arguments[1].Select(digit => (byte)Hex(digit.ToString()))]
        );
        var map = new Map(MapSize.Offered[0]);
        if (arguments[2] != "-")
        {
            foreach (var node in arguments[2].Split(';'))
            {
                var parts = node.Split(',').Select(Hex).ToArray();
                map.At(parts[0], parts[1]).Owner = new Owner { Code = parts[2] };
                map.At(parts[0], parts[1]).Object = new MapObject { Code = (byte)parts[3] };
            }
        }

        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var lists = players.FieldsOf(1)!.Sites.All;
        if (arguments[3] != "-")
        {
            foreach (var list in arguments[3].Split('/'))
            {
                var parts = list.Split('=');
                var entries = lists[Hex(parts[0])].Entries;
                foreach (var (entry, index) in parts[1].Split(';').Select((entry, index) => (entry, index)))
                {
                    var values = entry.Split(',').Select(Hex).ToArray();
                    entries[index] = new SiteEntry
                    {
                        X = (ushort)values[0],
                        Y = (ushort)values[1],
                        Mark = (ushort)values[2],
                    };
                }
            }
        }

        new SitePruning(map, tables, players).Run(1);

        var expected = scenario.Lines.Single();
        for (var index = 0; index < lists.Length; index++)
        {
            var left = lists[index]
                .Entries.Select((entry, slot) => (entry, slot))
                .Where(pair => pair.entry.Mark != 0)
                .Select(pair => $"{pair.slot}:{pair.entry.Mark:x}");
            string.Join(",", left).Should().Be(expected[$"l{index}"].Replace("-", ""), because: $"list {index}");
        }
    }
}
