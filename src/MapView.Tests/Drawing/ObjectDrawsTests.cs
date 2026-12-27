using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Drawing;

[TestClass]
public sealed class ObjectDrawsTests
{
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFlagGeometryIsTheBoxOfTheHistoryEditionsFlagAtRest()
    {
        var image = OpenSettlers
            .Import.HistoryEdition.HistoryEditionSource.Load(TestProgram.OpenInstall())
            .Draw(
                new MapObjectDraw
                {
                    Row = 0,
                    X = 0,
                    Y = 0,
                    Object = MapObject.Flag,
                    Step = 0,
                }
            )!
            .Image!;

        ((image.Width, image.Height, image.OffsetX, image.OffsetY))
            .Should()
            .Be(
                (
                    ObjectDraws.FlagGeometry.Width,
                    ObjectDraws.FlagGeometry.Height,
                    ObjectDraws.FlagGeometry.OffsetX,
                    ObjectDraws.FlagGeometry.OffsetY
                )
            );
    }

    static Map Generated() => MapViewState.Open(TestProgram.Tables(), "1234567812345678", 1).Map!;

    static (Map Map, Game Game) CastleWorld()
    {
        // Emulator: site:1:1234,5678,9ABC lists 15,5 as a castle site of height 15; its flag stands at 16,6 on height 15.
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
        var game = GameFactory.Create(MadeProgram.Made(), map);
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

        return (map, game);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryGeneratedObjectIsATermInRowMajorOrderNamingItsObjectAndStep()
    {
        var map = Generated();

        var draws = ObjectDraws.Of(map, counter: 40);

        map.Objects.Should().NotBeEmpty();
        draws
            .Cast<MapObjectDraw>()
            .Select(d => (d.Row, d.Object, d.Step))
            .ToList()
            .Should()
            .Equal(map.Objects.Select(o => (o.Y, o.Object, (ushort)40)).ToList());
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void AnObjectIsDrawnAtItsNodeLoweredByItsHeight()
    {
        var draws = ObjectDraws.Of(Generated());

        // Seed 1234567812345678, size 1. Object (3,0) code 13 on height 5: x = 3 * 32, y = 0 - 5 * 4.
        draws
            .Should()
            .Contain(
                new MapObjectDraw
                {
                    Row = 0,
                    X = 96,
                    Y = -20,
                    Object = new MapObject { Code = 13 },
                    Step = 0,
                }
            );
        // Object (9,0) code 82 on height 29: x = 9 * 32, y = 0 - 29 * 4.
        draws
            .Should()
            .Contain(
                new MapObjectDraw
                {
                    Row = 0,
                    X = 288,
                    Y = -116,
                    Object = new MapObject { Code = 82 },
                    Step = 0,
                }
            );
    }

    [TestMethod]
    public void TheCastleIsDrawnAtItsNodeInTheOrderOfItsRowAndLoweredByItsHeight()
    {
        var (map, game) = CastleWorld();

        var draws = ObjectDraws.Of(map, game.Players.CastleOf(0));

        // The castle's node 15,5 is levelled to 15: x = 15 * 32 - 5 * 16, y = 5 * 20 - 15 * 4. inferred: the draw at the
        // node is that of the objects, inferred from the picture; no emulator or debugger run of the draw confirms it
        // for the castle.
        var castle = draws.OfType<BuildingDraw>().Single();
        castle
            .Should()
            .Be(
                new BuildingDraw
                {
                    Row = 5,
                    X = 400,
                    Y = 40,
                    Type = BuildingType.Castle,
                }
            );
        draws.Select(draw => draw.Row).ToList().Should().Equal(draws.Select(draw => draw.Row).Order().ToList());
    }

    [TestMethod]
    public void TheCastleUnderConstructionIsDrawnOnceByItsProgressUntilItStands()
    {
        var (map, game) = CastleWorld();
        var castle = game.Buildings[0];
        castle.Constructing.Should().BeTrue(because: "the castle is under construction after its placement");

        BuildingDraw CastleDraw() =>
            ObjectDraws
                .Of(map, game.Players.CastleOf(0), game.Buildings)
                .OfType<BuildingDraw>()
                .Single(draw => draw.Type == BuildingType.Castle);

        CastleDraw().SiteProgress.Should().Be(castle.Progress, because: "the placement");
        while (castle.Constructing && castle.Progress == 0 && game.TickCount < 20_000)
        {
            game.Tick();
        }

        castle.Progress.Should().NotBe((ushort)0, because: "the castle's first settler raised the progress word");
        CastleDraw().SiteProgress.Should().Be(castle.Progress, because: "growing");
        while (castle.Constructing && game.TickCount < 20_000)
        {
            game.Tick();
        }

        castle.Constructing.Should().BeFalse(because: "the castle stands");
        CastleDraw().SiteProgress.Should().BeNull(because: "a castle that stands is drawn whole");
        ObjectDraws
            .Of(map, game.Players.CastleOf(0))
            .OfType<BuildingDraw>()
            .Single()
            .SiteProgress.Should()
            .BeNull(because: "without the game's buildings, as in the map view, the castle is drawn whole");
    }

    // The view draws the castle under construction by its progress word, so each move of the word and the pass it stands are changes of the
    // object layer the view must redraw.
    [TestMethod]
    public void TheObjectLayerWatchReportsEveryMoveOfTheCastlesProgressAndThePassItStands()
    {
        var (_, game) = CastleWorld();
        var castle = game.Buildings[0];
        var watch = new ObjectLayerWatch();
        watch.Changed(game);
        var moves = 0;

        while (castle.Constructing && game.TickCount < 20_000)
        {
            var before = castle.Progress;
            game.Tick();
            var changed = watch.Changed(game);
            if (castle.Progress != before)
            {
                moves++;
                changed
                    .Should()
                    .BeTrue(because: $"tick {game.TickCount}: progress {before:X4} to {castle.Progress:X4}");
            }
        }

        castle.Constructing.Should().BeFalse(because: "the castle stands");
        moves.Should().BeGreaterThan(1);
    }

    // A stroke raises the progress of a boat with no object changing, so the watch reads it: here a tick runs and the progress moves alone.
    [TestMethod]
    public void TheObjectLayerWatchReportsTheGrowthOfABoat()
    {
        var (_, game) = CastleWorld();
        var castle = game.Buildings[0];
        var watch = new ObjectLayerWatch();
        game.Tick();
        watch.Changed(game);

        game.Tick();
        watch.Changed(game).Should().BeFalse(because: "nothing drawn changed");
        game.Tick();
        castle.BoatProgress = 1;
        var digest = game.Digest();

        watch.Changed(game).Should().BeTrue();
        ObjectDraws.Of(game.Map, buildings: game.Buildings).Should().NotBeEmpty();
        game.Digest().Should().Be(digest, because: "drawing reads the game and writes nothing (INV-0016)");
    }

    // Player 1 places its castle first (building slot 0), then player 0 places its own at the first node the placement accepts.
    static (Map Map, Game Game) TwoCastleWorld()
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
        var game = GameFactory.Create(
            MadeProgram.Made(),
            map,
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1 }] }
        );

        bool Place(int player, int x, int y)
        {
            var revision = game.Revision;
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = player,
                    Kind = CommandKind.PlaceCastle,
                    X = x,
                    Y = y,
                }
            );
            game.ApplyCommands();

            return game.Revision > revision;
        }

        Place(1, 15, 5).Should().BeTrue(because: "the site of the emulator's list");
        for (var y = 0; y < map.Size.Height && !game.Players.HasCastle(0); y++)
        {
            for (var x = 0; x < map.Size.Width && !game.Players.HasCastle(0); x++)
            {
                Place(0, x, y);
            }
        }

        game.Players.HasCastle(0).Should().BeTrue(because: "a node takes player 0's castle");

        return (map, game);
    }

    [TestMethod]
    public void TheCastleCountIsTheCastlesThatStandAndTheOtherCastlesAreThoseOfPlayers1To3()
    {
        var (_, game) = TwoCastleWorld();
        var fresh = GameFactory.Create(
            MadeProgram.Made(),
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

        ObjectDraws.CastleCount(game).Should().Be(2);
        ObjectDraws.OtherCastlesOf(game).Should().Equal(game.Players.CastleOf(1)!.Value);
        ObjectDraws.CastleCount(fresh).Should().Be(0);
        ObjectDraws.OtherCastlesOf(fresh).Should().BeEmpty();
    }

    [TestMethod]
    public void EveryPlayersCastleIsDrawnByItsOwnProgressWord()
    {
        var (map, game) = TwoCastleWorld();
        game.Buildings[0].Player.Should().Be(1, because: "player 1 placed first, so its castle is building slot 0");
        game.Buildings[0].Progress = 0x0111;
        game.Buildings[game.StorageOf(0).BuildingSlot].Progress = 0x0222;

        var draws = ObjectDraws
            .Of(map, game.Players.CastleOf(0), game.Buildings, otherCastles: ObjectDraws.OtherCastlesOf(game))
            .OfType<BuildingDraw>()
            .Where(draw => draw.Type == BuildingType.Castle)
            .ToList();

        draws
            .Select(draw => draw.SiteProgress)
            .Should()
            .BeEquivalentTo(new ushort?[] { 0x0222, 0x0111 }, because: "each castle reads its own building");
    }

    [TestMethod]
    public void TheCastleFlagOfPlayer1IsDrawnInItsPlayersColor()
    {
        var (map, game) = TwoCastleWorld();

        var draws = ObjectDraws.Of(
            map,
            game.Players.CastleOf(0),
            game.Buildings,
            otherCastles: ObjectDraws.OtherCastlesOf(game)
        );

        draws
            .OfType<MapObjectDraw>()
            .Where(draw => draw.Object == MapObject.Flag)
            .Select(draw => draw.Player)
            .Should()
            .Contain(1);
    }

    [TestMethod]
    public void AHutIsDrawnLikeTheCastleAtItsNodeAsAWoodcuttersBuilding()
    {
        // The hut at 16,2 stands tied to the flag at 17,3 (the road test world of HutTests); its node's height is read from
        // the map: x = 16 * 32 - 2 * 16, y = 2 * 20 - height * 4.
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
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        var game = GameFactory.Create(
            new RuleTables(classes, MadeProgram.MadeStartStock(), catalog: TestCatalog.StandIn()),
            map
        );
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
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 17,
                Y = 3,
            }
        );
        game.Tick();
        Huts.PlaceAndTick(game, 16, 2);
        var height = map.At(16, 2).Height;

        var draws = ObjectDraws.Of(map, game.Players.CastleOf(0), game.Buildings);

        draws
            .OfType<BuildingDraw>()
            .Single(draw => draw.Type == BuildingType.Woodcutter)
            .Should()
            .Be(
                new BuildingDraw
                {
                    Row = 2,
                    X = 480,
                    Y = 40 - height * 4,
                    Type = BuildingType.Woodcutter,
                }
            );
        draws.Select(draw => draw.Row).ToList().Should().Equal(draws.Select(draw => draw.Row).Order().ToList());
    }

    [TestMethod]
    public void ABuildingSiteIsDrawnAtItsNodeWithItsProgressAndAFinishedBuildingWithNone()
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
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        var sizes = Enumerable.Repeat((byte)1, TestCatalog.BuildingSlots).ToArray();
        sizes[TestCatalog.CodeOf(BuildingType.Sawmill)] = 2;
        var game = GameFactory.Create(
            new RuleTables(
                classes,
                MadeProgram.MadeStartStock(),
                catalog: TestCatalog.StandIn(TestCatalog.Buildings(sizes: sizes))
            ),
            map
        );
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
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 17,
                Y = 3,
            }
        );
        game.Tick();
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = 16,
                Y = 2,
                Building = BuildingType.Stonecutter,
            }
        );
        game.Tick();
        game.Buildings[1].Constructing.Should().BeTrue(because: "the command placed a site");

        var draws = ObjectDraws.Of(map, game.Players.CastleOf(0), game.Buildings).OfType<BuildingDraw>().ToList();

        var height = map.At(16, 2).Height;
        draws
            .Should()
            .Contain(
                new BuildingDraw
                {
                    Row = 2,
                    X = 480,
                    Y = 40 - height * 4,
                    Type = BuildingType.Stonecutter,
                    SiteProgress = 1,
                }
            );
        draws.Count(draw => draw.Type == BuildingType.Castle).Should().Be(1, because: "the castle is drawn once");
    }

    [TestMethod]
    public void AFinishedBuildingOfEachTypeIsDrawnWithItsType()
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
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        var game = GameFactory.Create(
            new RuleTables(classes, MadeProgram.MadeStartStock(), catalog: TestCatalog.StandIn()),
            map
        );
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
        game.PlaceFinishedBuilding(BuildingType.Forester, 16, 2).Should().BeTrue();

        var draws = ObjectDraws.Of(map, game.Players.CastleOf(0), game.Buildings).OfType<BuildingDraw>().ToList();

        draws.Any(draw => draw.Type == BuildingType.Forester && draw.SiteProgress is null).Should().BeTrue();
    }

    [TestMethod]
    public void AFlagIsDrawnLikeAnObjectOfTheFlagKindAtItsAnimationStep()
    {
        var (map, game) = CastleWorld();

        var draws = ObjectDraws.Of(map, game.Players.CastleOf(0), counter: 8);

        draws
            .Should()
            .Contain(
                new MapObjectDraw
                {
                    Row = 6,
                    X = 416,
                    Y = 60,
                    Object = MapObject.Flag,
                    Step = 8,
                }
            );
    }

    // Flag_Place stores the placing player in the flag (0x4422c5) and the draw reads it back (0x44db26): the flag stands on its player's land.
    [TestMethod]
    public void AFlagIsDrawnForThePlayerWhoOwnsItsNode()
    {
        var (map, game) = CastleWorld();
        map.At(16, 6).Owner = Owner.Player(1);

        var flag = ObjectDraws
            .Of(map, game.Players.CastleOf(0))
            .OfType<MapObjectDraw>()
            .Single(draw => draw.Object == MapObject.Flag);

        flag.Player.Should().Be(1);
    }

    [TestMethod]
    public void AFlagIsDrawnOnTheNodeWhereItsRoadsMeet()
    {
        // In the original's picture the roads meet at the foot of a flag's pole. Roads and the pick use the node's
        // point, Camera.NodePosition lifted by the node's height, so the flag's draw position is that point.
        var (map, game) = CastleWorld();
        var (x, y) = Camera.NodePosition(16, 6);
        var lift = map.At(16, 6).Height * TerrainTriangles.HeightStep;

        var flag = ObjectDraws
            .Of(map, game.Players.CastleOf(0))
            .OfType<MapObjectDraw>()
            .Single(draw => draw.Object == MapObject.Flag);

        (((int, int))((flag.X, flag.Y))).Should().Be((x, y - lift));
    }

    // **Inferred:** the offsets of a good come from the decompile of 0x44db26 and 0x44de9a; no emulator or debugger run
    // of the draw confirms them (docs/rules/woodcutting.md, Drawing). The castle's flag stands at 16,6 on height 15 and
    // is drawn at 416,60.
    static List<ObjectTerm> FlagDrawsWith(params int[] goods) =>
        FlagDrawsOf([.. goods.Select(good => TestCatalog.GoodOf(good))]);

    static List<ObjectTerm> FlagDrawsOf(IReadOnlyList<Good> goods)
    {
        var (map, game) = CastleWorld();
        var flagGoods = new Dictionary<(int, int), IReadOnlyList<Good>> { [(16, 6)] = goods };

        return [.. ObjectDraws.Of(map, game.Players.CastleOf(0), null, flagGoods).Where(draw => draw.Row == 6)];
    }

    [TestMethod]
    public void TheGoodsOfAFlagFollowTheOriginalsOrderPlacesZeroToTwoBeforeTheFlagAndTheRestAfterIt()
    {
        var draws = FlagDrawsWith(1, 2, 3, 4, 5, 6, 7, 8);

        var flag = draws.FindIndex(draw => draw is MapObjectDraw { Object.Code: 1 });
        // The places 0 to 2 are drawn before the flag at (+6, -4), (+10, -2), (-4, -4) of the flag's draw position at
        // 416,60; the places 3 to 7 after it at (+10, +2), (-8, -2), (+6, +4), (-8, +2), (-4, +4).
        draws
            .Skip(flag - 3)
            .Take(9)
            .ToList()
            .Should()
            .Equal([
                new GoodAtFlag
                {
                    Row = 6,
                    X = 422,
                    Y = 56,
                    Good = TestCatalog.GoodOf(1),
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 426,
                    Y = 58,
                    Good = TestCatalog.GoodOf(2),
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 412,
                    Y = 56,
                    Good = TestCatalog.GoodOf(3),
                },
                new MapObjectDraw
                {
                    Row = 6,
                    X = 416,
                    Y = 60,
                    Object = MapObject.Flag,
                    Step = 0,
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 426,
                    Y = 62,
                    Good = TestCatalog.GoodOf(4),
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 408,
                    Y = 58,
                    Good = TestCatalog.GoodOf(5),
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 422,
                    Y = 64,
                    Good = TestCatalog.GoodOf(6),
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 408,
                    Y = 62,
                    Good = TestCatalog.GoodOf(7),
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 412,
                    Y = 64,
                    Good = TestCatalog.GoodOf(8),
                },
            ]);
    }

    [TestMethod]
    public void TheCastleAndAHutAreDrawnAfterTheLastTermOfTheirRowAndBeforeTheFirstOfTheNextRow()
    {
        // The castle at 15,5 with its flag at 16,6 (goods on it), and the hut at 16,2 tied to the flag at 17,3.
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
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        var game = GameFactory.Create(
            new RuleTables(classes, MadeProgram.MadeStartStock(), catalog: TestCatalog.StandIn()),
            map
        );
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
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 17,
                Y = 3,
            }
        );
        game.Tick();
        Huts.PlaceAndTick(game, 16, 2);
        var flagGoods = new Dictionary<(int, int), IReadOnlyList<Good>> { [(16, 6)] = [TestCatalog.GoodOf(1)] };

        var draws = ObjectDraws.Of(map, game.Players.CastleOf(0), game.Buildings, flagGoods);

        // Map of the seed 1234,5678,9ABC: the objects of rows 2 to 6 in row-major order, the
        // hut (code 2 at 16,2) and the castle (code 4 at 15,5) among them. Each building follows the last object of its
        // row, where the next row's first object follows; the flag's good (place 0) precedes the flag. The castle is under construction
        // at a progress of 0.
        draws
            .Where(draw => draw.Row is >= 2 and <= 6)
            .ToList()
            .Should()
            .Equal([
                new MapObjectDraw
                {
                    Row = 2,
                    X = 480,
                    Y = 8,
                    Object = new MapObject { Code = 2 },
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 2,
                    X = 576,
                    Y = 40,
                    Object = new MapObject { Code = 31 },
                    Step = 0,
                },
                new BuildingDraw
                {
                    Row = 2,
                    X = 480,
                    Y = 8,
                    Type = BuildingType.Woodcutter,
                },
                new MapObjectDraw
                {
                    Row = 3,
                    X = 496,
                    Y = 40,
                    Object = MapObject.Flag,
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 3,
                    X = 656,
                    Y = 60,
                    Object = new MapObject { Code = 89 },
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 3,
                    X = 720,
                    Y = 60,
                    Object = new MapObject { Code = 88 },
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 4,
                    X = 416,
                    Y = 20,
                    Object = new MapObject { Code = 16 },
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 4,
                    X = 448,
                    Y = 36,
                    Object = new MapObject { Code = 9 },
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 5,
                    X = 400,
                    Y = 40,
                    Object = new MapObject { Code = 4 },
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 5,
                    X = 752,
                    Y = 100,
                    Object = new MapObject { Code = 89 },
                    Step = 0,
                },
                new BuildingDraw
                {
                    Row = 5,
                    X = 400,
                    Y = 40,
                    Type = BuildingType.Castle,
                    SiteProgress = 0,
                },
                new MapObjectDraw
                {
                    Row = 6,
                    X = 224,
                    Y = 60,
                    Object = new MapObject { Code = 9 },
                    Step = 0,
                },
                new MapObjectDraw
                {
                    Row = 6,
                    X = 256,
                    Y = 60,
                    Object = new MapObject { Code = 8 },
                    Step = 0,
                },
                new GoodAtFlag
                {
                    Row = 6,
                    X = 422,
                    Y = 56,
                    Good = TestCatalog.GoodOf(1),
                },
                new MapObjectDraw
                {
                    Row = 6,
                    X = 416,
                    Y = 60,
                    Object = MapObject.Flag,
                    Step = 0,
                },
            ]);
    }

    [TestMethod]
    public void AnEmptyPlaceDrawsNoTermAndAGoodIsNamedByItsGoodWhateverItsBits()
    {
        var empty = FlagDrawsWith(0, 0, 0, 0, 0, 0, 0, 0);
        var one = FlagDrawsOf([TestCatalog.AiToken, .. Enumerable.Repeat(Good.None, 7)]);

        empty.OfType<GoodAtFlag>().Should().BeEmpty();
        one.Count.Should().Be(empty.Count + 1);
        one.Should()
            .Contain(
                new GoodAtFlag
                {
                    Row = 6,
                    X = 422,
                    Y = 56,
                    Good = new Good { Name = "ai-token" },
                }
            );
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void AResourceIsNeverDrawn()
    {
        var map = Generated();

        map.Deposits.Should().NotBeEmpty();
        ObjectDraws.Of(map).Should().HaveCount(map.Objects.Count);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryWaterTileIsARippleSixteenPixelsWestOfItsNodeWithNoHeight()
    {
        var map = Generated();
        var width = map.Size.Width;
        var tiles = Enumerable.Range(0, map.Count).Where(tile => map.At(tile).WaterTriangle).ToList();

        var draws = ObjectDraws.WaterOf(map, 40);

        tiles.Should().NotBeEmpty();
        draws
            .Should()
            .Equal(
                tiles
                    .Select(tile => new WaterRipple
                    {
                        Row = tile / width,
                        X = Camera.NodePosition(tile % width, tile / width).X - 16,
                        Y = Camera.NodePosition(tile % width, tile / width).Y,
                        Tile = tile,
                        Step = 40,
                    })
                    .ToList()
            );
    }

    // The flames a test source places: two for a woodcutter's hut, one for an early site, none for anything else.
    static readonly Flame[] HutFlames =
    [
        new()
        {
            Size = FlameSize.Small,
            X = -3,
            Y = -10,
        },
        new()
        {
            Size = FlameSize.Large,
            X = 4,
            Y = -12,
        },
    ];

    static readonly Flame[] EarlySiteFlames =
    [
        new()
        {
            Size = FlameSize.Small,
            X = 1,
            Y = -5,
        },
    ];

    static IReadOnlyList<Flame> TestFlames(BuildingType type, bool earlySite) =>
        earlySite ? EarlySiteFlames
        : type == BuildingType.Woodcutter ? HutFlames
        : [];

    static Map MadeMap() =>
        MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );

    // A building on the node that was taken down at the clock 100 and has had no turn since.
    static Building Burning(BuildingType type, int x, int y, bool constructing = false, ushort progress = 0) =>
        new(type, x, y, 1, constructing)
        {
            IsDemolishing = true,
            BurnLeft = 0x7ff,
            Stamp = 100,
            Progress = progress,
        };

    static FlameDraw FlameAt(int row, int x, int y, FlameSize size, int phase) =>
        new()
        {
            Row = row,
            X = x,
            Y = y,
            Size = size,
            Phase = phase,
        };

    [TestMethod]
    [DataRow(2, 16, 2, -14, 2 - 4)]
    [DataRow(3, 21, 3, 13, -18 - 3)]
    [DataRow(6, 22, 1, -12, -21 - 3)]
    public void AMilitaryBuildingWithKnightsFliesTheMarkOfItsEnemyDistanceRightAfterIt(
        int knights,
        int type,
        int distance,
        int dx,
        int dy
    )
    {
        var map = MadeMap();
        BuildingType[] types = [BuildingType.GuardHut, BuildingType.Watchtower, BuildingType.LargeCastle];
        var building = new Building(
            types[
                type switch
                {
                    16 => 0,
                    21 => 1,
                    _ => 2,
                }
            ],
            16,
            2,
            1
        )
        {
            EnemyDistance = distance,
        };
        for (var i = 0; i < knights; i++)
        {
            building.Knights.Add(1);
            building.Occupied = true;
        }

        var (x, y) = Camera.NodePosition(16, 2);
        y -= map.At(16, 2).Height * TerrainTriangles.HeightStep;

        var draws = ObjectDraws
            .Of(map, buildings: [building], counter: 8)
            .Where(draw => draw is BuildingDraw or DistanceMarkDraw)
            .ToList();

        draws
            .Should()
            .Equal([
                new BuildingDraw
                {
                    Row = 2,
                    X = x,
                    Y = y,
                    Type = building.Type,
                },
                new DistanceMarkDraw
                {
                    Row = 2,
                    X = x + dx,
                    Y = y + dy,
                    Distance = distance,
                    Phase = 1,
                },
            ]);
    }

    // The stub 0x44e64b draws the boat from byte 9 of a finished boat builder alone, 10 pixels left of and 5 below where it draws the house
    // (the emulator verb draw, boat-draws.txt).
    [TestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(7)]
    public void ABoatBuilderShowsItsGrowingBoatRightAfterTheHouseAndDrawingKeepsItsProgress(int progress)
    {
        var building = new Building(BuildingType.BoatBuilder, 16, 2, 1) { BoatProgress = progress };
        var (x, y) = Camera.NodePosition(16, 2);
        y -= MadeMap().At(16, 2).Height * TerrainTriangles.HeightStep;

        var draws = ObjectDraws.Of(MadeMap(), buildings: [building]);
        var house = draws.FindIndex(draw => draw is BuildingDraw);

        draws[house + 1]
            .Should()
            .Be(
                new BoatDraw
                {
                    Row = 2,
                    X = x - 10,
                    Y = y + 5,
                    Progress = progress,
                }
            );
        building.BoatProgress.Should().Be(progress);
    }

    [TestMethod]
    public void ABoatBuilderWithoutProgressShowsNoBoat()
    {
        var building = new Building(BuildingType.BoatBuilder, 16, 2, 1);

        ObjectDraws.Of(MadeMap(), buildings: [building]).OfType<BoatDraw>().Should().BeEmpty();
    }

    // The cross an attackable building shows (INV-0016: judged from the building's own state): another player's finished, occupied military
    // building at the enemy distance 3.
    static IEnumerable<AttackCrossDraw> Crosses(Building building, ContentCatalog? catalog = null) =>
        ObjectDraws
            .Of(MadeMap(), buildings: [building], catalog: catalog ?? TestCatalog.StandIn(TestCatalog.Buildings()))
            .OfType<AttackCrossDraw>();

    // A catalog whose guard hut states no attack, as a content set may state it (INV-0014).
    static ContentCatalog GuardHutWithNoAttack() =>
        TestCatalog.StandIn(
            TestCatalog
                .Buildings()
                .Select(entry => entry.Name == BuildingType.GuardHut.Name ? entry with { Attack = null } : entry)
        );

    static Building Enemy(int player = 1, int distance = 3, int knights = 1, BuildingType? type = null)
    {
        var building = new Building(type ?? BuildingType.GuardHut, 16, 2, 1)
        {
            EnemyDistance = distance,
            Player = player,
        };
        for (var i = 0; i < knights; i++)
        {
            building.Knights.Add(1);
            building.Occupied = true;
        }

        return building;
    }

    [TestMethod]
    [DataRow("guard-hut")]
    [DataRow("watchtower")]
    [DataRow("large-castle")]
    public void AnOccupiedEnemyMilitaryBuildingAtDistance3ShowsTheCrossAtItsNode(string type)
    {
        var building = Enemy(type: new BuildingType { Name = type });
        var (x, y) = Camera.NodePosition(16, 2);
        y -= MadeMap().At(16, 2).Height * TerrainTriangles.HeightStep;

        Crosses(building).Should().ContainSingle().Which.Row.Should().Be(2);
        Crosses(building).Single().X.Should().Be(x);
        (Crosses(building).Single().Y < y).Should().BeTrue(because: "the cross stands above the building");
    }

    [TestMethod]
    public void AnOwnBuildingAFarterOneAnEmptyOneAConstructingOneAndAWorkshopShowNoCross()
    {
        var constructing = Enemy();
        constructing.Constructing = true;

        Crosses(Enemy(player: 0)).Should().BeEmpty();
        Crosses(Enemy(distance: 2)).Should().BeEmpty();
        Crosses(Enemy(knights: 0)).Should().BeEmpty();
        Crosses(constructing).Should().BeEmpty();
        Crosses(Enemy(type: BuildingType.Baker)).Should().BeEmpty();
    }

    [TestMethod]
    public void TheCrossFollowsTheCatalogsAttackNotTheBuildingsType()
    {
        Crosses(Enemy(), GuardHutWithNoAttack()).Should().BeEmpty(because: "the guard hut's entry states no attack");
        Crosses(Enemy(type: BuildingType.Watchtower), GuardHutWithNoAttack()).Should().ContainSingle();
    }

    [TestMethod]
    public void WithNoCatalogNoCrossIsDrawn()
    {
        ObjectDraws.Of(MadeMap(), buildings: [Enemy()]).OfType<AttackCrossDraw>().Should().BeEmpty();
    }

    [TestMethod]
    public void AMilitaryBuildingWithNoKnightFliesNoMark()
    {
        var building = new Building(BuildingType.GuardHut, 16, 2, 1) { EnemyDistance = 3 };

        ObjectDraws.Of(MadeMap(), buildings: [building]).OfType<DistanceMarkDraw>().Should().BeEmpty();
    }

    [TestMethod]
    public void ABurningHutAndABurningEarlySiteAreDrawnEachWithItsFlamesRightAfterIt()
    {
        var map = MadeMap();
        Building[] buildings =
        [
            Burning(BuildingType.Woodcutter, 16, 2),
            Burning(BuildingType.Stonecutter, 20, 2, constructing: true, progress: 1),
        ];
        var (hutX, hutY) = Camera.NodePosition(16, 2);
        hutY -= map.At(16, 2).Height * TerrainTriangles.HeightStep;
        var (siteX, siteY) = Camera.NodePosition(20, 2);
        siteY -= map.At(20, 2).Height * TerrainTriangles.HeightStep;

        var draws = ObjectDraws
            .Of(map, buildings: buildings, clock: 100, flames: TestFlames)
            .Where(draw => draw is BuildingDraw or FlameDraw)
            .ToList();

        draws
            .Should()
            .Equal([
                new BuildingDraw
                {
                    Row = 2,
                    X = hutX,
                    Y = hutY,
                    Type = BuildingType.Woodcutter,
                },
                FlameAt(2, hutX - 3, hutY - 10, FlameSize.Small, 0),
                FlameAt(2, hutX + 4, hutY - 12, FlameSize.Large, 3),
                new BuildingDraw
                {
                    Row = 2,
                    X = siteX,
                    Y = siteY,
                    Type = BuildingType.Stonecutter,
                    SiteProgress = 1,
                },
                FlameAt(2, siteX + 1, siteY - 5, FlameSize.Small, 0),
            ]);
    }

    [TestMethod]
    [DataRow(100, 0, 3)]
    [DataRow(108, 1, 4)]
    [DataRow(116, 2, 5)]
    [DataRow(156, 7, 2)]
    public void TheFlamesPhaseFollowsTheCountdownAtTheClockWhileTheStoredCountdownStaysTheSame(
        int clock,
        int first,
        int second
    )
    {
        var hut = Burning(BuildingType.Woodcutter, 16, 2);

        var phases = ObjectDraws
            .Of(MadeMap(), buildings: [hut], clock: (ushort)clock, flames: TestFlames)
            .OfType<FlameDraw>()
            .Select(flame => flame.Phase)
            .ToList();

        phases.Should().Equal([first, second]);
        hut.BurnLeft.Should().Be((ushort)0x7ff, because: "the view writes no countdown");
        hut.Stamp.Should().Be((ushort)100, because: "the view writes no stamp");
    }

    [TestMethod]
    public void ABuildingWhoseCountdownHasRunOutIsDrawnWithNeitherItselfNorItsFlames()
    {
        Building[] buildings = [Burning(BuildingType.Woodcutter, 16, 2)];

        int Drawn(int clock) =>
            ObjectDraws
                .Of(MadeMap(), buildings: buildings, clock: (ushort)clock, flames: TestFlames)
                .Count(draw => draw is BuildingDraw or FlameDraw);

        Drawn(100 + 0x7ff).Should().Be(3, because: "a countdown of 0 still draws");
        Drawn(100 + 0x800).Should().Be(0, because: "a countdown below 0 draws nothing");
        ObjectDraws
            .Of(MadeMap(), buildings: [Building.Free()], clock: 100, flames: TestFlames)
            .Count(draw => draw is BuildingDraw or FlameDraw)
            .Should()
            .Be(0, because: "a freed slot draws nothing");
    }

    [TestMethod]
    [DataRow(false, 0, false)]
    [DataRow(true, 1, true)]
    [DataRow(true, 15999, true)]
    [DataRow(true, 16000, false)]
    public void OnlyASiteBelow16000ProgressTakesTheFlamesOfAnEarlySite(bool constructing, int progress, bool early)
    {
        var asked = new List<bool>();
        IReadOnlyList<Flame> Flames(BuildingType type, bool earlySite)
        {
            asked.Add(earlySite);

            return [];
        }

        ObjectDraws.Of(
            MadeMap(),
            buildings: [Burning(BuildingType.Woodcutter, 16, 2, constructing, (ushort)progress)],
            clock: 100,
            flames: Flames
        );

        asked.Should().Equal([early]);
    }

    [TestMethod]
    public void BuildingTheDrawListOfABurningBuildingLeavesTheGameAsItWas()
    {
        // The removal tests' rule tables give the hut's object the class of a building, which the Remove click needs.
        var map = MadeMap();
        var game = GameFactory.Create(MadeProgram.RemovalTables(), map);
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
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 17,
                Y = 3,
            }
        );
        game.Tick();
        Huts.PlaceAndTick(game, 16, 2);
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.RemoveBuilding,
                X = 16,
                Y = 2,
            }
        );
        game.Tick();
        game.Tick();
        game.Buildings.Any(building => building.IsDemolishing).Should().BeTrue(because: "the hut burns");
        var before = game.Digest();

        var draws = ObjectDraws.Of(
            map,
            game.Players.CastleOf(0),
            game.Buildings,
            ObjectDraws.FlagGoodsOf(game),
            0,
            game.Clock.Now,
            TestFlames
        );

        draws.OfType<FlameDraw>().Any().Should().BeTrue(because: "the flames are drawn");
        game.Digest().Should().Be(before);
    }
}
