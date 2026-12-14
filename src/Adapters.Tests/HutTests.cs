using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// Tests of the game's own hut and walk logic, on made-up tables (no install): every object class is 0 except that of
// the flag, code 1, which is 3, every step takes 100 clock units, and the doors have one speed. The values the
// original gives are in WorkerWalkTests. The map of the seed 1234,5678,9ABC has its castle at 15,5 with its flag at
// 16,6; a hut stands north-west of the flag at 17,3 (16,2), and roads run from the castle's flag east to 18,6, from
// there north and east to 19,4, and from 17,3 east and south-east to 19,4.
[TestClass]
public sealed class HutTests
{
    static RuleTables Made()
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;

        return new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            [.. Enumerable.Repeat((ushort)100, RuleTables.StepTimeCount)],
            [.. Enumerable.Repeat((ushort)16, RuleTables.ScanWindowCount)],
            catalog: TestCatalog.WithDoors(MadeProgram.MadeWorkers()),
            noBuildingDoor: 8
        );
    }

    static readonly (int X, int Y)[] Flags = [(18, 6), (19, 4), (17, 3)];

    // The castle, the three flags (slots 1 to 3), and the roads between the flags 0 and 1 and between 1 and 2.
    static Game World()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        for (var index = 0; index < map.Count; index++)
        {
            // No tree stands anywhere, so the worker waits in its hut (WoodcuttingTests holds the work).
            if (map.At(index).Object.Kind == MapObjectKind.Tree)
            {
                map.At(index).Object = MapObject.None;
            }
        }

        var game = GameFactory.Create(Made(), map);
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
            }
        );
        game.Tick();
        foreach (var (x, y) in Flags)
        {
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = x,
                    Y = y,
                }
            );
            game.Tick();
        }

        Build(game, 16, 6, 0, 0);
        Build(game, 18, 6, 5, 5, 0);

        return game;
    }

    static void Build(Game game, int x, int y, params int[] directions)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = x,
                Y = y,
                Directions = directions,
            }
        );
        game.Tick();
    }

    static void PlaceHut(Game game) => Huts.PlaceAndTick(game, 16, 2);

    static void Run(Game game, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            game.Tick();
        }
    }

    [TestMethod]
    public void ACastleStandsWithItsTwentyFirstSettlersInState1()
    {
        var game = World();

        game.Buildings.Count.Should().Be(1);
        game.Settlers.Count.Should().Be(20);
        game.Settlers[10].Job.Should().Be(new Woodcutter());
        game.Settlers.Skip(1)
            .All(settler => settler.Activity is WaitsInCastle && settler.X == 15 && settler.Y == 5)
            .Should()
            .BeTrue();
    }

    [TestMethod]
    public void AFinishedHutPlacedAtAFlagStandsFinished()
    {
        var game = World();

        PlaceHut(game);

        var hut = game.Buildings[1];
        hut.Type.Should().Be(BuildingType.Woodcutter);
        (((int, int))((hut.X, hut.Y))).Should().Be((16, 2));
        hut.Flag.Should().Be(3);
        hut.Constructing.Should().BeFalse();
        hut.WorkerInside.Should().BeFalse();
        game.Map.At(16, 2).Object.Kind.Should().Be(MapObjectKind.Hut);
    }

    // The original's placement (0x449a63) puts the building's flag on the south-east node where none stands there (node
    // state other than 5): the hut and its flag go down in one command.
    [TestMethod]
    public void AHutPlacedWhereNoFlagStandsPutsItsFlagDownSouthEastOfIt()
    {
        var game = World();
        var (x, y) = FreeSite(game);

        Huts.PlaceAndTick(game, x, y);

        game.Buildings.Count.Should().Be(2);
        var hut = game.Buildings[1];
        (((int, int))((hut.X, hut.Y))).Should().Be((x, y));
        (((int, int))((game.Flags[hut.Flag].X, game.Flags[hut.Flag].Y))).Should().Be((x + 1, y + 1));
        hut.Flag.Should().Be(Flags.Length + 1);
        game.Map.At(x + 1, y + 1).Object.Kind.Should().Be(MapObjectKind.Flag);
    }

    [TestMethod]
    public void ASpotWithNoRoomForABuildingChangesNoState()
    {
        var refused = World();
        var control = World();

        // 17,2 has the flag at 17,3 as its south neighbour, which leaves it no site for a building.
        Huts.PlaceAndTick(refused, 17, 2).Should().BeFalse();
        control.Tick();

        refused.Buildings.Count.Should().Be(1);
        refused.Digest().Should().Be(control.Digest(), because: "a refused placement changes no state");
    }

    // A node of the castle's land with a site for a building and nothing on or around its south-east node (free standing).
    static (int X, int Y) FreeSite(Game game)
    {
        var tables = Made();
        for (var y = 0; y < game.Map.Size.Height - 1; y++)
        {
            for (var x = 0; x < game.Map.Size.Width - 1; x++)
            {
                var site = BuildSite.Evaluate(tables, game.Map, x, y, 0, hasCastle: true);
                if (site.Node == NodeStanding.Free && site.Site.FitsSmall())
                {
                    return (x, y);
                }
            }
        }

        throw new AssertFailedException("the map holds no free site");
    }

    [TestMethod]
    public void ASecondHutOnTheSameFlagIsRefused()
    {
        var game = World();
        PlaceHut(game);

        PlaceHut(game);

        game.Buildings.Count.Should().Be(2);
    }

    [TestMethod]
    public void NothingCanBePlacedBeforeTheCastleStands()
    {
        var game = GameFactory.Create(
            Made(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x1234,
                    W1 = 0x5678,
                    W2 = 0x9ABC,
                },
                MapSize.Offered[0]
            )
        );

        PlaceHut(game);

        game.Buildings.Count.Should().Be(0);
    }

    [TestMethod]
    public void TheRouteSearchGivesTheFirstDirectionOfTheWay()
    {
        var game = World();
        Build(game, 17, 3, 0, 1);

        game.Network.Route(game.Flags.Count, 0, 1).Should().Be(0);
        game.Network.Route(game.Flags.Count, 0, 3).Should().Be(0, because: "the castle's flag leads on only east");
        game.Network.Route(game.Flags.Count, 1, 0)
            .Should()
            .Be(3, because: "from the flag at 18,6 the road to the castle leaves west");
        game.Network.Route(game.Flags.Count, 1, 2).Should().Be(5, because: "the road to 19,4 leaves north");
    }

    [TestMethod]
    public void TheRouteSearchGivesNoDirectionWhereNoRoadJoinsTheFlagsOrTheFlagsAreTheSame()
    {
        var game = World();

        game.Network.Route(game.Flags.Count, 0, 3).Should().Be(-1, because: "the flag at 17,3 has no road yet");
        game.Network.Route(game.Flags.Count, 1, 1).Should().Be(-1);
        game.Network.Route(game.Flags.Count, 0, 9).Should().Be(-1);
    }

    [TestMethod]
    public void AWorkerWalksFromTheCastleToAHutOverTheRoadsAndEntersIt()
    {
        var game = World();
        Build(game, 17, 3, 0, 1);
        PlaceHut(game);

        Run(game, 1200);

        var worker = game.Settlers[10];
        worker.Activity.Should().BeAssignableTo<LooksForTree>(because: "inside the hut, looking for a tree");
        (((int, int))((worker.X, worker.Y))).Should().Be((16, 2));
        game.Buildings[1].Worker.Should().Be(10);
        (game.Buildings[1].WorkerInside && !game.Buildings[1].WorkerOnTheWay)
            .Should()
            .BeTrue(because: "the worker is inside, and no longer on the way");
    }

    [TestMethod]
    public void AHutNotJoinedToTheCastleGetsNoWorkerUntilARoadJoinsIt()
    {
        var game = World();
        PlaceHut(game);

        Run(game, 300);
        var idle = game.Settlers[10];
        idle.Activity.Should().BeAssignableTo<WaitsInCastle>(because: "the worker waits in the castle");
        game.Buildings[1].WorkerOnTheWay.Should().BeFalse();

        Build(game, 17, 3, 0, 1);
        Run(game, 1200);

        game.Settlers[10].Activity.Should().BeAssignableTo<LooksForTree>();
        game.Buildings[1].Worker.Should().Be(10);
    }

    [TestMethod]
    public void TheSameCommandsGiveTheSameDigest()
    {
        Game Walk()
        {
            var game = World();
            Build(game, 17, 3, 0, 1);
            PlaceHut(game);
            Run(game, 400);

            return game;
        }

        Walk().Digest().Should().Be(Walk().Digest());
    }

    [TestMethod]
    public void TheWorkersPositionIsPartOfTheDigest()
    {
        var game = World();
        Build(game, 17, 3, 0, 1);
        PlaceHut(game);
        Run(game, 100);
        var other = World();
        Build(other, 17, 3, 0, 1);
        PlaceHut(other);
        Run(other, 100);
        other.Digest().Should().Be(game.Digest());

        other.Settlers[10].X++;

        other.Digest().Should().NotBe(game.Digest());
    }
}
