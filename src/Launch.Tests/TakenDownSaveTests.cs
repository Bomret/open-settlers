using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain.Military;

namespace OpenSettlers.Tests;

// The game keeps the slot of a flag, a building, or a storage after the thing went, and a table gets shorter where its last thing goes. So the slot a state
// holds can lie past the end of its table. Each test takes the last thing of a table away after another thing took note of its slot, and then saves, loads,
// and plays on.
[TestClass]
public sealed class TakenDownSaveTests
{
    const int TicksAfterTheLoad = 1500;

    static readonly RuleTables Tables = ComputerOpponentLayoutTests.Basic();

    [TestMethod]
    public void ABurningBuildingWhoseFlagIsGone()
    {
        var game = Started(Castle);
        Order(game, CommandKind.PlaceBuilding, 11, 10, BuildingType.Woodcutter);
        Order(game, CommandKind.RemoveBuilding, 11, 10);

        var burning = game.Buildings[^1];
        burning.IsDemolishing.Should().BeTrue();
        burning.Flag.Should().Be(game.Flags.Count);
        GoesOnFromASave(game);
    }

    [TestMethod]
    public void APlaceWhoseLastGoodWentToAFlagThatIsGone()
    {
        var game = WithGoodsSentToASiteThatIsGone();

        game.Flags.Should()
            .Contain(flag => flag.Places.Any(place => place.IsEmpty && place.Destination == game.Flags.Count));
        GoesOnFromASave(game);
    }

    [TestMethod]
    public void AnOutstandingSlotWhoseLastGoodWentToAFlagThatIsGone()
    {
        var game = WithGoodsSentToASiteThatIsGone();

        var storage = game.Storages.Of(0);
        storage.FirstOutstanding.IsFree.Should().BeTrue();
        storage.FirstOutstanding.Destination.Should().Be(game.Flags.Count);
        GoesOnFromASave(game);
    }

    // The castle falls, and then its building burns to its end.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFallenCastleWhoseStorageFlagAndBuildingWereTheLastOnes(bool burned)
    {
        var game = Started(
            """
              "castle": [{"x": 6, "y": 10}, {"x": 24, "y": 10, "player": 1}]
            """
        );
        Play(game, 100);
        game.TakeCastleDown(1).Should().BeTrue();
        while (burned && game.Buildings.Count > 1)
        {
            game.Tick();
        }

        var freed = game.Players.FreedCastleItem[1]!;
        freed.Slot.Should().Be(game.Storages.Count);
        freed.FlagSlot.Should().Be(game.Flags.Count);
        freed.BuildingSlot.Should().Be(burned ? game.Buildings.Count : game.Buildings.Count - 1);
        GoesOnFromASave(game);
    }

    // The carrier stands on the flag of the building he hands his good over to, and the building and the flag go.
    [TestMethod]
    public void AGoodThatIsHandedOverAtAFlagThatIsGone()
    {
        var game = Started(
            """
              "castle": {"x": 6, "y": 10, "stock": {"plank": 10, "stone": 10}, "settlers": {"carrier": 6}},
              "flags": [{"x": 11, "y": 14}]
            """
        );
        Order(game, CommandKind.PlaceBuilding, 10, 10, BuildingType.Woodcutter);
        Order(game, CommandKind.BuildRoad, 7, 11, directions: [0, 0, 0, 0]);
        Order(game, CommandKind.BuildRoad, 11, 11, directions: [2, 2, 2]);
        PlayUntil(game, () => game.Settlers.Any(settler => settler.Activity is HandsOver { Load: not null }));
        Order(game, CommandKind.RemoveBuilding, 10, 10);
        Order(game, CommandKind.RemoveFlag, 11, 11);

        game.Settlers.Should()
            .Contain(settler =>
                settler.Activity is HandsOver
                && ((HandsOver)settler.Activity).Load!.Value.Destination == game.Flags.Count
            );
        GoesOnFromASave(game);
    }

    // The scan of the main pass stops behind the last building, and the building burns to its end later in that pass.
    [TestMethod]
    public void AScanThatStoppedBehindABuildingThatIsGone()
    {
        var game = Started(Castle);
        Order(game, CommandKind.PlaceBuilding, 11, 10, BuildingType.Woodcutter);
        Order(game, CommandKind.RemoveBuilding, 11, 10);
        PlayUntil(game, () => game.Buildings.Count == 1);

        game.PassScanCursor.Should().Be(2);
        GoesOnFromASave(game);
    }

    // The same for the scan of the flags: the castle falls in the settlers' turns, after the scan.
    [TestMethod]
    public void AScanThatStoppedBehindAFlagThatIsGone()
    {
        var game = Started(
            """
              "castle": [{"x": 6, "y": 10}, {"x": 24, "y": 10, "player": 1}]
            """
        );
        Play(game, 100);
        game.TakeCastleDown(1).Should().BeTrue();

        game.CarrierFlagCursor.Should().BeGreaterThan(game.Flags.Count);
        GoesOnFromASave(game);
    }

    // Until its first blow a knight holds what the byte of the blow held before, which is no value of a blow.
    [TestMethod]
    public void AFightBeforeItsFirstBlow()
    {
        var game = ComputerOpponentLayoutTests.Started(
            Tables,
            Layout.ReadFile(Path.Combine(LayoutFiles.Folder(), "computer-opponent.jsonc"))
        );
        PlayUntil(game, () => game.Settlers.Any(settler => settler.Activity is Fights));
        var knight = game.Settlers.First(settler => settler.Activity is Fights);
        knight.Activity = (Fights)knight.Activity with { Blow = 5 };

        GoesOnFromASave(game);
    }

    // A carrier works the road of one step from the castle's flag to the flag at 8,12, and that flag goes. Every save while he changes to the joined road
    // is taken and loads.
    [TestMethod]
    public void AFlagAtTheEndOfARoadOfOneStepThatIsGone()
    {
        var game = Started(Castle);
        Order(game, CommandKind.PlaceFlag, 8, 12);
        Order(game, CommandKind.PlaceFlag, 10, 12);
        Order(game, CommandKind.BuildRoad, 7, 11, directions: [1]);
        Order(game, CommandKind.BuildRoad, 8, 12, directions: [0, 0]);
        var between = game.Flags.Single(flag => flag is { X: 8, Y: 12 });
        PlayUntil(game, () => between.Side(0).Carriers == 1 && between.Side(4).Carriers == 1);
        Play(game, 300);
        Order(game, CommandKind.RemoveFlag, 8, 12);

        for (var tick = 0; tick < 40; tick++)
        {
            _ = RestoredGameTests.Loaded(game.State(), Tables, () => Tables);
            game.Tick();
        }

        GoesOnFromASave(game);
    }

    // The computer player captures the hut of player 0 while a carrier works the road of one step at its flag, and the capture takes the road down.
    [TestMethod]
    public void ACapturedHutWhoseFlagHadARoadOfOneStep()
    {
        var game = ComputerOpponentLayoutTests.Started(
            Tables,
            Layout.ReadFile(Path.Combine(LayoutFiles.Folder(), "computer-opponent.jsonc"))
        );
        // A road lets the hut ask the castle for knights, so it is built once the attack is on its way.
        PlayUntil(game, () => game.History.Events.All.Any(entry => entry.Type == EventType.AttackLaunched));
        Order(game, CommandKind.PlaceFlag, 14, 15);
        Order(game, CommandKind.BuildRoad, 13, 15, directions: [0]);
        Order(game, CommandKind.BuildRoad, 11, 11, directions: [0, 1, 1, 2, 2]);
        var hut = game.Buildings.Single(building => building is { Player: 0, X: 12, Y: 14 });
        PlayUntil(game, () => game.Flags[hut.Flag].Side(0).Carriers == 1);
        PlayUntil(game, () => hut.Player == 1);

        game.Network.RoadAt(hut.Flag, 0).Should().BeNull();
        GoesOnFromASave(game);
    }

    const string Castle = """
          "castle": {"x": 6, "y": 10, "stock": {"plank": 10, "stone": 10}}
        """;

    // The castle sends goods over the flag between to a site whose flag is the last one, and the site, its road, and its flag go.
    static Game WithGoodsSentToASiteThatIsGone()
    {
        var game = Started(
            Castle
                + """
                ,
                  "flags": [{"x": 9, "y": 11}],
                  "roads": [{"x": 7, "y": 11, "directions": [0, 0]}]
                """
        );
        // A mill needs planks and a stone, so the castle hands out two goods at once.
        Order(game, CommandKind.PlaceBuilding, 11, 10, BuildingType.Mill);
        Order(game, CommandKind.BuildRoad, 9, 11, directions: [0, 0, 0]);
        PlayUntil(
            game,
            () =>
                game.Storages.Of(0).FirstOutstanding is { IsFree: true, Destination: 2 }
                && game.Flags[1].Places.Any(place => place is { IsEmpty: true, Destination: 2 })
        );
        Order(game, CommandKind.RemoveRoad, 11, 11);
        Order(game, CommandKind.RemoveBuilding, 11, 10);

        game.Flags.Should().HaveCount(2);

        return game;
    }

    static Game Started(string extra) =>
        ComputerOpponentLayoutTests.Started(Tables, Layout.Read(LayoutText.Text(extra: extra), "taken-down"));

    // The command of player 0 and the tick that applies it.
    static void Order(Game game, int kind, int x, int y, BuildingType? building = null, int[]? directions = null)
    {
        var applied = game.AppliedCommands.Count;
        game.Enqueue(
            new Command
            {
                Player = 0,
                Kind = kind,
                Tick = game.TickCount,
                X = x,
                Y = y,
                Building = building,
                Directions = directions,
            }
        );
        game.Tick();
        game.AppliedCommands.Count.Should().Be(applied + 1, because: $"the command {kind} at {x},{y} is allowed");
    }

    static void Play(Game game, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            game.Tick();
        }
    }

    static void PlayUntil(Game game, Func<bool> there)
    {
        while (!there() && game.TickCount < 20000)
        {
            game.Tick();
        }

        there().Should().BeTrue(because: "it happens before the tick 20000");
    }

    static void GoesOnFromASave(Game game)
    {
        var loaded = RestoredGameTests.Loaded(game.State(), Tables, () => Tables);
        for (var tick = 0; tick < TicksAfterTheLoad; tick++)
        {
            loaded.Digest().Should().Be(game.Digest(), because: $"both games are at the tick {game.TickCount}");
            game.Tick();
            loaded.Tick();
        }

        GameStates.Difference(game.State(), loaded.State()).Should().BeNull();
    }
}
