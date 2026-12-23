using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// Applying a layout's castle, flags, roads, and buildings to a game. The map is flat grass: the castle stands at 10,10
// with its flag at 11,11; a flag at 14,11 is three steps east of it, and the hut at 13,10 ties to that flag.
[TestClass]
public sealed class LayoutApplyTests
{
    const string Castle = """ "castle": {"x": 10, "y": 10}, """;
    const string Flag = """ "flags": [{"x": 14, "y": 11}], """;
    const string Road = """ "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}], """;
    const string Hut = """ "buildings": [{"type": "woodcutter-hut", "x": 13, "y": 10}] """;

    // The reasons the game gives for a refused entry (LayoutBuilder.Refusal).
    const string CastleRefusal = "the node is no castle site, the original refuses it there";
    const string FlagRefusal =
        "the original's flag button does not allow a flag on the node: the castle must stand, and the node must hold no flag, "
        + "no building, and no object that blocks it";
    const string RoadRefusal =
        "a step is not allowed where the original's road drawing allows it, or the last step reaches no flag; list the flag "
        + "at the end before the road";

    static Layout Read(string extra)
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + extra), "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));

        return read.Layout!;
    }

    // Made tables give every object class 0; a road starts at an object of the flag class (3), so the flag's code is
    // given that class.
    static Game NewGame(Layout layout)
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var tables = new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings(workers: MadeProgram.MadeWorkers(stonecutter: true)))
        );

        return GameFactory.Create(tables, layout.BuildMap());
    }

    static Command At(int kind, int x, int y, params int[] directions) =>
        new()
        {
            Tick = 0,
            Player = 0,
            Kind = kind,
            X = x,
            Y = y,
            Directions = kind == CommandKind.BuildRoad ? directions : null,
        };

    [TestMethod]
    public void ACastleTwoFlagsARoadAndAHutStandAtTickZeroAndGiveTheDigestOfTheSameCommandsOneByOne()
    {
        var layout = Read(Castle + Flag + Road + Hut);
        var game = NewGame(layout);

        var problem = layout.Apply(game);

        var byHand = NewGame(layout);
        foreach (
            var command in new[]
            {
                At(CommandKind.PlaceCastle, 10, 10),
                At(CommandKind.PlaceFlag, 14, 11),
                At(CommandKind.BuildRoad, 11, 11, 0, 0, 0),
            }
        )
        {
            byHand.Enqueue(command);
            byHand.ApplyCommands();
        }

        byHand.PlaceFinishedBuilding(BuildingType.Woodcutter, 13, 10).Should().BeTrue();
        byHand
            .StandWorkerInFinishedHut(BuildingType.Woodcutter, 13, 10)
            .Should()
            .BeNull(because: "the hut's entry stands the worker in it");

        problem.Should().BeNull();
        game.TickCount.Should().Be(0);
        (((int, int))((game.Players.CastleOf(0)!.Value.X, game.Players.CastleOf(0)!.Value.Y))).Should().Be((10, 10));
        game.Flags.Count.Should().Be(2);
        game.Network.Roads.Count.Should().Be(1);
        game.Buildings.Count(building => !building.IsFree).Should().Be(2);
        game.Digest().Should().Be(byHand.Digest());
    }

    [TestMethod]
    public void AStonecuttersBuildingEntryStandsHisWorkerInsideAsTheWoodcuttersDoes()
    {
        var layout = Read(Castle + Flag + Road + Hut.Replace("woodcutter", "stonecutter"));
        var game = NewGame(layout);

        layout.Apply(game).Should().BeNull();

        var worker = game.Settlers.Single(settler => settler.Job == new Stonecutter() && settler.Activity is Door);
        (((int, int))((worker.X, worker.Y))).Should().Be((13, 10), because: "he stands in the doorway of his building");
        game.Buildings.Single(building => building.Type == BuildingType.Stonecutter).WorkerInside.Should().BeTrue();
    }

    [TestMethod]
    public void AForestersBuildingEntryStandsAJoblessSettlerInsideAsTheForester()
    {
        var layout = Read(Castle + Flag + Road + Hut.Replace("woodcutter", "forester"));
        var game = NewGame(layout);
        var without = NewGame(Read(Castle + Flag + Road));
        Read(Castle + Flag + Road).Apply(without).Should().BeNull();
        var jobless = without.Settlers.Count(settler => settler.Job == new Jobless());

        layout.Apply(game).Should().BeNull();

        var worker = game.Settlers.Single(settler => settler.Job == new Forester());
        worker.Activity.Should().BeAssignableTo<Door>(because: "he stands in the doorway of his building");
        (((int, int))((worker.X, worker.Y))).Should().Be((13, 10));
        game.Buildings.Single(building => building.Type == BuildingType.Forester).WorkerInside.Should().BeTrue();
        game.Settlers.Count(settler => settler.Job == new Jobless()).Should().Be(jobless - 1);
    }

    // The made tables of the layout tests with the sawmill large, as the original's size table makes it.
    static Game NewGameWithALargeSawmill(Layout layout)
    {
        var sizes = Enumerable.Repeat((byte)1, TestCatalog.BuildingSlots).ToArray();
        foreach (
            var large in new[]
            {
                BuildingType.Sawmill,
                BuildingType.Farm,
                BuildingType.Butcher,
                BuildingType.PigFarm,
                BuildingType.Baker,
            }
        )
        {
            sizes[TestCatalog.CodeOf(large)] = 2;
        }

        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;

        return GameFactory.Create(
            new RuleTables(
                classes,
                MadeProgram.MadeStartStock(),
                catalog: TestCatalog.StandIn(
                    TestCatalog.Buildings(sizes: sizes, workers: MadeProgram.MadeWorkers(stonecutter: true))
                )
            ),
            layout.BuildMap()
        );
    }

    [TestMethod]
    [DataRow("woodcutter-hut")]
    [DataRow("stonecutter-hut")]
    [DataRow("forester-hut")]
    [DataRow("sawmill")]
    [DataRow("fisher-hut")]
    [DataRow("farm")]
    [DataRow("butcher")]
    [DataRow("pig-farm")]
    [DataRow("mill")]
    [DataRow("baker")]
    [DataRow("guard-hut")]
    [DataRow("watchtower")]
    [DataRow("large-castle")]
    public void AFinishedBuildingEntryStandsFinishedWithItsFlagAndNoSite(string name)
    {
        var layout = Read(Castle + $$""" "buildings": [{"type": "{{name}}", "x": 13, "y": 10}] """);
        var game = NewGameWithALargeSawmill(layout);

        layout.Apply(game).Should().BeNull();

        var building = game.Buildings.Single(b => b.Type.Name == name);
        building.Constructing.Should().BeFalse(because: "a layout's building stands finished");
        building.Site.Should().BeNull();
        (((int, int))((game.Flags[building.Flag].X, game.Flags[building.Flag].Y))).Should().Be((14, 11));
    }

    [TestMethod]
    public void AFarmEntryStandsAJoblessSettlerInsideAsTheFarmerInTheSearchForAField()
    {
        var layout = Read(Castle + Flag + Road + Hut.Replace("woodcutter-hut", "farm"));
        var sizes = Enumerable.Repeat((byte)1, TestCatalog.BuildingSlots).ToArray();
        sizes[TestCatalog.CodeOf(BuildingType.Farm)] = 2;
        var workers = MadeProgram.MadeWorkers();
        var scythe = TestCatalog.GoodOf(20);
        workers[TestCatalog.CodeOf(BuildingType.Farm)] = new WorkerRequest { Job = new Farmer(), Tool = scythe };
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        Game Made(Layout of) =>
            GameFactory.Create(
                new RuleTables(
                    classes,
                    MadeProgram.MadeStartStock(),
                    jobData: MadeProgram.MadeJobData(),
                    catalog: TestCatalog.StandIn(TestCatalog.Buildings(sizes: sizes, workers: workers))
                ),
                of.BuildMap()
            );
        var game = Made(layout);
        var without = Made(Read(Castle + Flag + Road));
        Read(Castle + Flag + Road).Apply(without).Should().BeNull();

        layout.Apply(game).Should().BeNull();

        game.CastleStock.Count(scythe)
            .Should()
            .Be(without.CastleStock.Count(scythe) - 1, because: "the castle gives up the scythe the farmer takes");
        var worker = game.Settlers.Single(settler => settler.Job == new Farmer());
        worker.Activity.Should().BeAssignableTo<Door>(because: "he stands in the doorway of his farm");
        (((int, int))((worker.X, worker.Y))).Should().Be((13, 10));
        game.Buildings.Single(building => building.Type == BuildingType.Farm).WorkerInside.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("guard-hut")]
    [DataRow("watchtower")]
    [DataRow("large-castle")]
    public void AFinishedMilitaryBuildingEntryStandsWithNoKnightAndNoStorage(string name)
    {
        var layout = Read(Castle + $$""" "buildings": [{"type": "{{name}}", "x": 13, "y": 10}] """);
        var game = NewGameWithALargeSawmill(layout);

        layout.Apply(game).Should().BeNull();

        var building = game.Buildings.Single(b => b.Type.Name == name);
        (building.WorkerInside || building.WorkerOnTheWay).Should().BeFalse(because: "no knight stands in it");
        game.Tables.IsStorage(building.Type).Should().BeFalse();
        game.Buildings.Count(b => b.Type == BuildingType.Castle)
            .Should()
            .Be(1, because: "the first castle is still the one castle");
    }

    [TestMethod]
    public void ALargeFinishedBuildingTakesTheObjectCode3()
    {
        var layout = Read(Castle + """ "buildings": [{"type": "sawmill", "x": 13, "y": 10}] """);
        var game = NewGameWithALargeSawmill(layout);

        layout.Apply(game).Should().BeNull();

        ((int)game.Map.At(13, 10).Object.Code).Should().Be(3);
    }

    [TestMethod]
    [DataRow("castle")]
    [DataRow("well")]
    [DataRow("woodcutter")]
    [DataRow("fisher")]
    [DataRow("stonecutter")]
    [DataRow("forester")]
    public void AnEntryThatNamesNoPlaceableStableNameIsRefusedAtTheBuildNamingTheNames(string name)
    {
        var entry = $$""" "buildings": [{"type": "{{name}}", "x": 13, "y": 10}] """;
        var layout = Read(Castle + entry);
        var game = NewGameWithALargeSawmill(layout);

        var problem = layout.Apply(game);

        problem
            .Should()
            .Be(
                $"test.jsonc: buildings[0]: the building type \"{name}\" is no stable name of a building type of this content set, use "
                    + "baker, butcher, coal-mine, farm, fisher-hut, forester-hut, gold-mine, gold-smelter, granite-mine, guard-hut, iron-mine, iron-smelter, large-castle, mill, pig-farm, sawmill, stonecutter-hut, storehouse, toolmaker, watchtower, weaponsmith, woodcutter-hut"
            );
        game.Buildings.Count(building => !building.IsFree && building.Type != BuildingType.Castle).Should().Be(0);
    }

    [TestMethod]
    public void AnEntryThatGivesTheTypeAsANumberIsRefusedAtTheBuildNamingTheNames()
    {
        var layout = Read(Castle + """ "buildings": [{"type": 2, "x": 13, "y": 10}] """);

        var problem = layout.Apply(NewGameWithALargeSawmill(layout));

        problem.Should().StartWith("test.jsonc: buildings[0]: ");
        problem.Should().Contain("use baker, butcher");
    }

    [TestMethod]
    public void AnEntryWithNoTypeFailsTheReadNamingTheShape()
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + """ "buildings": [{"x": 13, "y": 10}] """), "test.jsonc");

        read.Problems.Any(problem => problem.StartsWith("test.jsonc: buildings[0]: ") && problem.Contains("\"type\""))
            .Should()
            .BeTrue(because: string.Join("; ", read.Problems));
    }

    [TestMethod]
    public void ABuildingOutsideTheCastlesLandFailsTheLoadNamingTheEntry()
    {
        // 30,30 lies outside the castle's land, where no building site fits. The large type on a small site is refused by
        // BuildingSiteTests.ALargeTypeOnASiteOfASmallBuildingChangesNoState, the same placement.
        var layout = Read(Castle + """ "buildings": [{"type": "sawmill", "x": 30, "y": 30}] """);

        var problem = layout.Apply(NewGameWithALargeSawmill(layout));

        (problem?.StartsWith("test.jsonc: buildings[0]: ")).Should().BeTrue(because: problem);
    }

    [TestMethod]
    public void ARoadListedBeforeItsEndFlagFailsAndListedAfterItSucceeds()
    {
        var before = Read(Castle + Road + Flag.TrimEnd(',', ' '));
        var after = Read(Castle + Flag + Road.TrimEnd(',', ' '));

        var problem = before.Apply(NewGame(before));

        problem.Should().Be("test.jsonc: roads[0]: " + RoadRefusal);
        after.Apply(NewGame(after)).Should().BeNull();
    }

    [TestMethod]
    public void ARefusedEntryFailsTheLoadNamingTheEntryAndItsIndex()
    {
        // The second flag lies on the castle's own flag: the original refuses it.
        var flags = """ "flags": [{"x": 14, "y": 11}, {"x": 11, "y": 11}] """;
        var layout = Read(Castle + flags);

        layout.Apply(NewGame(layout)).Should().Be("test.jsonc: flags[1]: " + FlagRefusal);
    }

    [TestMethod]
    public void ARefusedEntryLeavesTheEarlierEntriesInTheGameAndBuildsNoLaterOne()
    {
        var flags = """ "flags": [{"x": 14, "y": 11}, {"x": 11, "y": 11}, {"x": 17, "y": 11}] """;
        var layout = Read(Castle + flags);
        var game = NewGame(layout);

        layout.Apply(game).Should().Be("test.jsonc: flags[1]: " + FlagRefusal);
        game.Players.HasCastle(0).Should().BeTrue();
        game.Flags.Select(flag => (flag.X, flag.Y)).Should().Equal((11, 11), (14, 11));
    }

    [TestMethod]
    public void ACastleOnAnotherNodeThanASiteFailsTheLoad()
    {
        var layout = Read(""" "castle": {"x": 40, "y": 0} """);
        var game = NewGame(layout);

        layout.Apply(game).Should().Be("test.jsonc: castle: " + CastleRefusal);
        game.Players.HasCastle(0).Should().BeFalse();
    }

    [TestMethod]
    public void ABuildingWithNoFlagStandingPutsItsFlagDown()
    {
        var layout = Read(Castle + Hut);
        var game = NewGame(layout);

        layout.Apply(game).Should().BeNull();
        game.Flags.Any(flag => (flag.X, flag.Y) == (14, 11)).Should().BeTrue();
    }

    [TestMethod]
    public void ARoadEqualToAnotherReversedPassesTheReadAndTheGameRefusesItNamingTheEntry()
    {
        // From the far flag back west over the same three steps: the read compares starts and directions, so only the
        // game, whose path is taken, can refuse it.
        var reversed =
            """ "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}, {"x": 14, "y": 11, "directions": [3, 3, 3]}] """;
        var layout = Read(Castle + Flag + reversed);

        layout.Apply(NewGame(layout)).Should().Be("test.jsonc: roads[1]: " + RoadRefusal);
    }

    [TestMethod]
    public void ARepeatedFlagRoadOrBuildingFailsTheReadNamingBothEntries()
    {
        var flags = """ "flags": [{"x": 14, "y": 11}, {"x": 14, "y": 11}], """;
        var roads =
            """ "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}, {"x": 11, "y": 11, "directions": [0, 0, 0]}], """;
        var huts =
            """ "buildings": [{"type": "woodcutter-hut", "x": 13, "y": 10}, {"type": "woodcutter-hut", "x": 13, "y": 10}] """;

        foreach (var (extra, entry) in new[] { (flags + huts, "flags"), (roads + huts, "roads"), (huts, "buildings") })
        {
            var read = Layout.Read(LayoutText.Text(extra: "\n" + extra), "test.jsonc");

            read.Problems.Any(problem =>
                    problem.StartsWith($"test.jsonc: {entry}[1]: ") && problem.Contains($"{entry}[0]")
                )
                .Should()
                .BeTrue(because: string.Join("; ", read.Problems));
        }
    }

    [TestMethod]
    public void AMalformedEntryFailsTheReadNamingIt()
    {
        var read = Layout.Read(LayoutText.Text(extra: """ "roads": [{"x": 1, "y": 2}] """), "test.jsonc");

        read.Problems.Any(problem => problem.StartsWith("test.jsonc: roads[0]: ")).Should().BeTrue();
    }
}
