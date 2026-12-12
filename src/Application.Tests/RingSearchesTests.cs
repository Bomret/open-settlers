using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// ring-searches.txt holds the output of the emulator verb search (tools/GhidraDump/emulate.py, ADR 0008): Ai_RunSearches (0x478f2b) on a map of 32 by
// 32 nodes that the verb fills from a number generator (the header of the verb in EmulateMapStart.java lists the draws). This test fills the same
// map through the domain's nodes, with a building table of 64 buildings whose types carry the original's codes 0 to 31, and the object counter table
// the recording holds. RingSearches must leave the four counter arrays the recorded words.
[TestClass]
public sealed class RingSearchesTests
{
    const string Recording = "ring-searches.txt";
    const int Size = 32;

    static readonly int[] Terrains =
    [
        0x55,
        0x55,
        0x44,
        0x67,
        0x8a,
        0xb5,
        0xe5,
        0x0b,
        0xc0,
        0xcc,
        0x5c,
        0x1c,
        0x9a,
        0xf8,
        0x33,
    ];

    static readonly int[] Objects =
    [
        0,
        0,
        0,
        0,
        0,
        0,
        1,
        2,
        3,
        4,
        5,
        8,
        0x10,
        0x18,
        0x20,
        0x30,
        0x40,
        0x48,
        0x4c,
        0x50,
        0x53,
        0x56,
        0x5d,
        0x67,
        0x69,
        0x70,
        0x78,
        0x7f,
    ];

    public static IEnumerable<object[]> Cases => Load().Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    static BuildingType TypeOf(int code) => new() { Name = $"type-{code}" };

    internal static ContentCatalog Catalog() =>
        new(
            [],
            Enumerable
                .Range(0, 32)
                .Select(code => new BuildingEntry
                {
                    Name = TypeOf(code).Name,
                    OriginalCode = code,
                    TieRank = code + 1,
                    Size = BuildingSize.None,
                    Needs = new BuildingNeeds { Planks = 0, Stones = 0 },
                    StandingDoor = 0,
                    ConstructingDoor = 0,
                    EarlyBlowStep = 0,
                    LateBlowStep = 0,
                    SecondFigure = false,
                    IsStorage = false,
                }),
            []
        );

    // The verb's number generator: s = s * 1103515245 + 12345 in 32 bits, a draw is (s >> 16) & 0x7fff.
    internal sealed class Draws(uint seed)
    {
        public int Next()
        {
            seed = unchecked((seed * 1103515245) + 12345);

            return (int)((seed >> 16) & 0x7fff);
        }
    }

    internal static (Map Map, BuildingTable Buildings) World(uint fill, bool empty = false, int? ownedBy = null)
    {
        var draws = new Draws(fill);
        var map = new Map(MapSize.Offered[0]);
        for (var y = 0; y < Size && !empty; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var r = Enumerable.Range(0, 6).Select(_ => draws.Next()).ToArray();
                ref var node = ref map.At(x, y);
                node.Owner = new Owner
                {
                    Code =
                        ownedBy is { } player ? 4 + (player & 3)
                        : r[0] % 5 == 0 ? 0
                        : (r[0] % 5) + 3,
                };
                node.Roads = new RoadSet { Bits = (byte)((r[1] & 3) == 0 ? (r[1] >> 2) & 0x3f : 0) };
                var terrain = Terrains[r[2] % 15];
                node.Upper = new Terrain { Code = terrain >> 4 };
                node.Lower = new Terrain { Code = terrain & 0xf };
                var code = Objects[r[3] % 28];
                node.Object = new MapObject { Code = (byte)code };
                node.WaterTriangle = r[4] % 6 == 0;
                if (code is 1 or 2 or 3 or 4 or 0x7f)
                {
                    node.LinkTo(((y * Size) + x) % 64);
                }
                else if (r[5] % 3 == 0)
                {
                    node.LakeDetail = (r[5] >> 2) & 0xff;
                }
            }
        }

        var buildings = new BuildingTable();
        for (var slot = 0; slot < 64; slot++)
        {
            buildings.Add(new Building(TypeOf(((5 * slot) + 2) % 32), 0, 0, 0, constructing: slot % 4 == 3));
        }

        return (map, buildings);
    }

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheSearchesLeaveTheCountersTheOriginalLeaves(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var at = arguments[4].Split(',').Select(int.Parse).ToArray();
        var (map, buildings) = World(uint.Parse(arguments[6], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        var tables = MadeProgram
            .MadeTables(objectCounters: new ObjectCounterTable(Convert.FromHexString(scenario.Lines[0]["table"])))
            .WithCatalog(Catalog());
        var counters = new OpponentCounters();
        for (var array = 0; array < OpponentCounters.Arrays; array++)
        {
            for (var word = 0; word < OpponentCounters.ArrayWords; word++)
            {
                counters.Set(array, word, (ushort)((0x1000 * (array + 1)) + word));
            }
        }

        new RingSearches(map, buildings, tables).Run(
            counters,
            int.Parse(arguments[5], CultureInfo.InvariantCulture),
            at[0],
            at[1],
            (SiteClass)int.Parse(arguments[3], CultureInfo.InvariantCulture)
        );

        for (var array = 0; array < OpponentCounters.Arrays; array++)
        {
            var expected = scenario.Lines[0][$"a{array}"].Split(',').Select(Hex).ToArray();
            Enumerable
                .Range(0, OpponentCounters.ArrayWords)
                .Select(word => (int)counters[array, word])
                .Should()
                .Equal(expected, because: $"array {array}");
        }
    }
}
