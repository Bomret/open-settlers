using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// computer-review.txt holds the output of the emulator verb review (tools/GhidraDump/emulate.py, ADR 0008): the building review task 0x46aaca on a world of
// buildings and map nodes written as the original's bytes. The review must leave the recorded cursor and budget and take down the recorded buildings.
[TestClass]
public sealed class ComputerBuildingReviewTests
{
    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load("computer-review.txt");

    static IEnumerable<object[]> Cases(params string[] prefixes) =>
        Load()
            .Where(scenario =>
                prefixes.Any(prefix => scenario.Name.StartsWith(prefix, System.StringComparison.Ordinal))
            )
            .Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> LoopCases =>
        Cases("wc-", "sc-", "person", "site-", "burning-", "free-slot", "cursor-", "useful-", "boatbuilder-");

    public static IEnumerable<object[]> SearchCases => Cases("fisher-", "mine", "forester-");

    public static IEnumerable<object[]> FarmCases => Cases("farm-");

    public static IEnumerable<object[]> StorehouseCases => Cases("storehouse-");

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // The stable type of the original's type number the recordings write (the jump table 0x46ac33); the other numbers have no handler.
    static BuildingType TypeOf(int number) =>
        number switch
        {
            1 => BuildingType.Fisher,
            2 => BuildingType.Woodcutter,
            3 => BuildingType.BoatBuilder,
            4 => BuildingType.Stonecutter,
            5 => BuildingType.GraniteMine,
            6 => BuildingType.CoalMine,
            7 => BuildingType.IronMine,
            8 => BuildingType.GoldMine,
            9 => BuildingType.Forester,
            10 => BuildingType.Storehouse,
            12 => BuildingType.Farm,
            _ => new BuildingType { Name = $"type-{number}" },
        };

    static Building BuildingOf(string item)
    {
        var bytes = System.Convert.FromHexString(item);
        var position = bytes[0] | (bytes[1] << 8);
        var type = (bytes[4] >> 2) & 0x1f;
        return new Building(
            TypeOf(type),
            (position >> 2) & 31,
            position >> 8,
            bytes[6],
            constructing: (bytes[4] & 0x80) != 0
        )
        {
            Player = bytes[4] & 3,
            IsDemolishing = (bytes[5] & 0x20) != 0,
            WorkerInside = (bytes[5] & 0x40) != 0,
        };
    }

    // Runs the review on the scenario's world and checks the recorded cursor, budget, and take-downs.
    static void Check(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var table = new BuildingTable();
        var slots = arguments[2]
            .Split(';')
            .Select(item => (Slot: Hex(item.Split('=')[0]), Item: item.Split('=')[1]))
            .ToList();
        for (var slot = 0; slot <= slots.Max(item => item.Slot); slot++)
        {
            var given = slots.Where(item => item.Slot == slot).ToList();
            table.Add(given.Count > 0 ? BuildingOf(given[0].Item) : BuildingOf("0000000009000000"));
        }

        // A slot the scenario does not write is free: the table keeps it where a building follows it.
        for (var slot = 0; slot < slots.Max(item => item.Slot); slot++)
        {
            if (slots.All(item => item.Slot != slot))
            {
                table.Free(slot);
            }
        }

        var map = new Map(MapSize.Offered[0]);
        if (arguments[3] != "-")
        {
            foreach (var node in arguments[3].Split(';'))
            {
                var p = node.Split(',').Select(Hex).ToArray();
                ref var at = ref map.At(p[0], p[1]);
                at.Roads = new RoadSet { Bits = (byte)(p[2] & 0x3f) };
                at.LakeMark = (p[2] & 0x40) != 0;
                at.FlagMark = (p[2] & 0x80) != 0;
                at.Upper = new Terrain { Code = p[4] >> 4 };
                at.Lower = new Terrain { Code = p[4] & 15 };
                at.Object = new MapObject { Code = (byte)(p[5] & 0x7f) };
                at.WaterTriangle = (p[5] & 0x80) != 0;
                at.LakeDetail = p[6];
            }
        }

        var words = arguments[4].Split(',').Select(Hex).ToArray();
        var fields = players.FieldsOf(1)!;
        for (var entry = 0; entry < 6; entry++)
        {
            fields.Stock[entry] = (ushort)words[1 + entry];
        }

        fields.ReviewCursor = (ushort)Hex(arguments[1]);
        var removed = new List<string>();
        var causes = new List<string>();
        var sink = new CommandSink(
            players,
            () => 0,
            (command, cause) =>
            {
                removed.Add($"{command.X},{command.Y}");
                causes.Add(cause);
                // As the engine's raze marks the building demolishing at once, so the farm count falls as the emulator's hook lowers the word.
                foreach (var building in table.Where(b => !b.IsFree && b.X == command.X && b.Y == command.Y))
                {
                    building.IsDemolishing = true;
                }

                return command.Kind == CommandKind.RemoveBuilding && command.Player == 1;
            }
        );

        var left = new BuildingReview(
            players,
            table,
            map,
            () => sink,
            StorehouseReviewTests.Handler(players, table, map)
        ).Run(1);

        var expected = scenario.Lines.Single();
        fields
            .ReviewCursor.ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["cursor"], because: "the cursor (+0x19a)");
        ((ushort)left)
            .ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["left"], because: "the budget left");
        (removed.Count == 0 ? "-" : string.Join(";", removed)).Should().Be(expected["rm"], because: "the take-downs");
        causes.Should().OnlyContain(cause => cause == BuildingReview.Name);
    }

    static Game GameWithAWoodcutterEach(out BuildingReview review)
    {
        var tables = MadeProgram.MadeTables(buildingClass: 4);
        Game? game = null;
        game = GameBench.Create(
            tables,
            GameBench.Flat(),
            setup: new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    new PlayerSetup
                    {
                        Player = 1,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = 0 },
                        },
                    },
                ],
            }
        );
        game.SetLayoutMode(true);
        GameBench.Apply(game, CommandKind.PlaceCastle, 10, 10).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 14, 11).Should().BeTrue();
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 13, 10).Should().BeTrue();
        Command Of(int kind, int x, int y) =>
            new()
            {
                Tick = 0,
                Player = 1,
                Kind = kind,
                X = x,
                Y = y,
            };
        game.Sink.Send(Of(CommandKind.PlaceCastle, 25, 25), "test").Should().BeTrue();
        game.Sink.Send(Of(CommandKind.PlaceFlag, 29, 26), "test").Should().BeTrue();
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 28, 25, player: 1).Should().BeTrue();
        game.SetLayoutMode(false);
        review = new BuildingReview(
            game.Players,
            game.Buildings,
            game.Map,
            () => game.Sink,
            StorehouseReviewTests.Handler(game.Players, game.Buildings, game.Map)
        );

        return game;
    }

    [TestMethod]
    public void AWoodcutterOfTheComputerPlayerWithNoTreeIsRazedByACommandOfThePlayerThatTheHistoryNamesAndAPersonsIsNeverReviewed()
    {
        var game = GameWithAWoodcutterEach(out var review);

        review.Run(1);

        game.Buildings.Single(building => building.Player == 0 && building.Type == BuildingType.Woodcutter)
            .IsDemolishing.Should()
            .BeFalse();
        var razed = game.Buildings.Single(building => building.Player == 1 && building.Type == BuildingType.Woodcutter);
        razed.IsDemolishing.Should().BeTrue();
        game.AppliedCommands.Where(command => command.Kind == CommandKind.RemoveBuilding)
            .Should()
            .ContainSingle()
            .Which.Player.Should()
            .Be(1);
        game.History.EventsOf(game.History.BuildingId(game.Buildings.ToList().IndexOf(razed)))
            .Last()
            .Cause.ToString()
            .Should()
            .EndWith("by " + BuildingReview.Name);
    }

    // The emulator skips Building_Remove, so its recordings keep the farm count and show every farm of an overfull stock taken down. In a game the take-down
    // marks the farm demolishing at once, the count falls, and the run stops taking farms down where the stock feeds the rest.
    [TestMethod]
    public void OfThreeFinishedFarmsAStockThatFeedsTwoRazesOnlyTheSurplusOne()
    {
        var game = GameWithAWoodcutterEach(out var review);
        game
            .Buildings.Single(building => building.Player == 1 && building.Type == BuildingType.Woodcutter)
            .IsDemolishing = true;
        game.SetLayoutMode(true);
        foreach (var (x, y) in new[] { (22, 28), (26, 31), (30, 28) })
        {
            game.PlaceFinishedBuilding(BuildingType.Farm, x, y, player: 1).Should().BeTrue();
        }

        game.SetLayoutMode(false);
        game.Players.FieldsOf(1)!.Stock[0] = 1600;

        review.Run(1);

        game.Buildings.Count(building =>
                building is { Player: 1, IsDemolishing: false } && building.Type == BuildingType.Farm
            )
            .Should()
            .Be(2);
        game.AppliedCommands.Count(command => command.Kind == CommandKind.RemoveBuilding).Should().Be(1);
    }

    [TestMethod]
    public void TheRotationsSlot3RunsTheReviewAndNoOtherSlotDoes()
    {
        var game = GameWithAWoodcutterEach(out var review);
        var players = game.Players;
        players.SetExecutorState(1, ComputerExecutor.Rotating);
        var executor = ComputerExecutor.Of(
            players,
            _ => { },
            new Census(players, [], [], new StorageTable(RingSearchesTests.Catalog()), RingSearchesTests.Catalog()),
            new SitePruning(game.Map, MadeProgram.MadeTables(), players),
            review
        );
        var fields = players.FieldsOf(1)!;
        fields.ExecutorCount = 0;
        var razedAt = 0;
        for (var turn = 1; turn <= 8 * ComputerExecutor.Slots && razedAt == 0; turn++)
        {
            executor.Turn(1);
            razedAt = game.AppliedCommands.Any(command => command.Kind == CommandKind.RemoveBuilding) ? turn : 0;
        }

        // From the count 0 the task turns are the counts 8, 16, 24 (slot 3), so slot 3 runs on turn 24.
        razedAt.Should().Be(24);
    }

    [TestMethod]
    [DynamicData(nameof(LoopCases))]
    public void TheReviewWalksTheBuildingsAndTakesDownAWoodcutterOrStonecutterWithNothingToWorkAsTheOriginalDoes(
        string name
    ) => Check(name);

    [TestMethod]
    [DynamicData(nameof(SearchCases))]
    public void TheReviewTakesDownAFisherMineOrForesterWithNothingToWorkAsTheOriginalDoes(string name) => Check(name);

    [TestMethod]
    [DynamicData(nameof(FarmCases))]
    public void TheReviewTakesDownTheFarmsThatTheFoodStockDoesNotFeedAsTheOriginalDoes(string name) => Check(name);

    [TestMethod]
    [DynamicData(nameof(StorehouseCases))]
    public void TheReviewSpendsItsBudgetOnAStorehouseWithAWorkerAsTheOriginalDoes(string name) => Check(name);
}
