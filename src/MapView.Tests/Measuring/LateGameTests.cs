using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView.Measuring;

namespace OpenSettlers.Tests.Measuring;

[TestClass]
public sealed class LateGameTests
{
    [TestMethod]
    [DataRow(5000, 500, 900, true)]
    [DataRow(4999, 500, 900, false)]
    [DataRow(5000, 499, 900, false)]
    [DataRow(5000, 500, 899, false)]
    public void AGameIsLateOnlyWithEnoughSettlersBuildingsAndFlagsTogether(
        int settlers,
        int buildings,
        int flags,
        bool late
    )
    {
        new GameCounts
        {
            Settlers = settlers,
            Buildings = buildings,
            Flags = flags,
        }
            .IsLate.Should()
            .Be(late);
    }

    [TestMethod]
    public void AThingThatWasTakenDownCountsNoMore()
    {
        var game = LaidGame.Laid();
        var before = GameCounts.Of(game);

        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.RemoveFlag,
                X = 14,
                Y = 11,
            }
        );
        game.Tick();

        before.Buildings.Should().Be(2, because: "the castle and the hut stand");
        GameCounts.Of(game).Flags.Should().Be(before.Flags - 1, because: "the flag of the hut is gone");
    }

    [TestMethod]
    public void ThePersonsCastleABuildingAndItsRoadStandWhereTheMeasurementPutsThem()
    {
        var game = LaidGame.Laid("");

        game.Enqueue(LateGame.CastleCommand(game)!.Value);
        game.Tick();
        game.Players.HasCastle(0).Should().BeTrue();

        game.Enqueue(LateGame.BuildingCommand(game)!.Value);
        game.Tick();
        game.Buildings.Count(building => building.Player == 0).Should().Be(2);

        var roads = game.Network.Roads.Count;
        game.Enqueue(LateGame.RoadCommand(game)!.Value);
        game.Tick();
        game.Network.Roads.Count.Should().Be(roads + 1, because: "the road joins the building to the castle");
    }
}
