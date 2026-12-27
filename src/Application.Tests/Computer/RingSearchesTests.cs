using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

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

    // The type of an original code: the stable name of the type the build task's goal of that code builds (INV-0014), else a made-up name.
    internal static BuildingType TypeOf(int code) =>
        code == 24 ? BuildingType.Castle : BuildGoals.TypeOf(code) ?? new() { Name = $"type-{code}" };

    // The numbering of a recording: the game's numbers for the engine's types and goods, and the number a made-up name carries (type-N,
    // good-N) for the types and goods the recorded maps hold beyond them (no goal names a type for the original's number 3, and 25 to 31 have no engine type).
    internal static readonly OpponentNumbering Fixture = new(
        type => Suffix(type.Name, "type-") ?? OpponentNumbering.Original.OfBuilding(type),
        name => Suffix(name, "good-") ?? OpponentNumbering.Original.OfGood(name)
    );

    static int? Suffix(string name, string prefix) =>
        name.StartsWith(prefix, StringComparison.Ordinal)
            ? int.Parse(name[prefix.Length..], CultureInfo.InvariantCulture)
            : null;

    internal static ContentCatalog Catalog() =>
        new(
            [],
            Enumerable
                .Range(0, 32)
                .Select(code => new BuildingEntry
                {
                    Name = TypeOf(code).Name,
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

    // The tokens of a world (joined by +) are those of the verb update: flat, none, enemy, busy (the header of the verb in EmulateMapStart.java).
    internal static (Map Map, BuildingTable Buildings) World(
        uint fill,
        bool empty = false,
        int? ownedBy = null,
        int size = 1,
        string mode = ""
    )
    {
        var tokens = mode.Split('+');
        var draws = new Draws(fill);
        var map = new Map(MapSize.Offered[size - 1]);
        var width = map.Size.Width;
        var height = map.Size.Height;
        var self = ownedBy ?? 0;
        for (var y = 0; y < height && !empty; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var r = Enumerable.Range(0, 6).Select(_ => draws.Next()).ToArray();
                ref var node = ref map.At(x, y);
                var owner =
                    ownedBy is not null && tokens.Contains("own") ? 4 + (self & 3)
                    : ownedBy is { } player && mode == "" ? 4 + (player & 3)
                    : r[0] % 5 == 0 ? 0
                    : (r[0] % 5) + 3;
                var roads = (r[1] & 3) == 0 ? (r[1] >> 2) & 0x3f : 0;
                var terrain = Terrains[r[2] % 15];
                var code = Objects[r[3] % 28];
                var water = r[4] % 6 == 0;
                var deposit = r[5] % 3 == 0 ? (r[5] >> 2) & 0xff : 0;
                if (tokens.Contains("flat"))
                {
                    roads = (r[1] & 15) == 0 ? (r[1] >> 4) & 0x3f : 0;
                    terrain = r[2] % 16 == 0 ? Terrains[r[2] / 16 % 15] : 0x55;
                    if (x is >= 4 and < 10 && y is >= 4 and < 10)
                    {
                        terrain = 0xcc;
                    }

                    code = r[3] % 10 == 0 ? Objects[r[3] / 10 % 28] : 0;
                    water = false;
                    deposit = 0;
                }

                if (tokens.Contains("none"))
                {
                    owner = 0;
                }

                if (tokens.Contains("enemy"))
                {
                    owner = x < width / 2 ? 4 + (self & 3) : 4 + ((self + 1) & 3);
                    if (x >= width / 2 && r[3] % 3 == 0)
                    {
                        code = 2 + (r[3] / 3 % 3);
                    }
                }

                if (tokens.Contains("busy") && owner == 4 + (self & 3))
                {
                    roads = 1;
                }

                node.Owner = new Owner { Code = owner };
                node.Roads = new RoadSet { Bits = (byte)roads };
                node.Upper = new Terrain { Code = terrain >> 4 };
                node.Lower = new Terrain { Code = terrain & 0xf };
                node.Object = new MapObject { Code = (byte)code };
                node.WaterTriangle = water;
                if (code is 1 or 2 or 3 or 4 or 0x7f)
                {
                    node.LinkTo(((y * width) + x) % 64);
                }
                else if (deposit != 0)
                {
                    node.LakeDetail = deposit;
                }
            }
        }

        var buildings = new BuildingTable();
        var enemy = tokens.Contains("enemy");
        for (var slot = 0; slot < 64; slot++)
        {
            // Under "enemy" the buildings stand at the verb's nodes, occupied, with the enemy distance 3.
            var building = new Building(
                TypeOf(((5 * slot) + 2) % 32),
                enemy ? 5 * slot % width : 0,
                enemy ? 3 * slot % height : 0,
                0,
                constructing: slot % 4 == 3
            );
            if (enemy)
            {
                building.Occupied = true;
                building.EnemyDistance = 3;
            }

            buildings.Add(building);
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

        new RingSearches(map, buildings, tables, Fixture).Run(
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

    // The storehouse (the original's type 10) counts at the byte 0xa + 2 * 10 = 0x1e, the counter AttackScorers weighs (Weighted(counters, 0x1e)): the
    // recorded maps hold storehouses, and the searches leave a non-zero word there that TheSearchesLeaveTheCountersTheOriginalLeaves compares.
    [TestMethod]
    public void AStorehouseCountsAtTheByte0x1eAndTheRecordedMapsHoldSome()
    {
        OpponentNumbering.Original.OfBuilding(BuildingType.Storehouse).Should().Be(10);
        Load()
            .Any(scenario => scenario.Lines[0]["a0"].Split(',').Select(Hex).ElementAt(0x1e / 2) != 0)
            .Should()
            .BeTrue(because: "a recorded scenario counts a storehouse in the word at 0x1e");
    }
}
