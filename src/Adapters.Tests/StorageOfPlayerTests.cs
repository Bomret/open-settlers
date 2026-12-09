using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The storage of a player is found through the player, not through slot 0 (CONTEXT.md, Storage). A second party's building listed before the
// castle takes slot 0 of the building table and its flag slot 0 of the flag table, so the castle and its flag take later slots; player 0's
// economy runs as it does with the castle first. The map is flat grass: the castle stands at 10,10 with its flag at 11,11, a flag at 14,11
// is three steps east of it, and the second party's guard hut stands at 24,20.
[TestClass]
public sealed class StorageOfPlayerTests
{
    const string Enemy = """{"type": "guard-hut", "x": 24, "y": 20, "player": 1}""";

    const string Carrier = """{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11, "direction": 0}""";

    // The castle with a road, a carrier, and a log on the far flag, behind the second party's building or in front of it.
    static Game Applied(bool secondPartyFirst)
    {
        var enemy = $"\"buildings\": [{Enemy}],";
        var rest = $$"""
            "castle": {"x": 10, "y": 10},
            "flags": [{"x": 14, "y": 11}],
            "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}],
            "settlers": [{{Carrier}}],
            "goods": [{"x": 14, "y": 11, "place": 0, "good": "log"}]
            """;
        var text = secondPartyFirst
            ? enemy + rest
            : rest.Replace("\"castle\": {\"x\": 10, \"y\": 10},", "\"castle\": {\"x\": 10, \"y\": 10}," + enemy);
        var read = Layout.Read(LayoutText.Text(extra: "\n" + text), "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        // The building class 4 lets the removal click take a hut for a building.
        var game = GameFactory.Create(MadeProgram.MadeTables(buildingClass: 4), read.Layout!.BuildMap());
        read.Layout!.Apply(game).Should().BeNull();

        return game;
    }

    static void Run(Game game, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            game.Tick();
        }
    }

    static int CastleSlot(Game game) =>
        game.Buildings.ToList().FindIndex(building => building.Type == BuildingType.Castle);

    [TestMethod]
    public void TheCastleOfAGameWhoseSecondPartyCameFirstStandsInALaterSlotAndNamesItsOwnFlag()
    {
        var game = Applied(secondPartyFirst: true);

        var castle = CastleSlot(game);
        castle.Should().NotBe(0);
        var placed = game
            .History.EventsOf(game.History.BuildingId(castle))
            .Single(e => e.Type == EventType.PlaceCastle);
        placed.Other.Should().Be(game.History.FlagId(game.Buildings[castle].Flag).ToString());
        game.Buildings[castle].Flag.Should().NotBe(0);
    }

    [TestMethod]
    [DataRow(4)]
    [DataRow(-1)]
    [DataRow(17)]
    public void AnAccessorAskedForAPlayerOutsideZeroToThreeThrowsNamingThePlayer(int player)
    {
        var game = Applied(secondPartyFirst: true);

        foreach (
            var ask in new System.Action[]
            {
                () => game.StorageOf(player),
                () => game.LeavingCountOf(player),
                () => game.WaitingSlotOf(player, new Jobless()),
            }
        )
        {
            ask.Should()
                .Throw<System.ArgumentOutOfRangeException>()
                .Which.Message.Should()
                .Contain($"player {player} ");
        }
    }

    [TestMethod]
    public void TheAccessorsOfPlayerZeroAreTheViewTheGameKeeps()
    {
        var game = Applied(secondPartyFirst: true);

        game.StorageOf(0).Should().BeSameAs(game.CastleStock);
        game.StorageOf(0).BuildingSlot.Should().Be(CastleSlot(game));
        game.StorageOf(0).FlagSlot.Should().Be(game.Buildings[CastleSlot(game)].Flag);
        game.StorageOf(1).Castle.Should().BeNull(because: "the second party has no castle");
        game.WaitingSlotOf(0, new Carrier()).Should().Be(game.CastleWaitingSlot(new Carrier()));
        game.LeavingCountOf(0).Should().Be(game.CastleLeavingCount);
    }

    [TestMethod]
    public void AFlagReadsThePlayerThatPlacedItAndASecondPartysBuildingsFlagReadsThatParty()
    {
        var game = Applied(secondPartyFirst: true);

        game.Flags[game.Buildings[CastleSlot(game)].Flag].Player.Should().Be(0);
        game.Flags[game.Buildings.Single(building => building.Player == 1).Flag].Player.Should().Be(1);
        game.Flags.Where(flag => !flag.IsFree).Count(flag => flag.Player == 0).Should().Be(game.Flags.Count - 1);
    }

    [TestMethod]
    public void AGoodTheCarrierBringsReachesTheCastleOfAGameWhoseSecondPartyCameFirst()
    {
        var game = Applied(secondPartyFirst: true);
        var before = game.CastleStock.Logs;

        Run(game, 20000);

        game.CastleStock.Logs.Should().Be(before + 1);
    }

    [TestMethod]
    public void AWorkerLeavesTheCastleOfAGameWhoseSecondPartyCameFirstForAHutOnItsRoad()
    {
        var game = Applied(secondPartyFirst: true);
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 13, 10).Should().BeTrue();
        var hut = game.Buildings.Last();

        Run(game, 4000);

        (hut.WorkerOnTheWay || hut.WorkerInside).Should().BeTrue();
        game.Settlers.Count(settler => settler.Job == new Woodcutter() && settler.Activity is not WaitsInCastle)
            .Should()
            .Be(1);
    }

    [TestMethod]
    public void ASettlerWhoseHutIsTakenDownWalksHomeIntoTheCastleAndTheHistoryNamesTheCastle()
    {
        var game = Applied(secondPartyFirst: true);
        game.PlaceFinishedBuilding(BuildingType.Woodcutter, 13, 10).Should().BeTrue();
        Run(game, 4000);
        var hut = game.Buildings.Last();
        var worker = hut.Worker;
        game.Settlers[worker].Job.Should().Be(new Woodcutter());

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.RemoveBuilding,
                X = hut.X,
                Y = hut.Y,
            }
        );
        Run(game, 6000);

        game.Settlers[worker].Activity.Should().BeOfType<WaitsInCastle>();
        game.CastleWaitingSlot(new Woodcutter()).Should().Be(worker);
        game.History.EventsOf(game.History.SettlerId(worker))
            .Where(e => e.Type == EventType.EnteredStorage)
            .Select(e => e.Other)
            .Should()
            .Equal(game.History.BuildingId(CastleSlot(game)).ToString());
    }
}
