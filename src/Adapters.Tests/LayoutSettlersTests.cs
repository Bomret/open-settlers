using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using static OpenSettlers.Adapters.Testing.LayoutGames;
using static OpenSettlers.Domain.Testing.MadeProgram;

namespace OpenSettlers.Tests;

// A layout's settlers and goods entries (docs/rules/layouts.md). The map is flat grass: the castle stands at 10,10 with its
// flag (slot 0) at 11,11; a flag at 14,11 (slot 1) is three steps east of it, and the hut at 13,10 ties to that flag.
[TestClass]
public sealed class LayoutSettlersTests
{
    const string Built = """
        "castle": {"x": 10, "y": 10},
        "flags": [{"x": 14, "y": 11}],
        "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}],
        "buildings": [{"type": "woodcutter-hut", "x": 13, "y": 10}],
        """;

    const string Carrier = """{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11, "direction": 0}""";

    // Trees (code 8) on the nodes of the hut's reach that lie east of its flag, on its row or the next two, where the walk goes
    // straight on over open ground.
    static readonly (int X, int Y)[] Trees =
    [
        .. Spiral
            .Offsets.Skip(1)
            .Take(128)
            .Select(o => (13 + o.Dx, 10 + o.Dy))
            .Where(n => n.Item1 >= 16 && n.Item2 is >= 10 and <= 12),
    ];

    static readonly string Tree =
        "[" + string.Join(", ", Trees.Select(n => $"{{\"x\": {n.X}, \"y\": {n.Y}, \"code\": 8}}")) + "]";

    static Layout Read(string extra, string objects = "[]")
    {
        var read = Layout.Read(LayoutText.Text(objects: objects, extra: "\n" + extra), "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));

        return read.Layout!;
    }

    static string[] Problems(string extra) =>
        [.. Layout.Read(LayoutText.Text(extra: "\n" + extra), "test.jsonc").Problems];

    static Game Applied(string extra, string objects = "[]")
    {
        var layout = Read(extra, objects);
        var game = NewGame(layout);
        layout.Apply(game).Should().BeNull();

        return game;
    }

    static string? Refused(string extra)
    {
        var layout = Read(extra);

        return layout.Apply(NewGame(layout));
    }

    // Whether a layout stands a worker in a finished building of the type: the game's public setup asks for one on a node with no
    // building (0,0), which it refuses where the type's worker stands in the hut and passes over with no answer where he does not.
    static bool StandsWorker(Game game, BuildingType type) => game.StandWorkerInFinishedHut(type, 0, 0) is not null;

    static void Run(Game game, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            game.Tick();
        }
    }

    [TestMethod]
    public void AFinishedWoodcutterEntryStandsHisWorkerInTheDoorAndTheCastleHoldsNoOtherWoodcutter()
    {
        var game = Applied(Built);

        var worker = game.Settlers.Single(settler => settler.Job == new Woodcutter());
        worker.Activity.Should().BeAssignableTo<Door>();
        (((int, int))((worker.X, worker.Y))).Should().Be((13, 10));
        (game.Buildings[1].WorkerInside && !game.Buildings[1].WorkerOnTheWay).Should().BeTrue();
        game.Buildings[1].Worker.Should().Be(game.Settlers.ToList().IndexOf(worker));
        game.CastleWaitingSlot(new Woodcutter()).Should().BeNull();
    }

    [TestMethod]
    public void AFinishedMillEntryStandsAMillerMadeOfASettlerWithoutAJobInItsDoorAndHeAsksForGrainAtHisNextTurn()
    {
        var layout = Read(Built.Replace("\"woodcutter-hut\"", "\"mill\""));
        var game = GameFactory.Create(
            MadeTables(
                workers: MadeProgram.MadeWorkers(mill: true),
                goodClasses: ConstructionTables.Classes(),
                millRankBase: ConstructionTables.MillRankBase
            ),
            layout.BuildMap()
        );

        layout.Apply(game).Should().BeNull();

        var miller = game.Settlers.Single(settler => settler.Job == new Miller());
        miller.Activity.Should().BeAssignableTo<Door>();
        (((int, int))((miller.X, miller.Y))).Should().Be((13, 10));
        (game.Buildings[1].WorkerInside && !game.Buildings[1].WorkerOnTheWay).Should().BeTrue();
        StandsWorker(game, BuildingType.Mill).Should().BeTrue();
        Run(game, 200);
        miller.Activity.Code.Should().Be(new Grinds { Phase = 0 }.Code, because: "he waits for grain in the mill");
        game.Flags[1].RequestOf(RequestWord.First).Asks.Should().Be(ConstructionTables.GrainClass);
        game.Flags[1].RequestOf(RequestWord.First).Rank.Should().Be(ConstructionTables.MillRankBase);
    }

    [TestMethod]
    public void AFinishedFisherEntryStandsHisWorkerInTheDoorAndHeGoesOnToLookForAShore()
    {
        var game = Applied(Built.Replace("woodcutter-hut", "fisher-hut"));

        var worker = game.Settlers.Single(settler => settler.Job == new Fisher() && settler.Activity is Door);
        (((int, int))((worker.X, worker.Y))).Should().Be((13, 10));
        (game.Buildings[1].WorkerInside && !game.Buildings[1].WorkerOnTheWay).Should().BeTrue();
        game.Buildings[1].Worker.Should().Be(game.Settlers.ToList().IndexOf(worker));

        Run(game, 200);

        worker.Activity.Should().BeAssignableTo<LooksForWater>();
    }

    [TestMethod]
    public void AFinishedBakerEntryStandsABakerMadeOfASettlerWithoutAJobInItsDoorAndHeAsksForFlourAtHisNextTurn()
    {
        var layout = Read(Built.Replace("\"woodcutter-hut\"", "\"baker\""));
        var game = GameFactory.Create(
            MadeTables(workers: MadeProgram.MadeWorkers(baker: true), goodClasses: ConstructionTables.Classes()),
            layout.BuildMap()
        );

        layout.Apply(game).Should().BeNull();

        var baker = game.Settlers.Single(settler => settler.Job == new Baker());
        baker.Activity.Should().BeAssignableTo<Door>();
        (((int, int))((baker.X, baker.Y))).Should().Be((13, 10));
        (game.Buildings[1].WorkerInside && !game.Buildings[1].WorkerOnTheWay).Should().BeTrue();
        StandsWorker(game, BuildingType.Baker).Should().BeTrue();
        Run(game, 200);
        baker.Activity.Code.Should().Be(new Bakes { Phase = 0 }.Code, because: "he waits for flour in the bakery");
        game.Flags[1].RequestOf(RequestWord.First).Asks.Should().Be(ConstructionTables.FlourClass);
        ((int)game.Flags[1].RequestOf(RequestWord.First).Rank).Should().Be(0xff);
    }

    [TestMethod]
    public void AFinishedButcherEntryStandsAButcherMadeOfASettlerWithoutAJobAndTheKnifeFromTheCastlesStock()
    {
        var knife = TestCatalog.GoodOf(19);
        var workers = MadeProgram.MadeWorkers();
        workers[TestCatalog.CodeOf(BuildingType.Butcher)] = new WorkerRequest { Job = new Butcher(), Tool = knife };
        var layout = Read(Built.Replace("\"woodcutter-hut\"", "\"butcher\""));
        var game = GameFactory.Create(
            MadeTables(workers: workers, goodClasses: ConstructionTables.Classes()),
            layout.BuildMap()
        );

        var control = GameFactory.Create(
            MadeTables(workers: MadeProgram.MadeWorkers(), goodClasses: ConstructionTables.Classes()),
            layout.BuildMap()
        );
        layout.Apply(control).Should().BeNull();

        layout.Apply(game).Should().BeNull();
        game.CastleStock.Count(knife)
            .Should()
            .Be(control.CastleStock.Count(knife) - 1, because: "the castle gave up one knife for the butcher");

        var butcher = game.Settlers.Single(settler => settler.Job == new Butcher());
        butcher.Activity.Should().BeAssignableTo<Door>();
        (((int, int))((butcher.X, butcher.Y))).Should().Be((13, 10));
        (game.Buildings[1].WorkerInside && !game.Buildings[1].WorkerOnTheWay).Should().BeTrue();
        StandsWorker(game, BuildingType.Butcher).Should().BeTrue();
        Run(game, 200);
        butcher
            .Activity.Code.Should()
            .Be(new Butchers { Working = false }.Code, because: "he waits for a pig in the shop");
        game.Flags[1].RequestOf(RequestWord.First).Asks.Should().Be(ConstructionTables.PigClass);
        ((int)game.Flags[1].RequestOf(RequestWord.First).Rank).Should().Be(0xff);
    }

    [TestMethod]
    public void AFinishedPigFarmEntryStandsAPigFarmerMadeOfASettlerWithoutAJobInItsDoorAndHeAsksForGrainAtHisNextTurn()
    {
        var layout = Read(Built.Replace("\"woodcutter-hut\"", "\"pig-farm\""));
        var game = GameFactory.Create(
            MadeTables(
                workers: MadeProgram.MadeWorkers(pigFarm: true),
                goodClasses: ConstructionTables.Classes(),
                jobData: ConstructionTables.PigData(),
                distributionDefaults: MadeProgram.RankDefaults(0, 0, ConstructionTables.PigRankBase)
            ),
            layout.BuildMap()
        );

        layout.Apply(game).Should().BeNull();

        var farmer = game.Settlers.Single(settler => settler.Job == new PigFarmer());
        farmer.Activity.Should().BeAssignableTo<Door>();
        (((int, int))((farmer.X, farmer.Y))).Should().Be((13, 10));
        (game.Buildings[1].WorkerInside && !game.Buildings[1].WorkerOnTheWay).Should().BeTrue();
        StandsWorker(game, BuildingType.PigFarm).Should().BeTrue();
        Run(game, 200);
        farmer
            .Activity.Code.Should()
            .Be(new TendsPigs { Phase = 0 }.Code, because: "he waits for grain in the pig farm");
        game.Buildings[1].FillHigh.Should().Be(1, because: "the farm holds one pig");
        game.Flags[1].RequestOf(RequestWord.First).Asks.Should().Be(ConstructionTables.GrainClass);
        game.Flags[1].RequestOf(RequestWord.First).Rank.Should().Be(ConstructionTables.PigRankBase);
    }

    [TestMethod]
    public void ALayoutStandsAWorkerOnlyInTheHutOfAJobWhoseRulesLetItsSettlerStandInTheHut()
    {
        var game = Applied(Built);

        new[]
        {
            BuildingType.Woodcutter,
            BuildingType.Stonecutter,
            BuildingType.Forester,
            BuildingType.Fisher,
            BuildingType.Sawmill,
            BuildingType.Castle,
            BuildingType.Storehouse,
        }
            .Select(type => StandsWorker(game, type))
            .ToArray()
            .Should()
            .Equal([true, true, true, true, false, false, true]);
    }

    [TestMethod]
    public void ACarrierPlacedOnARoadIsTheSettlerTheCastlesWaitingListNamesWhereItNamesOne()
    {
        var jobless = new Jobless();
        var game = Applied("\"castle\": {\"x\": 10, \"y\": 10},");
        Run(game, 3000);
        foreach (
            var (kind, x, directions) in new[]
            {
                (CommandKind.PlaceFlag, 14, (int[]?)null),
                (CommandKind.BuildRoad, 11, [0, 0, 0]),
            }
        )
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = kind,
                    X = x,
                    Y = 11,
                    Directions = directions,
                }
            );
            game.ApplyCommands();
        }

        var waiting = game.CastleWaitingSlot(jobless)!.Value;
        var lowest = game
            .Settlers.ToList()
            .FindIndex(settler => settler.Job == jobless && settler.Activity is WaitsInCastle);
        (waiting > lowest && lowest > 0)
            .Should()
            .BeTrue(because: $"the list names {waiting}, the lowest waiting settler is {lowest}");

        game.PlaceCarrierOnRoad(11, 11, 0).Should().BeNull();

        game.Settlers[waiting].Activity.Should().BeAssignableTo<WaitsAtFlag>();
        game.Settlers[lowest].Activity.Should().BeAssignableTo<WaitsInCastle>();
    }

    [TestMethod]
    public void APlacedWoodcutterComesOutAndFellsATreeAndNoSecondWoodcutterLeavesForTheHut()
    {
        var game = Applied(Built, Tree);
        var leftTheCastle = false;

        for (var tick = 0; tick < 4000; tick++)
        {
            game.Tick();
            // A settler sent to a building; the road's own carrier leaves for its road.
            leftTheCastle |= game.Settlers.Any(settler => settler.Activity is Leaving { Errand: ToBuilding });
        }

        leftTheCastle.Should().BeFalse();
        Trees.Any(tree => game.Map.At(tree.X, tree.Y).Object.Code != 8).Should().BeTrue();
        game.Buildings[1].WorkerOnTheWay.Should().BeFalse();
        game.Settlers.Count(settler => settler.Job == new Woodcutter()).Should().Be(1);
    }

    [TestMethod]
    public void ACarrierPlacedOnARoadWaitsNextToItsFarFlagAndTheRoadCountsItsCarrier()
    {
        var game = Applied(Built + $"\"settlers\": [{Carrier}]");

        var carrier = game.Settlers.Single(settler => settler.Job == new Carrier());
        var waiting = (WaitsAtFlag)carrier.Activity;
        (((int, int))((carrier.X, carrier.Y))).Should().Be((13, 11));
        (((int, Direction))((waiting.Flag, waiting.Direction))).Should().Be((1, new Direction { Value = 3 }));
        game.Flags[0].Side(0).Carriers.Should().Be(1);
        game.Flags[1].Side(3).Carriers.Should().Be(1);
        game.Flags[0].Side(0).CarrierOnTheWay.Should().BeFalse();
    }

    [TestMethod]
    public void ACarrierPlacedOnARoadCarriesAGoodFromTheFarFlagIntoTheCastle()
    {
        var game = Applied(
            Built + $"\"settlers\": [{Carrier}], \"goods\": [{{\"x\": 14, \"y\": 11, \"place\": 0, \"good\": \"log\"}}]"
        );
        var before = game.CastleStock.Logs;

        Run(game, 20000);

        game.CastleStock.Logs.Should().Be(before + 1);
    }

    [TestMethod]
    public void AGoodIsPutOnThePlaceOfTheFlagWithNoDestination()
    {
        var game = Applied(Built + "\"goods\": [{\"x\": 14, \"y\": 11, \"place\": 2, \"good\": \"log\"}]");

        game.Flags[1].Places[2].Good.Should().Be(Good.Log);
        game.Flags[1].Places[0].IsEmpty.Should().BeTrue();
        game.Flags[1].NeedsGoodsTurn.Should().BeTrue();
    }

    static string CarrierAt(int x, int direction, int y = 11) =>
        $$"""{"job": "carrier", "state": "waiting-on-road", "x": {{x}}, "y": {{y}}, "direction": {{direction}}}""";

    [TestMethod]
    public void AWoodcutterEntryWhenTheCastleHoldsOnlyOneWoodcutterFailsTheLoadAtTheSecondHut()
    {
        var problem = Refused(
            Built.Replace(
                "\"buildings\": [{\"type\": \"woodcutter-hut\", \"x\": 13, \"y\": 10}]",
                "\"buildings\": [{\"type\": \"woodcutter-hut\", \"x\": 13, \"y\": 10}, {\"type\": \"woodcutter-hut\", \"x\": 17, \"y\": 10}]"
            )
        );

        problem.Should().Be("test.jsonc: buildings[1]: the castle holds no woodcutter for the building");
    }

    // A woodcutter entry for a hut with a settler on its door or flag is in the class of the same name in src/Application.Tests: it
    // stands the settler there through the settlers' movement, which is internal to the application.

    [TestMethod]
    [DataRow("sawmill")]
    public void AFinishedEntryOfAnotherTypeStandsWithNoWorker(string type)
    {
        var game = Applied(
            Built.Replace(
                "\"type\": \"woodcutter-hut\", \"x\": 13, \"y\": 10",
                $"\"type\": \"{type}\", \"x\": 13, \"y\": 10"
            )
        );

        (game.Buildings[1].WorkerInside || game.Buildings[1].WorkerOnTheWay).Should().BeFalse();
        game.Settlers.Count(s => s.Job == new Woodcutter() && s.Activity is WaitsInCastle).Should().Be(1);
    }

    [TestMethod]
    [DataRow("sawmill", 13, 10, DisplayName = "a finished sawmill")]
    [DataRow("woodcutter-hut", 10, 10, DisplayName = "the castle")]
    public void AWorkerForAFinishedBuildingOfAJobWhoseSettlerDoesNotStandInTheHutIsRefusedNamingTheJobsThatDo(
        string type,
        int x,
        int y
    )
    {
        var game = Applied(
            Built.Replace(
                "\"type\": \"woodcutter-hut\", \"x\": 13, \"y\": 10",
                $"\"type\": \"{type}\", \"x\": 13, \"y\": 10"
            )
        );

        game.StandWorkerInFinishedHut(BuildingType.Woodcutter, x, y)
            .Should()
            .Be(
                "no finished woodcutter's, stonecutter's, pig farmer's, miller's, forester's, fisher's, farmer's, butcher's, boat builder's, or baker's building stands on the node"
            );
    }

    [TestMethod]
    public void AWorkerForAWoodcuttersSiteIsRefused()
    {
        var game = Applied(Built.Replace("\"buildings\": [{\"type\": \"woodcutter-hut\", \"x\": 13, \"y\": 10}],", ""));
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = 13,
                Y = 10,
                Building = BuildingType.Woodcutter,
            }
        );
        game.Tick();
        game.Buildings[1].Constructing.Should().BeTrue();

        game.StandWorkerInFinishedHut(BuildingType.Woodcutter, 13, 10)
            .Should()
            .Be(
                "no finished woodcutter's, stonecutter's, pig farmer's, miller's, forester's, fisher's, farmer's, butcher's, boat builder's, or baker's building stands on the node"
            );
    }

    [TestMethod]
    public void ACarrierForARoadTheLayoutDoesNotBuildFailsTheLoadNamingTheReason()
    {
        var roadless = Built.Replace("\"roads\": [{\"x\": 11, \"y\": 11, \"directions\": [0, 0, 0]}],", "");

        Refused(roadless + $"\"settlers\": [{Carrier}]")
            .Should()
            .Be("test.jsonc: settlers[0]: no land road leaves a flag there in that direction");
    }

    [TestMethod]
    [DataRow(12, 0, DisplayName = "no flag at the node")]
    [DataRow(11, 1, DisplayName = "no road in that direction")]
    public void ACarrierForAFlagAndDirectionWithNoRoadFailsTheLoad(int x, int direction)
    {
        var problem = Refused(Built + $"\"settlers\": [{CarrierAt(x, direction)}]");

        problem.Should().Be("test.jsonc: settlers[0]: no land road leaves a flag there in that direction");
    }

    [TestMethod]
    public void ACarrierThatWaitsOnARoadOfOneStepFailsTheLoad()
    {
        var oneStep = Built
            .Replace("\"flags\": [", "\"flags\": [{\"x\": 12, \"y\": 12}, ")
            .Replace("\"roads\": [", "\"roads\": [{\"x\": 11, \"y\": 11, \"directions\": [1]}, ");

        Refused(oneStep + $"\"settlers\": [{CarrierAt(11, direction: 1)}]")
            .Should()
            .Be("test.jsonc: settlers[0]: the settler of a road of one step never waits");
    }

    [TestMethod]
    [DataRow(11, 0, DisplayName = "from the castle's end")]
    [DataRow(14, 3, DisplayName = "from the far end")]
    public void ASecondCarrierForTheSameRoadFailsTheLoad(int x, int direction)
    {
        var problem = Refused(Built + $"\"settlers\": [{Carrier}, {CarrierAt(x, direction)}]");

        problem.Should().Be("test.jsonc: settlers[1]: the road has its carrier already");
    }

    [TestMethod]
    public void ACarrierForARoadNoLandRoadJoinsToTheCastleFailsTheLoad()
    {
        var apart = Built
            .Replace(
                "\"flags\": [{\"x\": 14, \"y\": 11}]",
                "\"flags\": [{\"x\": 14, \"y\": 11}, {\"x\": 13, \"y\": 15}, {\"x\": 15, \"y\": 15}]"
            )
            .Replace(
                "\"roads\": [{\"x\": 11, \"y\": 11, \"directions\": [0, 0, 0]}]",
                "\"roads\": [{\"x\": 11, \"y\": 11, \"directions\": [0, 0, 0]}, {\"x\": 13, \"y\": 15, \"directions\": [0, 0]}]"
            );

        var problem = Refused(apart + $"\"settlers\": [{CarrierAt(13, 0, 15)}]");

        problem.Should().Be("test.jsonc: settlers[0]: no land road leads from the road to a storage");
    }

    [TestMethod]
    public void ACarrierWhenTheCastleHoldsNoCarrierAndNoJoblessSettlerFailsTheLoad()
    {
        // Six roads joined to the castle's flag, one more than the castle's five jobless settlers: three east along row 11,
        // two south from the castle's flag, and one east along row 15.
        const string SixRoads = """
            "castle": {"x": 10, "y": 10},
            "flags": [{"x": 13, "y": 11}, {"x": 15, "y": 11}, {"x": 17, "y": 11}, {"x": 11, "y": 13}, {"x": 11, "y": 15}, {"x": 13, "y": 15}],
            "roads": [
              {"x": 11, "y": 11, "directions": [0, 0]}, {"x": 13, "y": 11, "directions": [0, 0]}, {"x": 15, "y": 11, "directions": [0, 0]},
              {"x": 11, "y": 11, "directions": [2, 2]}, {"x": 11, "y": 13, "directions": [2, 2]}, {"x": 11, "y": 15, "directions": [0, 0]}
            ],
            """;
        var carriers = string.Join(
            ", ",
            CarrierAt(11, 0),
            CarrierAt(13, 0),
            CarrierAt(15, 0),
            CarrierAt(11, 2),
            CarrierAt(11, 2, 13),
            CarrierAt(11, 0, 15)
        );

        var problem = Refused(SixRoads + $"\"settlers\": [{carriers}]");

        problem.Should().Be("test.jsonc: settlers[5]: no storage holds a carrier or a settler without a job");
    }

    [TestMethod]
    public void ACarrierWhenTheCastleHoldsNoCarrierIsAJoblessSettlerMadeTheRoadsCarrier()
    {
        var before = Applied(Built);
        var jobless = before.Settlers.Count(s => s.Job == new Jobless() && s.Activity is WaitsInCastle);
        before.Settlers.Count(settler => settler.Job == new Carrier()).Should().Be(0);

        var game = Applied(Built + $"\"settlers\": [{Carrier}]");

        var carrier = game.Settlers.ToList().FindIndex(settler => settler.Job == new Carrier());
        game.Settlers[carrier].Activity.Should().BeAssignableTo<WaitsAtFlag>();
        game.Settlers.Count(s => s.Job == new Jobless() && s.Activity is WaitsInCastle).Should().Be(jobless - 1);
        game.Settlers.Count.Should().Be(before.Settlers.Count);
    }

    [TestMethod]
    public void ASettlerInAStateThatIsNoEntryStateOrOfAnotherJobFailsTheRead()
    {
        foreach (
            var entry in new[]
            {
                """{"job": "woodcutter", "state": "felling", "x": 13, "y": 10}""",
                """{"job": "woodcutter", "state": "in-hut", "x": 13, "y": 10}""",
                """{"job": "carrier", "state": "in-hut", "x": 11, "y": 11, "direction": 0}""",
                """{"job": "builder", "state": "in-hut", "x": 13, "y": 10}""",
                """{"job": "woodcutter", "state": "in-hut", "x": 13, "y": 10, "direction": 0}""",
                """{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11}""",
                """{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11, "direction": 6}""",
                """{"state": "in-hut", "x": 13, "y": 10}""",
            }
        )
        {
            Problems(Built + $"\"settlers\": [{entry}]")
                .Any(problem => problem.StartsWith("test.jsonc: settlers[0]: "))
                .Should()
                .BeTrue(because: entry);
        }
    }

    [TestMethod]
    public void AGoodOnAPlaceOutsideTheFlagOnATakenPlaceOrOnNoFlagFailsTheLoad()
    {
        foreach (var place in new[] { 8, -1 })
        {
            Problems(Built + $"\"goods\": [{{\"x\": 14, \"y\": 11, \"place\": {place}, \"good\": \"log\"}}]")
                .Any(problem => problem.StartsWith("test.jsonc: goods[0]: "))
                .Should()
                .BeTrue();
        }

        var taken =
            Built
            + "\"goods\": [{\"x\": 14, \"y\": 11, \"place\": 3, \"good\": \"log\"}, {\"x\": 14, \"y\": 11, \"place\": 3, \"good\": \"boat\"}]";
        var none = Built + "\"goods\": [{\"x\": 20, \"y\": 20, \"place\": 0, \"good\": \"log\"}]";

        Refused(taken)!.StartsWith("test.jsonc: goods[1]: ").Should().BeTrue();
        Refused(none)!.StartsWith("test.jsonc: goods[0]: ").Should().BeTrue();
    }

    [TestMethod]
    public void AGoodGivenByNumberOrByAnUnknownNameIsRefusedWithTheNamesTheContentSetKnows()
    {
        foreach (var good in new[] { "4", "0", "26", "1.5", "\"unobtainium\"", "\"\"", "\"Log\"", "null" })
        {
            var refusal = Refused(Built + $"\"goods\": [{{\"x\": 14, \"y\": 11, \"place\": 0, \"good\": {good}}}]");

            refusal.Should().NotBeNull(because: good);
            refusal.Should().StartWith("test.jsonc: goods[0]: ", because: good);
            refusal.Should().Contain($"the good {good} is no stable name", because: good);
            refusal.Should().Contain("use boat, bread, butcher-knife, coal,", because: good);
            refusal.Should().EndWith("shield, shovel, stone, sword", because: good);
        }
    }

    [TestMethod]
    public void EveryOriginalGoodLoadsByItsStableNameTheShieldIncluded()
    {
        foreach (var name in TestCatalog.Names)
        {
            var game = Applied(Built + $"\"goods\": [{{\"x\": 14, \"y\": 11, \"place\": 0, \"good\": \"{name}\"}}]");

            game.Flags[1].Places[0].Good.Name.Should().Be(name, because: name);
        }
    }

    [TestMethod]
    public void TheSameLayoutGivesTheSameDigestOnEveryRun()
    {
        var text =
            Built
            + $"\"settlers\": [{Carrier}], \"goods\": [{{\"x\": 14, \"y\": 11, \"place\": 0, \"good\": \"log\"}}]";
        var first = Applied(text, Tree);
        var second = Applied(text, Tree);
        Run(first, 500);
        Run(second, 500);

        second.Digest().Should().Be(first.Digest());
    }
}
