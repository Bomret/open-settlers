using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Import.ContentSet;

namespace OpenSettlers.Tests;

// The game's loops played headless on the checked-in rule files of the basic content set (content/basic/rules/), through the
// rule tables port, with no install and no Godot, in the shape of GoldenTests: the construction loop on a generated map by
// commands (the script of play/full-loop.play), and each production chain on a flat layout built here, finished buildings,
// roads, and their carriers laid by the layout seam, with a lake whose nodes hold fish (a hand-drawn lake holds none). A value
// that stalls a loop (a zero step time, road capacity, or blow step, an empty distribution order) fails the run, either
// because the reader refuses it or because the loop does not finish within its tick cap (INV-0001: the values stay invented;
// the tests pin that they play). INV-0002: the same files, seed, and commands give the same digest on every run.
//
// The bread chain is one game: the farm's grain goes through the mill and the baker to the castle, from a castle that starts with
// no grain, flour, or bread. It needs 6 jobless settlers, because each of its three roads' carriers and each of the farmer, the
// miller, and the baker takes one, and the castle's 20 first settlers hold 5. Its layout's castle therefore names its settlers,
// 6 jobless ones, which replace the 20 first settlers (docs/rules/layouts.md); the other chains keep the 20 first settlers.
[TestClass]
public sealed class BasicContentSetPlayTests
{
    // The screen form of the seed play/full-loop.play runs: the castle's click at 24,3 gives its flag at 25,4.
    const string LoopSeed = "1234567812345634";

    // The tick caps: far above what each run needs (about 2400 ticks for the construction loop, 14300 for the longest chain,
    // the bread chain), so a slow value is not mistaken for a stalled one and a stalled one ends the run soon.
    const int LoopCap = 8000;
    const int ChainCap = 30000;

    // The fish a lake node holds: a stand-in count, enough for every cast of a run.
    const int LakeDetail = 40;

    // The start stock level that gives the castle two grain, no flour, one bread, and one meat (goods.jsonc, startStock).
    const int GrainLevel = 20;

    static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "OpenSettlers.csproj")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("OpenSettlers.csproj not found above the test output");
    }

    static string CheckedIn() => Path.Combine(RepositoryRoot(), "content", "basic");

    static void Do(Game game, int kind, int x, int y, int[]? directions = null, BuildingType? building = null)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
                Directions = directions,
                Building = building,
            }
        );
        game.Tick();
    }

    // Ticks until the condition holds or the cap is reached, and tells whether it held.
    static bool Until(Game game, int cap, Func<bool> condition)
    {
        for (var tick = 0; tick < cap && !condition(); tick++)
        {
            game.Tick();
        }

        return condition();
    }

    // The construction loop of play/full-loop.play. Returns the failure, or null with the game's digest in digest.
    static string? ConstructionLoop(string folder, out ulong digest)
    {
        digest = 0;
        var tables = new OpenSettlersRuleTables(folder).Read();
        Seed.TryParse(LoopSeed, out var seed, out var problem).Should().BeTrue(because: problem);
        var map = MapGenerator.Generate(tables, seed.ToMapSeed(), MapSize.Offered[0]);
        var game = GameFactory.Create(tables, map, everyPassTurns: true, handsOutGoods: true);

        // The castle holds 5 planks and 4 stones (the first start stock row's 12 and 6 less its own site's 7 and 2): as
        // many planks as the sawmill (3 planks, 2 stones) and the woodcutter's hut (2 planks) need. The sawmill's site at
        // 25,1 has its flag at 26,2, the woodcutter's at 26,4 its flag at 27,5.
        Do(game, CommandKind.PlaceCastle, 24, 3);
        Do(game, CommandKind.PlaceBuilding, 25, 1, building: BuildingType.Sawmill);
        Do(game, CommandKind.PlaceBuilding, 26, 4, building: BuildingType.Woodcutter);
        Do(game, CommandKind.BuildRoad, 25, 4, [5, 0, 5]);
        Do(game, CommandKind.BuildRoad, 25, 4, [1, 0]);
        if (game.Buildings.Count != 3)
        {
            return $"the two sites stand with the castle: {game.Buildings.Count} buildings";
        }

        var sawmill = game.Buildings[1];
        var level = sawmill.Site!.TargetHeight;
        if (game.Map.At(25, 1).Height == level)
        {
            return "the sawmill's ground is level before its digger comes: the loop has no digging";
        }

        // The castle hands its materials out over the roads: it holds no plank afterwards.
        if (!Until(game, LoopCap, () => game.CastleStock.Planks == 0))
        {
            return "the castle's planks never left it for the sites";
        }

        // A third site, a stonecutter's at 23,4 with its flag at 24,5. The castle holds no plank, so the player's plank emergency starts at
        // the next check (docs/rules/emergency-program.md) and two checks later pays the 7 planks the castle's placement set aside back, as the
        // original does (the emulator's warn-timer-ends-planks-paid): the castle's returned planks pay the site, the first stonecutter's, which
        // the emergency lets ask for planks, as well as the sawmill's.
        Do(game, CommandKind.PlaceBuilding, 23, 4, building: BuildingType.Stonecutter);
        Do(game, CommandKind.BuildRoad, 25, 4, [2, 3]);
        var stonecutter = game.Buildings[3];
        var planksPaidBack = false;
        if (
            !Until(
                game,
                LoopCap,
                () =>
                {
                    planksPaidBack |= game.CastleStock.Planks > 0;

                    return !game.Buildings.Any(building => building.Constructing);
                }
            )
        )
        {
            return "a site is still unfinished: "
                + string.Join(", ", game.Buildings.Where(b => b.Constructing).Select(b => b.Type.ToString()));
        }

        if (!planksPaidBack || stonecutter.Constructing)
        {
            return "the castle did not pay its set-aside planks back, or the stonecutter's site stands unfinished";
        }

        if (game.Map.At(25, 1).Height != level)
        {
            return "the digger did not level the sawmill's ground";
        }

        digest = game.Digest();

        return null;
    }

    // A flat layout (castle at 15,10, flag at 16,11) with finished buildings and the roads that join their flags, one
    // carrier to a road, and a lake south of the castle whose nodes hold fish. Returns the game with the layout applied.
    static Game ChainGame(
        string folder,
        int stockLevel,
        (string Type, int X, int Y)[] buildings,
        (int X, int Y, int[] Directions)[] roads,
        bool lake,
        int? jobless = null
    )
    {
        static string Rows(Func<int, int, char> at) =>
            string.Join(
                ",",
                Enumerable
                    .Range(0, 32)
                    .Select(y => $"\"{new string([.. Enumerable.Range(0, 32).Select(x => at(x, y))])}\"")
            );

        var flags = roads
            .SelectMany(road => new[] { (road.X, road.Y), Far(road.X, road.Y, road.Directions) })
            .Where(flag => flag != (16, 11))
            .Distinct();
        // A castle that names its settlers holds the castle settler and those alone, in place of the 20 first settlers.
        var settlers = jobless is { } count ? $",\"settlers\":{{\"jobless\":{count}}}" : "";
        var json =
            "{\"size\":1,\"seed\":\"1234567812345678\","
            + $"\"height\":[{Rows((_, _) => '1')}],"
            + $"\"terrain\":[{Rows((x, y) => lake && y is >= 14 and <= 20 && x is >= 16 and <= 22 ? 'w' : 'g')}],"
            + $"\"lakes\":[{Rows((x, y) => lake && y is >= 15 and <= 19 && x is >= 17 and <= 21 ? 'L' : '.')}],"
            + $"\"castle\":{{\"x\":15,\"y\":10{settlers}}},"
            + $"\"flags\":[{string.Join(",", flags.Select(f => $"{{\"x\":{f.X},\"y\":{f.Y}}}"))}],"
            + $"\"roads\":[{string.Join(",", roads.Select(r => $"{{\"x\":{r.X},\"y\":{r.Y},\"directions\":[{string.Join(",", r.Directions)}]}}"))}],"
            + $"\"settlers\":[{string.Join(",", roads.Select(r => $"{{\"job\":\"carrier\",\"state\":\"waiting-on-road\",\"x\":{r.X},\"y\":{r.Y},\"direction\":{r.Directions[0]}}}"))}],"
            + $"\"buildings\":[{string.Join(",", buildings.Select(b => $"{{\"type\":\"{b.Type}\",\"x\":{b.X},\"y\":{b.Y}}}"))}]}}";
        var read = Layout.Read(json, "basic-chain");
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));
        var map = read.Layout.BuildMap();
        for (var y = 0; y < 32; y++)
        {
            for (var x = 0; x < 32; x++)
            {
                if (map.At(x, y).LakeMark)
                {
                    map.At(x, y).LakeDetail = LakeDetail;
                }
            }
        }

        var game = GameFactory.Create(
            new OpenSettlersRuleTables(folder).Read(),
            map,
            stockLevel,
            everyPassTurns: true,
            handsOutGoods: true
        );
        read.Layout.Apply(game).Should().BeNull();

        return game;
    }

    // The flag a road ends at: the steps of the directions from its start.
    static (int X, int Y) Far(int x, int y, int[] directions) =>
        directions.Aggregate((x, y), (at, d) => (at.x + Direction.Steps[d].Dx, at.y + Direction.Steps[d].Dy));

    // Plays a chain until the castle holds at least gain more of the good than it started with. Returns the failure or null.
    static string? Chain(
        string folder,
        int stockLevel,
        (string Type, int X, int Y)[] buildings,
        (int X, int Y, int[] Directions)[] roads,
        bool lake,
        Good good,
        int gain,
        out ulong digest,
        int? jobless = null
    )
    {
        var game = ChainGame(folder, stockLevel, buildings, roads, lake, jobless);
        var start = game.CastleStock.Count(good);
        var held = Until(game, ChainCap, () => game.CastleStock.Count(good) >= start + gain);
        digest = game.Digest();

        return held
            ? null
            : $"{string.Join("+", buildings.Select(b => b.Type))}: {start} of good {good.Name} after {ChainCap} ticks";
    }

    // The castle's flag at 16,11 to the flag of a building at (x, 10) three steps east, and so on east.
    static readonly (int X, int Y, int[] Directions) CastleEast = (16, 11, [0, 0, 0]);
    static readonly (int X, int Y, int[] Directions) NextEast = (19, 11, [0, 0, 0]);

    // The farm's flag at 19,14 three steps north to the mill's flag at 19,11.
    static readonly (int X, int Y, int[] Directions) FarmNorth = (19, 14, [5, 5, 5]);

    static readonly (string Type, int X, int Y)[] BreadBuildings =
    [
        ("farm", 18, 13),
        ("mill", 18, 10),
        ("baker", 21, 10),
    ];

    static readonly (int X, int Y, int[] Directions)[] BreadRoads = [CastleEast, NextEast, FarmNorth];

    static string? Bread(string folder, out ulong digest, string? missing = null) =>
        Chain(
            folder,
            stockLevel: 0,
            buildings: [.. BreadBuildings.Where(building => building.Type != missing)],
            roads: BreadRoads,
            lake: false,
            good: Good.Bread,
            gain: 2,
            out digest,
            jobless: 6
        );

    static string? PigFarmAndButcher(string folder, out ulong digest) =>
        Chain(
            folder,
            stockLevel: GrainLevel,
            buildings: [("pig-farm", 18, 10), ("butcher", 21, 10)],
            roads: [CastleEast, NextEast],
            lake: false,
            good: Good.Meat,
            gain: 2,
            out digest
        );

    static string? Fisher(string folder, out ulong digest) =>
        Chain(
            folder,
            stockLevel: 0,
            buildings: [("fisher-hut", 18, 10)],
            roads: [CastleEast],
            lake: true,
            good: Good.Fish,
            gain: 2,
            out digest
        );

    // Every loop in turn; the first failure, or null. A file the reader refuses is a failure, with its message.
    static string? Failure(string folder)
    {
        try
        {
            return ConstructionLoop(folder, out _)
                ?? Bread(folder, out _)
                ?? PigFarmAndButcher(folder, out _)
                ?? Fisher(folder, out _);
        }
        catch (InvalidDataException e)
        {
            return $"refused: {e.Message}";
        }
    }

    // A copy of the checked-in rule files in a temporary folder, which a test edits and plays.
    sealed class RuleFolder : IDisposable
    {
        public RuleFolder()
        {
            Root = Path.Combine(Path.GetTempPath(), "open-settlers-play-" + Guid.NewGuid().ToString("N"));
            foreach (var file in OpenSettlersRuleTables.Files)
            {
                var target = Path.Combine(Root, file);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(CheckedIn(), file), target);
            }
        }

        public string Root { get; }

        public void Replace(string file, string find, string replacement)
        {
            var path = Path.Combine(Root, file);
            var text = File.ReadAllText(path);
            text.Should().Contain(find, because: $"the fixture edit {find} is not in {file}");
            File.WriteAllText(path, text.Replace(find, replacement));
        }

        public void ReplacePattern(string file, string pattern, string replacement)
        {
            var path = Path.Combine(Root, file);
            var text = File.ReadAllText(path);
            var edited = Regex.Replace(text, pattern, replacement, RegexOptions.Singleline);
            edited.Should().NotBe(text, because: $"the pattern {pattern} is not in {file}");
            File.WriteAllText(path, edited);
        }

        public void Dispose() => Directory.Delete(Root, true);
    }

    // A layout's good is given by its stable name: under the basic set, whose catalog holds no original codes, the carrier lines
    // the log up with the log's rank and the good reads its request class.
    [TestMethod]
    public void ALayoutGoodOnTheBasicSetReadsItsTransportPriorityAndRequestClass()
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: """

                "castle": {"x": 10, "y": 10},
                "flags": [{"x": 14, "y": 11}],
                "goods": [{"x": 14, "y": 11, "place": 0, "good": "log"}]
                """
            ),
            "good.jsonc"
        );
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));
        var tables = new OpenSettlersRuleTables(CheckedIn()).Read();
        var game = GameFactory.Create(tables, read.Layout.BuildMap(), 0);
        read.Layout.Apply(game).Should().BeNull();

        var placed = game.Flags[game.Flags.SlotAt(14, 11)].Places[0].Good;

        tables.TransportPriority(placed).Should().Be(tables.TransportPriority(Good.Log));
        tables.TransportPriority(placed).Should().NotBe(0, because: "the log is lined up");
        tables.ClassOfGood(placed).Should().NotBeNull(because: "the log has a request class");
    }

    [TestMethod]
    public void OneLayoutWithGoodsByStableNameOpensUnderBothContentSets()
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: """

                "castle": {"x": 10, "y": 10},
                "flags": [{"x": 14, "y": 11}],
                "goods": [{"x": 14, "y": 11, "place": 0, "good": "shield"}, {"x": 14, "y": 11, "place": 1, "good": "plank"}]
                """
            ),
            "both.jsonc"
        );
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));

        foreach (var tables in new[] { new OpenSettlersRuleTables(CheckedIn()).Read(), MadeProgram.Made() })
        {
            var game = GameFactory.Create(tables, read.Layout.BuildMap(), 0);

            read.Layout.Apply(game).Should().BeNull();
            var places = game.Flags[game.Flags.SlotAt(14, 11)].Places;
            ((places[0].Good, places[1].Good)).Should().Be((new Good { Name = "shield" }, Good.Plank));
        }
    }

    [TestMethod]
    public void TheConstructionLoopPlaysOnTheCheckedInFilesUntilTheThirdSiteIsBuiltFromThePlanksTheCastlePaidBack()
    {
        ConstructionLoop(CheckedIn(), out _).Should().BeNull();
    }

    // The cheapest food building (the fisher's hut: 2 planks, no stone) placed as a site by command on the loop's map, with the
    // castle's stock paying its needs and the builder's blows finishing it.
    [TestMethod]
    public void AFoodBuildingBuiltByCommandIsFinishedFromTheBasicStock()
    {
        var tables = new OpenSettlersRuleTables(CheckedIn()).Read();
        Seed.TryParse(LoopSeed, out var seed, out var problem).Should().BeTrue(because: problem);
        var game = GameFactory.Create(
            tables,
            MapGenerator.Generate(tables, seed.ToMapSeed(), MapSize.Offered[0]),
            everyPassTurns: true,
            handsOutGoods: true
        );

        Do(game, CommandKind.PlaceCastle, 24, 3);
        Do(game, CommandKind.PlaceBuilding, 26, 4, building: BuildingType.Fisher);
        Do(game, CommandKind.BuildRoad, 25, 4, [1, 0]);
        var fisher = game.Buildings[1];

        fisher.Type.Should().Be(BuildingType.Fisher);
        fisher.Constructing.Should().BeTrue(because: "the site starts unfinished");
        Until(game, LoopCap, () => !fisher.Constructing).Should().BeTrue(because: "the fisher's site never finished");
    }

    // A storehouse built by command on the loop's map from the basic stock, at the sawmill's spot (a large site, which the digger levels
    // first): the castle pays its 4 planks and 2 stones, and once it stands its first turn takes its item and its keeper, a carrier the
    // castle sends, marks its flag and makes it a storage.
    [TestMethod]
    public void AStorehouseBuiltByCommandOnTheBasicSetBecomesAStorageWhenItsKeeperHasArrived()
    {
        var tables = new OpenSettlersRuleTables(CheckedIn()).Read();
        Seed.TryParse(LoopSeed, out var seed, out var problem).Should().BeTrue(because: problem);
        var game = GameFactory.Create(
            tables,
            MapGenerator.Generate(tables, seed.ToMapSeed(), MapSize.Offered[0]),
            everyPassTurns: true,
            handsOutGoods: true
        );

        Do(game, CommandKind.PlaceCastle, 24, 3);
        Do(game, CommandKind.PlaceBuilding, 25, 1, building: BuildingType.Storehouse);
        Do(game, CommandKind.BuildRoad, 25, 4, [5, 0, 5]);
        var store = game.Buildings.Single(building => building.Type == BuildingType.Storehouse);

        Until(game, ChainCap, () => game.Flags[store.Flag].IsStorage)
            .Should()
            .BeTrue(because: "the keeper never arrived");

        store.Constructing.Should().BeFalse();
        game.Storages.Count.Should().Be(2, because: "the castle's item and the storehouse's");
        game.Storages[1].BuildingSlot.Should().Be(game.Buildings.ToList().IndexOf(store));
    }

    // Each military type built by command on the loop's map from the basic stock: the guard hut at the woodcutter's spot (a small site, no
    // digger), the watchtower and the large castle at the sawmill's (a large site, which the digger levels first). The castle pays the needs
    // and the site finishes as a military building: no worker inside, no storage, and the first castle is still the one castle.
    [TestMethod]
    [DataRow("guard-hut", 26, 4, 27, 5)]
    [DataRow("watchtower", 25, 1, 26, 2)]
    [DataRow("large-castle", 25, 1, 26, 2)]
    public void AMilitaryBuildingBuiltByCommandIsFinishedFromTheBasicStock(
        string name,
        int x,
        int y,
        int flagX,
        int flagY
    )
    {
        var tables = new OpenSettlersRuleTables(CheckedIn()).Read();
        var type = tables.Catalog.Buildings.Single(entry => entry.Name == name).Name;
        Seed.TryParse(LoopSeed, out var seed, out var problem).Should().BeTrue(because: problem);
        var game = GameFactory.Create(
            tables,
            MapGenerator.Generate(tables, seed.ToMapSeed(), MapSize.Offered[0]),
            everyPassTurns: true,
            handsOutGoods: true
        );
        Do(game, CommandKind.PlaceCastle, 24, 3);
        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Stones;
        var building = new BuildingType { Name = type };

        Do(game, CommandKind.PlaceBuilding, x, y, building: building);
        game.Buildings.Count.Should().Be(2, because: "the site stands with the castle");
        var site = game.Buildings[1];
        var large = tables.SizeOf(building) == BuildingSize.Large;
        ((int)site.Progress).Should().Be(large ? 0 : 1, because: "only a large site waits for its digger");
        Do(game, CommandKind.BuildRoad, 25, 4, large ? [5, 0, 5] : [1, 0]);
        var target = site.Site!.TargetHeight;
        if (large)
        {
            game.Map.At(x, y).Height.Should().NotBe(target, because: "the ground is not level before the digger comes");
        }

        Until(game, LoopCap, () => !site.Constructing).Should().BeTrue(because: $"the {name} site never finished");

        game.CastleStock.Planks.Should()
            .Be(planks - tables.NeedsOf(building).Planks, because: "the castle paid the planks");
        // A building that takes the castle's last stone starts the player's stone emergency, which pays the 2 stones the castle's placement
        // set aside back (docs/rules/emergency-program.md).
        var left = stones - tables.NeedsOf(building).Stones;
        game.CastleStock.Stones.Should()
            .Be(
                left == 0 ? 2 : left,
                because: "the castle paid the stones, and got its set-aside 2 back where it ran out"
            );
        if (large)
        {
            game.Map.At(x, y).Height.Should().Be(target, because: "the digger levelled the ground");
        }

        site.WorkerInside.Should().BeFalse(because: "a finished military building holds no knight yet");
        game.Buildings[0].Type.Should().Be(BuildingType.Castle);
        game.Buildings.Count(candidate => candidate.Type == BuildingType.Castle).Should().Be(1);
        game.Flags[site.Flag].X.Should().Be(flagX);
        game.Flags[site.Flag].Y.Should().Be(flagY);
    }

    // The settler supply at rate 40, a period of 125 passes, on the loop's map: the castle's start stock holds swords and shields beyond
    // those of the first settlers, so the knight the second try owes is made from one of each, and the first new settler is without a job.
    [TestMethod]
    public void TheSettlerSupplyMakesASettlerWithoutAJobAndTheKnightItOwesOnTheBasicSet()
    {
        var tables = new OpenSettlersRuleTables(CheckedIn()).Read();
        Seed.TryParse(LoopSeed, out var seed, out var problem).Should().BeTrue(because: problem);
        var game = GameFactory.Create(
            tables,
            MapGenerator.Generate(tables, seed.ToMapSeed(), MapSize.Offered[0]),
            settlerSupply: true,
            settlerRate: SettlerSupply.HighestRate
        );
        Do(game, CommandKind.PlaceCastle, 24, 3);
        var count = game.Settlers.Count;
        var swords = game.CastleStock.Count(Good.Sword);
        var shields = game.CastleStock.Count(Good.Shield);
        swords.Should().BePositive(because: "the start stock holds swords beyond the first settlers'");

        for (var pass = 0; pass < 2 * 125 + 1; pass++)
        {
            game.Tick();
        }

        game.Settlers.Skip(count)
            .Select(settler => settler.Job)
            .ToArray()
            .Should()
            .Equal([new Jobless(), new Knight(0)]);
        game.SupplyState!.KnightsOwed.Should().Be(0, because: "the knight the second try owes is made");
        game.CastleStock.Count(Good.Sword).Should().Be(swords - 1, because: "the knight takes a sword");
        game.CastleStock.Count(Good.Shield).Should().Be(shields - 1, because: "the knight takes a shield");
    }

    [TestMethod]
    public void FarmMillAndBakerGiveBreadFromTheFarmsGrainInOneGame()
    {
        var start = ChainGame(CheckedIn(), 0, BreadBuildings, BreadRoads, lake: false, jobless: 6).CastleStock;
        ((start.Count(Good.Grain), start.Count(Good.Flour), start.Count(Good.Bread)))
            .Should()
            .Be((0, 0, 0), because: "the castle starts with no grain, flour, or bread");

        Bread(CheckedIn(), out _).Should().BeNull();
    }

    [TestMethod]
    [DataRow("farm", "mill+baker")]
    [DataRow("mill", "farm+baker")]
    [DataRow("baker", "farm+mill")]
    public void TheBreadChainWithALinkMissingGivesNoBread(string missing, string left)
    {
        Bread(CheckedIn(), out _, missing).Should().Be($"{left}: 0 of good bread after {ChainCap} ticks");
    }

    // INV-0001: a castle whose layout names no settlers holds the recovered 20 first settlers, the road's carrier among them.
    [TestMethod]
    public void AChainGameWhoseCastleNamesNoSettlersHoldsTheTwentyFirstSettlers()
    {
        var game = ChainGame(CheckedIn(), 0, [("fisher-hut", 18, 10)], [CastleEast], lake: true);

        game.Settlers.Count.Should().Be(20);
    }

    [TestMethod]
    public void PigFarmAndButcherGiveMeatToTheCastle()
    {
        PigFarmAndButcher(CheckedIn(), out _).Should().BeNull();
    }

    // A charcoal burner: the castle starts with no coal, so the only coal in the game is the burner's.
    [TestMethod]
    public void ACharcoalBurnerMakesCoalOfTheCastlesLogsAndTheCoalGoesToTheCastle()
    {
        var game = ChainGame(CheckedIn(), 0, [("charcoal-burner", 18, 10)], [CastleEast], lake: false, jobless: 3);
        var logs = game.CastleStock.Count(Good.Log);

        game.CastleStock.Count(Good.Coal).Should().Be(0, because: "the castle starts with no coal");
        Until(game, ChainCap, () => game.CastleStock.Count(Good.Coal) >= 1)
            .Should()
            .BeTrue(because: "coal reaches the castle");
        game.CastleStock.Count(Good.Log).Should().BeLessThan(logs, because: "the burner took logs from the castle");
        game.Settlers.Any(settler => settler.Job is ConverterWorker)
            .Should()
            .BeTrue(because: "a jobless settler took the job");
    }

    // A charcoal burner and the smelter beside it.
    [TestMethod]
    public void TheCoalOfACharcoalBurnerServesASmeltersRequestForCoalAsAMinesCoalDoes()
    {
        var game = ChainGame(
            CheckedIn(),
            0,
            [("charcoal-burner", 18, 10), ("iron-smelter", 21, 10)],
            [CastleEast, NextEast],
            lake: false,
            // The castle wants 3 defenders (the basic set's start value): with the swords and shields below it makes knights of 3 jobless
            // settlers. Without them its handler would take the jobless settler at its turn each pass and no building could ask for one.
            jobless: 7
        );
        for (var weapon = 0; weapon < 3; weapon++)
        {
            game.CastleStock.Add(Good.Sword);
            game.CastleStock.Add(Good.Shield);
        }

        var smelter = game.Buildings.Single(building => building.Type == BuildingType.IronSmelter);
        var counter = game.Tables.FillCounterOf(Good.Coal);

        Until(game, ChainCap, () => smelter.FillOf(counter) >= 1)
            .Should()
            .BeTrue(because: "the burner's coal is delivered to the smelter");
        game.CastleStock.Count(Good.Coal).Should().Be(0, because: "the coal did not stay in the castle");
    }

    [TestMethod]
    public void TheFisherGivesFishToTheCastle()
    {
        Fisher(CheckedIn(), out _).Should().BeNull();
    }

    [TestMethod]
    public void EveryLoopGivesTheSameDigestOnEveryRun()
    {
        var first = new List<ulong>();
        var second = new List<ulong>();
        foreach (var digests in new[] { first, second })
        {
            ConstructionLoop(CheckedIn(), out var loop).Should().BeNull();
            Bread(CheckedIn(), out var bread).Should().BeNull();
            PigFarmAndButcher(CheckedIn(), out var meat).Should().BeNull();
            Fisher(CheckedIn(), out var fish).Should().BeNull();
            digests.AddRange([loop, bread, meat, fish]);
        }

        second.Should().Equal(first);
    }

    [TestMethod]
    public void TheLoopsPlayOnAnUntouchedCopyOfTheFiles()
    {
        using var folder = new RuleFolder();

        Failure(folder.Root).Should().BeNull();
    }

    // A content set made for the map sizes 1 to 3 names no scan window above 64x64.
    [TestMethod]
    public void AContentSetWithTheScanWindowsOfThreeSizesPlaysOnItsOwnAndOnTheLargestMap()
    {
        using var folder = new RuleFolder();
        folder.ReplacePattern(OpenSettlersRuleTables.WorldFile, "\"(128|256|512)x[0-9]+\": [0-9]+,", "");
        var tables = new OpenSettlersRuleTables(folder.Root).Read();

        ((int)tables.ScanWindow(8)).Should().Be(tables.ScanWindow(3));
        MapSizeGameTests.BuildsAHut(tables, 3, 63, 59, 0);
        MapSizeGameTests.BuildsAHut(tables, 8, 500, 255, 0);
    }

    [TestMethod]
    public void AZeroStepTimeFailsTheLoops()
    {
        using var folder = new RuleFolder();
        folder.Replace(OpenSettlersRuleTables.WorldFile, "\"0\": 64,", "\"0\": 0,");

        Failure(folder.Root).Should().StartWith("refused: rules/world.jsonc: stepTimes.0: ");
    }

    [TestMethod]
    public void AZeroRoadCapacityFailsTheLoops()
    {
        using var folder = new RuleFolder();
        folder.Replace(OpenSettlersRuleTables.WorldFile, "    1, // A short road", "    0, // A short road");

        Failure(folder.Root).Should().StartWith("refused: rules/world.jsonc: roadCapacities[0]: ");
    }

    [TestMethod]
    public void AZeroBlowStepFailsTheLoops()
    {
        using var folder = new RuleFolder();
        folder.ReplacePattern(OpenSettlersRuleTables.BuildingsFile, "(\"sawmill\".*?\"firstHalf\": )20", "${1}0");

        Failure(folder.Root).Should().StartWith("refused: rules/buildings.jsonc: buildings.sawmill.blows.firstHalf: ");
    }

    [TestMethod]
    public void AnEmptyDistributionOrderFailsTheLoops()
    {
        using var folder = new RuleFolder();
        folder.ReplacePattern(
            OpenSettlersRuleTables.GoodsFile,
            "\"distribution\": \\[.*?\\n  \\],",
            "\"distribution\": [[], [], []],"
        );

        Failure(folder.Root).Should().Be("the castle's planks never left it for the sites");
    }
}
