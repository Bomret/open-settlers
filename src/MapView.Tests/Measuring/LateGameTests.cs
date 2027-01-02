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
        var game = LaidGame.Laid(
            """
            "castle": {"x": 10, "y": 10},
            "flags": [{"x": 14, "y": 11}]
            """
        );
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

        before.Flags.Should().Be(2, because: "the castle's flag and the laid one stand");
        GameCounts.Of(game).Flags.Should().Be(1, because: "the laid flag is gone");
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
