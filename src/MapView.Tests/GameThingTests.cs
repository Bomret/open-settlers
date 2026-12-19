using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The things of a game (Thing.Of(Game, ...)) on the map of the seed 1234,5678,9ABC: the castle at 15,5 with its flag at
// 16,6; flags at 18,6 (slot 1), 19,4 (2) and 17,3 (3); a road from the castle's flag two steps east to 18,6 and a road
// from there north twice and east to 19,4, and a road from 17,3 east and south-east to 19,4; a woodcutter's hut at 16,2 on the flag at 17,3.
[TestClass]
public sealed class GameThingTests
{
    // Made-up tables as HutTests has them: every object class is 0 except the flag's, code 1, which is 3.
    static RuleTables Made()
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        classes[2] = 4;

        return new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            [.. Enumerable.Repeat((ushort)100, RuleTables.StepTimeCount)],
            [.. Enumerable.Repeat((ushort)16, RuleTables.ScanWindowCount)],
            catalog: TestCatalog.WithDoors(),
            noBuildingDoor: 8
        );
    }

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
            // No tree stands anywhere, so the woodcutter waits in his hut.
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
        foreach (var (x, y) in new[] { (18, 6), (19, 4), (17, 3) })
        {
            Do(game, CommandKind.PlaceFlag, x, y);
        }

        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);
        Do(game, CommandKind.BuildRoad, 18, 6, [5, 5, 0]);
        Do(game, CommandKind.BuildRoad, 17, 3, [0, 1]);
        Huts.PlaceAndTick(game, 16, 2);

        return game;
    }

    static void Do(Game game, int kind, int x, int y, int[]? directions = null)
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
            }
        );
        game.Tick();
    }

    static List<string> Lines(Game game) =>
        [.. Thing.Of(game, new NameTable(MadeProgram.Made())).Select(thing => thing.Line())];

    [TestMethod]
    public void AStorageBuildingShowsItsStockAndTheSettlersWaitingInIt()
    {
        var game = World();
        var item = game.Storages.OfPlayer(0).Single();
        var before = item.Count(Good.Plank);
        item.Add(Good.Plank, 3);
        var waiting = game.Settlers.Count(s =>
            s.Activity is WaitsInCastle { Storage: var storage } && storage == item.Slot
        );

        var castle = Thing
            .Of(game, new NameTable(MadeProgram.Made()))
            .Single(thing => thing.Line().StartsWith("building 15,5 ", StringComparison.Ordinal));

        castle.Values.ToList().Should().Contain(("stock:plank", (before + 3).ToString()));
        castle.Values.ToList().Should().Contain(("waiting", waiting.ToString()));
    }

    static Thing StorehouseThing(Game game) =>
        Thing
            .Of(game, new NameTable(MadeProgram.Made()))
            .Single(thing => thing.Line().StartsWith("building 16,10 ", StringComparison.Ordinal));

    [TestMethod]
    public void AStorehouseWithItsKeeperShowsItsStockAndNoSettlersWaitingInIt()
    {
        var game = ClickDecisionTests.StorageWorld();
        var item = game.Storages.OfPlayer(0).Last();
        item.Add(Good.Plank, 3);
        item.Add(Good.Stone, 2);

        var values = StorehouseThing(game).Values.ToList();

        values.Should().Contain(("stock:plank", "3"));
        values.Should().Contain(("stock:stone", "2"));
        values.Should().Contain(("stock:log", "0"));
        values.Should().Contain(("waiting", "0"));
    }

    [TestMethod]
    public void AStorehouseWhoseKeeperHasNotArrivedShowsNoStock()
    {
        var game = ClickDecisionTests.StorageWorld(keeperIn: false);

        StorehouseThing(game)
            .Values.Any(value => value.Item1.StartsWith("stock:", StringComparison.Ordinal))
            .Should()
            .BeFalse();
    }

    [TestMethod]
    public void ABuildingThatIsNoStorageShowsNoStock()
    {
        var hut = Thing
            .Of(World(), new NameTable(MadeProgram.Made()))
            .Single(thing => thing.Line().StartsWith("building 16,2 ", StringComparison.Ordinal));

        hut.Values.Any(value => value.Item1.StartsWith("stock:", StringComparison.Ordinal) || value.Item1 == "waiting")
            .Should()
            .BeFalse();
    }

    [TestMethod]
    public void EachFlagShowsItsSlotAtItsNode()
    {
        var lines = Lines(World());

        lines
            .Where(line => line.StartsWith("flag ", StringComparison.Ordinal))
            .ToArray()
            .Should()
            .BeEquivalentTo([
                "flag 16,6 slot=0 id=flag#0.1",
                "flag 18,6 slot=1 id=flag#1.1",
                "flag 19,4 slot=2 id=flag#2.1",
                "flag 17,3 slot=3 id=flag#3.1",
            ]);
    }

    [TestMethod]
    public void AFlagNamesTheGoodsOnItsPlacesInTheOrderOfThePlaces()
    {
        var game = World();
        foreach (var (place, good) in new[] { (0, Good.Foods[1]), (3, Good.Foods[2]), (5, TestCatalog.AiToken) })
        {
            game.Flags[1].Places[place].Lay(good, null, null);
            game.Flags[1].MarkGoodsTurnDue();
        }

        var lines = Lines(game);

        lines.Should().Contain("flag 18,6 slot=1 id=flag#1.1 goods=pig,meat,ai-token");
        lines.Should().Contain("flag 16,6 slot=0 id=flag#0.1");
    }

    [TestMethod]
    [DataRow(2, "pig")]
    [DataRow(5, "flour")]
    public void ASettlerWhoCarriesAGoodNamesIt(int good, string name)
    {
        var settler = new Settler(new Carrier(), 0, 3, 4, 0, new PutsDownGood { Good = TestCatalog.GoodOf(good) });

        Thing.Of(settler, TestCatalog.Default).Values.ToList().Should().Contain(("carrying", name));
    }

    [TestMethod]
    public void ASettlerWhoCarriesAGoodWithNoCodeShowsItsNameAndNoRawModeValue()
    {
        var settler = new Settler(new Carrier(), 0, 3, 4, 0, new PutsDownGood { Good = TestCatalog.AiToken });
        var values = Thing.Of(settler, TestCatalog.WithAiToken()).Values.ToList();

        values.Should().Contain(("carrying", "ai-token"));
        values.Any(value => value.Item1 == "mode").Should().BeFalse();
    }

    [TestMethod]
    public void ACarrierWhoHandsOverAGoodWithNoCodeShowsItsNameAndNoRawModeValue()
    {
        var load = new Load { Good = TestCatalog.AiToken, Destination = null };
        var settler = new Settler(
            new Carrier(),
            0,
            3,
            4,
            0,
            new HandsOver
            {
                Load = load,
                Heading = new Heading { Value = 0 },
            }
        );
        var values = Thing.Of(settler, TestCatalog.WithAiToken()).Values.ToList();

        values.Should().Contain(("carrying", "ai-token"));
        values.Any(value => value.Item1 == "mode").Should().BeFalse();
    }

    [TestMethod]
    public void ACarrierWhoHandsOverAnOriginalGoodShowsItsRawModeValueAndNoName()
    {
        var load = new Load { Good = Good.Log, Destination = null };
        var settler = new Settler(
            new Carrier(),
            0,
            3,
            4,
            0,
            new HandsOver
            {
                Load = load,
                Heading = new Heading { Value = 0 },
            }
        );
        var values = Thing.Of(settler, TestCatalog.Default).Values.ToList();

        values.Any(value => value.Item1 == "mode").Should().BeTrue();
        values.Any(value => value.Item1 == "carrying").Should().BeFalse();
    }

    [TestMethod]
    public void ASettlerWhoseResidueHoldsTheWordOfAGoodWithNoCodeShowsNoRawModeValue()
    {
        var catalog = TestCatalog.WithAiToken();
        var putsDown = new Settler(new Carrier(), 0, 3, 4, 0, new PutsDownGood { Good = TestCatalog.AiToken });
        var settler = new Settler(
            new Carrier(),
            0,
            3,
            4,
            0,
            new Door { TimeLeft = 0 }.Carrying(SettlerEncoder.ResidueOf(putsDown, catalog))
        );
        var values = Thing.Of(settler, catalog).Values.ToList();

        values.Any(value => value.Item1 == "mode").Should().BeFalse();
    }

    [TestMethod]
    public void ASettlerWhoStepsOutOrPutsDownNoGoodShowsNoGoodAndDoesNotThrow()
    {
        foreach (
            var activity in new Activity[]
            {
                new PutsDownGood { Good = Good.None },
                new StepsOutWithGood { Good = Good.None },
            }
        )
        {
            var settler = new Settler(new Carrier(), 0, 3, 4, 0, activity);

            Thing.Of(settler, TestCatalog.Default).Values.Any(value => value.Item1 == "carrying").Should().BeFalse();
        }
    }

    [TestMethod]
    public void ASettlerWhoCarriesNothingShowsNoGood()
    {
        var settler = new Settler(new Carrier(), 0, 3, 4, 0, new BuildsCastle());

        Thing.Of(settler, TestCatalog.Default).Values.Any(value => value.Item1 == "carrying").Should().BeFalse();
    }

    [TestMethod]
    public void EachRoadNodeShowsOnceWithTheDirectionsItsRoadsLeaveIn()
    {
        var lines = Lines(World());

        lines
            .Where(line => line.StartsWith("road ", StringComparison.Ordinal))
            .ToArray()
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    "road 16,6 dirs=0",
                    "road 17,6 dirs=0,3",
                    "road 18,6 dirs=3,5",
                    "road 18,5 dirs=2,5",
                    "road 18,4 dirs=0,2",
                    "road 19,4 dirs=3,4",
                    "road 17,3 dirs=0",
                    "road 18,3 dirs=1,3",
                },
                because: string.Join("|", lines.Where(line => line.StartsWith("road ", StringComparison.Ordinal)))
            );
    }

    [TestMethod]
    public void TheCastleAndTheHutShowTheirRawTypeAndStatusAndTheirNames()
    {
        var lines = Lines(World());

        lines
            .Any(line =>
                line.StartsWith("building 15,5 type=0x18 player=0 constructing=", StringComparison.Ordinal)
                && line.EndsWith(" castle", StringComparison.Ordinal)
                && line.Contains(" status=0x", StringComparison.Ordinal)
                && line.Contains(" flag=0 worker=", StringComparison.Ordinal)
            )
            .Should()
            .BeTrue();
        lines
            .Any(line =>
                line.StartsWith("building 16,2 type=0x02 player=0 constructing=false ", StringComparison.Ordinal)
                && line.Contains(" flag=3 ", StringComparison.Ordinal)
                && line.EndsWith(" woodcutter-hut", StringComparison.Ordinal)
            )
            .Should()
            .BeTrue();
    }

    [TestMethod]
    public void EverySettlerShowsEveryValueTheEngineHoldsAtItsNode()
    {
        var game = World();
        for (var i = 0; i < 30; i++)
        {
            game.Tick();
        }

        var settlers = Lines(game).Where(line => line.StartsWith("settler ", StringComparison.Ordinal)).ToList();
        var first = game.Settlers[0];
        var raw = SettlerEncoder.Fields(first, TestCatalog.Default);

        settlers.Count.Should().Be(game.Settlers.Count);
        settlers
            .Contains(
                $"settler {first.X},{first.Y} job={JobWords.Of(TestCatalog.Default, first.Job)} state=0x{raw.State:x2} player={first.Player} "
                    + $"mode=0x{raw.Mode:x2} target={raw.Target} next=0x{raw.Next:x2} heading={raw.Heading} "
                    + $"frame={first.Frame} timer={first.Timer} stamp={raw.Stamp} id=settler#0.1 "
                    + $"{first.Job.Name} {NameTable.StateName(first.Activity.Code)}".TrimEnd()
            )
            .Should()
            .BeTrue(because: string.Join("\n", settlers.Take(3)));
    }

    [TestMethod]
    public void TheMapViewListsTheMapObjectsWithTheirNames()
    {
        var game = World();
        var names = new NameTable(MadeProgram.Made());

        var listed = Thing.Listed(false, game, game.Map, names);

        listed
            .Select(thing => thing.Line())
            .ToArray()
            .Should()
            .Equal([.. game.Map.Objects.Select(o => Thing.Of(o, names).Line())]);
        listed.Any(thing => thing.Name is not null).Should().BeTrue();
        listed.All(thing => thing.Kind == Thing.ObjectKind).Should().BeTrue();
    }

    [TestMethod]
    public void TheMapViewListsNothingWithoutAMap()
    {
        Thing.Listed(false, null, null, null).Should().BeEmpty();
    }

    [TestMethod]
    public void TheGameViewListsThePlacedCastleFlagsAndRoads()
    {
        var game = World();

        var lines = Thing
            .Listed(true, game, game.Map, new NameTable(MadeProgram.Made()))
            .Select(thing => thing.Line())
            .ToList();

        lines.Any(line => line.StartsWith("building 15,5 ", StringComparison.Ordinal)).Should().BeTrue();
        lines.Should().Contain("flag 16,6 slot=0 id=flag#0.1");
        lines.Any(line => line.StartsWith("road 17,6 ", StringComparison.Ordinal)).Should().BeTrue();
    }

    [TestMethod]
    public void TheGameViewBeforeAGameListsTheMapObjects()
    {
        var map = World().Map;

        Thing.Listed(true, null, map, null).Should().HaveCount(map.Objects.Count);
    }

    [TestMethod]
    public void NoNodeShowsAFlagOrABuildingAlsoAsAMapObject()
    {
        var lines = Lines(World());

        foreach (var node in new[] { "15,5", "16,6", "18,6", "19,4", "17,3", "16,2" })
        {
            lines
                .Any(line => line.StartsWith($"object {node} ", StringComparison.Ordinal))
                .Should()
                .BeFalse(because: $"an object line at {node}");
        }
    }

    [TestMethod]
    public void ABuildingTakenDownShowsItsRawStatusWithTheDemolishingBit()
    {
        var game = World();

        Do(game, CommandKind.RemoveBuilding, 16, 2);

        var hut = game.Buildings[1];
        hut.IsDemolishing.Should().BeTrue();
        Lines(game)
            .Contains(
                $"building 16,2 type=0x02 player=0 constructing=false status=0x{BuildingEncoder.Status(hut):x2} flag=3 worker={BuildingEncoder.Worker(hut)} id=building#1.1 flag-id=flag#3.1 woodcutter-hut"
            )
            .Should()
            .BeTrue();
    }

    [TestMethod]
    public void ABuildingBurnedDownAndAFlagTakenDownLeaveNoLine()
    {
        var game = World();

        Do(game, CommandKind.RemoveBuilding, 16, 2);
        for (var i = 0; i < 400; i++)
        {
            game.Tick();
        }

        Do(game, CommandKind.RemoveFlag, 18, 6);

        var lines = Lines(game);
        lines.Any(line => line.StartsWith("building 16,2 ", StringComparison.Ordinal)).Should().BeFalse();
        lines.Any(line => line.StartsWith("flag 18,6 ", StringComparison.Ordinal)).Should().BeFalse();
        lines.Any(line => line.StartsWith("flag -1,", StringComparison.Ordinal)).Should().BeFalse();
        lines.Any(line => line.StartsWith("building -1,", StringComparison.Ordinal)).Should().BeFalse();
    }

    [TestMethod]
    public void MapObjectsOffTheFlagsAndBuildingsStillShow()
    {
        var game = World();

        var objects = Lines(game).Count(line => line.StartsWith("object ", StringComparison.Ordinal));

        (objects > 0).Should().BeTrue();
        objects
            .Should()
            .Be(
                game.Map.Objects.Count(o =>
                    !new[] { (15, 5), (16, 6), (18, 6), (19, 4), (17, 3), (16, 2) }.Contains((o.X, o.Y))
                )
            );
    }

    // Runs the checks of script over the things the game view lists of game; the problems they report, one a line.
    static string Checks(Game game, string script)
    {
        var things = Thing.Listed(true, game, game.Map, new NameTable(MadeProgram.Made()));
        var state = new PlayState
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1f,
            Seed = "1",
            Size = 1,
            Ticks = game.TickCount,
            Things = things,
        };
        var run = new PlayRun(PlayScript.Parse(script, "play/t.play"), () => state, "unused", _ => null);
        for (var i = 0; i < 5; i++)
        {
            run.Advance(1.0 / 30);
        }

        return string.Join("\n", run.Problems);
    }

    [TestMethod]
    public void ASettlerInANamedStateMatchesItsJobNameAndItsStateName()
    {
        var game = World();
        for (var i = 0; i < 30; i++)
        {
            game.Tick();
        }

        var carrier = game.Settlers.First(s =>
            s.Job == new Carrier() && NameTable.StateName(s.Activity.Code) is not null
        );
        var carriers = game.Settlers.Count(s => s.Job == new Carrier());

        Checks(
                game,
                $"expect-count carrier = {carriers}\n"
                    + $"expect-at {carrier.X} {carrier.Y} carrier\n"
                    + $"expect-at {carrier.X} {carrier.Y} {NameTable.StateName(carrier.Activity.Code)}"
            )
            .Should()
            .Be("");
    }

    [TestMethod]
    public void TheChecksCountTheGameViewsKinds()
    {
        var game = World();

        Checks(game, "expect-count building = 2\nexpect-count flag = 4\nexpect-at 16 6 flag\nexpect-at 15 5 building")
            .Should()
            .Be("");
    }
}
