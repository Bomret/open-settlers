using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of storehouse-supply.txt are the output of the emulator verb supply with the scenario setting stores (tools/GhidraDump/emulate.py,
// ADR 0008): the original's settler supply over a castle and two finished storehouses (docs/rules/new-settlers.md, "The pick of the storage"). Each
// line gives, for a pass where a settler was made, its 16 bytes, the timer, and the words of each item. The engine stands the same storehouses
// at the same flags with the castle, gives each item the setting's stock, settlers without a job, and bar as soon as its first turn has taken
// it, and must make the same settlers.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class StorehouseSupplyRecordingTests
{
    const string Fixture = "storehouse-supply.txt";

    public static IEnumerable<object[]> Scenarios =>
        EmulatorFixture.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    // The entries of the setting stores: HEAD/STOCK/WAITING/SWITCHES.
    sealed record Store
    {
        /// <summary>The column of the storehouse's flag.</summary>
        public required int X { get; init; }

        /// <summary>The row of the storehouse's flag.</summary>
        public required int Y { get; init; }

        /// <summary>The count of each good in the item, by the good's number.</summary>
        public required Dictionary<int, int> Stock { get; init; }

        /// <summary>The settlers without a job that wait in the item.</summary>
        public required int Jobless { get; init; }

        /// <summary>The item bars new settlers (bit 2 of byte 1 of the switches).</summary>
        public required bool Barred { get; init; }
    }

    static List<Store> Stores(string command)
    {
        var setting = command.Split('#').Single(part => part.StartsWith("stores=", StringComparison.Ordinal))[
            "stores=".Length..
        ];

        return
        [
            .. setting
                .Split(';')
                .Select(entry => (entry + "///").Split('/'))
                .Select(fields => new Store
                {
                    X = int.Parse(fields[0].Split(',')[0], CultureInfo.InvariantCulture),
                    Y = int.Parse(fields[0].Split(',')[1], CultureInfo.InvariantCulture),
                    Stock =
                        fields[1].Length == 0
                            ? []
                            : fields[1]
                                .Split('+')
                                .Select(pair => pair.Split('='))
                                .ToDictionary(pair => int.Parse(pair[0]), pair => int.Parse(pair[1])),
                    Jobless = fields[2]
                        .Split('+')
                        .Select(pair => pair.Split('='))
                        .Where(pair => pair[0] == "21")
                        .Select(pair => int.Parse(pair[1]))
                        .SingleOrDefault(),
                    Barred = fields[3].Length > 0 && (Convert.ToInt32(fields[3].Split('.')[2], 16) & 4) != 0,
                }),
        ];
    }

    static string Words(StorageTable storages) =>
        string.Join(
            '/',
            storages.All.Select(item =>
                $"{item.Slot}:{item.Count(Good.Sword)},{item.Count(Good.Shield)},{item.JoblessCount}"
            )
        );

    static string Timer(SupplyState supply) =>
        $"{supply.Countdown:X4},{supply.KnightAccumulator:X4},{supply.KnightsOwed:X4}";

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheSupplySplitsNewSettlersOverTheStoragesAsTheOriginalDoes(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        // supply:N:SEED:L:cx,cy:RATE:PASSES:G,N;G,N#stores=...
        var parts = scenario.Command.Split('#')[0].Split(':');
        MapSize.TryFromValue(int.Parse(parts[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = parts[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var map = MapGenerator.Generate(
            TestProgram.Tables(),
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var game = GameFactory.Create(
            TestProgram.Tables(),
            map,
            int.Parse(parts[3], CultureInfo.InvariantCulture),
            settlerSupply: true,
            settlerRate: int.Parse(parts[5], CultureInfo.InvariantCulture)
        );
        var castle = parts[4].Split(',').Select(int.Parse).ToArray();
        Command(game, CommandKind.PlaceCastle, castle[0], castle[1]);
        var stores = Stores(scenario.Command);
        foreach (var store in stores)
        {
            Command(game, CommandKind.PlaceFlag, store.X, store.Y);
            game.PlaceFinishedBuilding(BuildingType.Storehouse, store.X - 1, store.Y - 1).Should().BeTrue();
        }

        // The part HUTS (fx,fy,T,o;...): finished buildings north-west of their flags, occupied where the entry ends in o.
        var huts = parts.Length > 8 ? parts[8].Split(';') : [];
        foreach (var hut in huts)
        {
            var fields = hut.Split(',');
            var flag = (
                X: int.Parse(fields[0], CultureInfo.InvariantCulture),
                Y: int.Parse(fields[1], CultureInfo.InvariantCulture)
            );
            Command(game, CommandKind.PlaceFlag, flag.X, flag.Y);
            var type = new BuildingType
            {
                Name = game
                    .Tables.Catalog.Buildings.Single(entry =>
                        entry.OriginalCode == int.Parse(fields[2], CultureInfo.InvariantCulture)
                    )
                    .Name,
            };
            game.PlaceFinishedBuilding(type, flag.X - 1, flag.Y - 1).Should().BeTrue();
            game.Buildings.Single(building => building.X == flag.X - 1 && building.Y == flag.Y - 1).Occupied =
                fields.Length > 3;
        }

        // The scenario setting down (PASS@X,Y): the castle is taken down by the capture's routine before the pass.
        var fall = scenario
            .Command.Split('#')
            .SingleOrDefault(part => part.StartsWith("down=", StringComparison.Ordinal));
        var fallPass = fall is null
            ? -1
            : int.Parse(fall["down=".Length..].Split('@')[0], CultureInfo.InvariantCulture);

        foreach (var good in parts[7].Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray()))
        {
            var kind = new Good
            {
                Name = game.Tables.Catalog.Goods.Single(entry => entry.OriginalCode == good[0]).Name,
            };
            while (game.CastleStock.Count(kind) > good[1])
            {
                game.CastleStock.Take(kind);
            }
        }

        var given = 0;
        var lines = scenario.Lines.Skip(1).ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));
        var known = new HashSet<Settler>(game.Settlers);
        for (var pass = 0; pass < int.Parse(parts[6], CultureInfo.InvariantCulture); pass++)
        {
            if (pass == fallPass)
            {
                game.TakeCastleDown(0).Should().BeTrue(because: $"{name}: the castle stands");
            }

            game.Tick();
            // A storehouse's item stands after its first turn: it takes the setting's stock, settlers, and bar at once, before the first settler.
            for (; given < stores.Count && game.Storages.IsUsed(given + 1); given++)
            {
                var item = game.Storages[given + 1];
                foreach (var (entry, count) in stores[given].Stock)
                {
                    var kind = new Good
                    {
                        Name = game.Tables.Catalog.Goods.Single(candidate => candidate.OriginalCode == entry + 1).Name,
                    };
                    item.Add(kind, count);
                }

                item.JoblessCount = (ushort)stores[given].Jobless;
                item.SettlersSwitch = stores[given].Barred ? SwitchMode.Refuse : SwitchMode.Accept;
            }

            var fresh = game.Settlers.Where(known.Add).ToList();
            if (!lines.TryGetValue(pass, out var line))
            {
                fresh.Should().BeEmpty(because: $"{name}: no settler is made at pass {pass}");
                continue;
            }

            if (!line.Keys.Any(key => key.Length > 1 && key[0] == 's' && char.IsDigit(key[1])))
            {
                // The pass of the fall: no settler, the castle's item gone from the table.
                fresh.Should().BeEmpty(because: $"{name}: no settler is made at pass {pass}");
                Words(game.Storages)
                    .Should()
                    .Be(line["st"], because: $"{name}: the words of the items after pass {pass}");
                continue;
            }

            var made = line.Keys.Single(key => key.Length > 1 && key[0] == 's' && char.IsDigit(key[1]));
            var settler = fresh.Should().ContainSingle(because: $"{name}: one settler at pass {pass}").Subject;
            WorkerBytes
                .Hex(settler, map.Size.Width)
                .Should()
                .Be(line[made], because: $"{name}: the settler made at pass {pass}");
            Timer(game.SupplyState!).Should().Be(line["timer"], because: $"{name}: the timer after pass {pass}");
            Words(game.Storages).Should().Be(line["st"], because: $"{name}: the words of the items after pass {pass}");
        }
    }

    static void Command(Game game, int kind, int x, int y)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
            }
        );
        game.ApplyCommands();
    }
}
