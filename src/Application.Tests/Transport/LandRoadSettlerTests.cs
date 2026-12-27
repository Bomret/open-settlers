using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Transport;

// Settlers keep to land roads (docs/rules/settlers.md, "Water roads"). The made-up tables and a hand-drawn map with a lake: the castle
// stands at 15,5 with its flag at 16,6 (slot 0). A water road of four steps east joins it to the flag at 20,6 (slot 1), whose other road
// is the land way of ten steps over the flag at 18,9 (slot 2). The values of the original's routines are in the recordings of
// src/Adapters.Tests/Transport/land-road-walks.txt, settler-searches.txt, and computer-roads.txt.
[TestClass]
public sealed class LandRoadSettlerTests
{
    const int CastleFlag = 0;
    const int FarFlag = 1;
    const int WayFlag = 2;

    // The triangles beside the steps from 16,6 east to 20,6 are water: the lower of each node and the upper of its north node.
    // It is drawn after the castle stands, whose site needs land around it.
    static void Flood(Map map)
    {
        for (var x = 16; x < 23; x++)
        {
            map.At(x, 6).Lower = new Terrain { Code = map.At(x, 6).Lower.Code & 3 };
            map.At(x, 5).Upper = new Terrain { Code = map.At(x, 5).Upper.Code & 3 };
        }
    }

    // The castle, the two flags, the water road, and the land way where asked for.
    static Game World(bool land = true)
    {
        var game = GameBench.Create(ConstructionTables.Tables(stepTime: 100), GameBench.Flat());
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
        game.ApplyCommands();
        Flood(game.Map);
        GameBench.Apply(game, CommandKind.PlaceFlag, 20, 6).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 18, 9).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [0, 0, 0, 0]).Should().BeTrue();
        if (land)
        {
            LandWay(game);
        }

        game.Network.Roads[0].Water.Should().BeTrue(because: "the road over the lake is a water road");
        game.CastleStock.JoblessCount = 5;

        return game;
    }

    static void LandWay(Game game)
    {
        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 0, 0]).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 18, 9, [0, 0, 5, 5, 5]).Should().BeTrue();
    }

    [TestMethod]
    public void ASettlerWithAShorterWayOverAWaterRoadTakesTheLandRoad()
    {
        var game = World();

        game.Network.Route(game.Flags.Count, CastleFlag, FarFlag).Should().Be(2);
        game.Network.Route(game.Flags.Count, FarFlag, CastleFlag).Should().Be(2);
    }
}
