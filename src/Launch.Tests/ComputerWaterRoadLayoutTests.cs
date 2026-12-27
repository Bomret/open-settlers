using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// layouts/computer-water-road.jsonc: the computer player lays a water road over the lake beside its castle while it holds a boat, and its boatman
// carries the goods of the far flag over it (play/computer-water-road.play checks the same in the game view). The lake's middle nodes carry the lake
// mark, which the land search leaves out, so only the water road mode of the flag goal lays a road over the water.
[TestClass]
public sealed class ComputerWaterRoadLayoutTests
{
    // The boatman of the first water road carries a log at tick 982 on the basic set and at 1190 on the History Edition.
    const int Bound = 2000;

    // The boats of the layout's castle of player 1.
    const string Boats = "\"boat\": 4";

    // The layout's far flag and its logs: without them both flags of the water road are the computer player's own.
    const string FarFlag = "\"flags\": [";

    // The far flag with the logs, on the lake's north shore.
    static readonly (int X, int Y) FarShore = (16, 6);

    static Game Started(RuleTables tables, string boats = Boats, bool farFlag = true)
    {
        var path = Path.Combine(PythonTool.RepoRoot(), "layouts", "computer-water-road.jsonc");
        var text = File.ReadAllText(path).Replace(Boats, boats, System.StringComparison.Ordinal);
        if (!farFlag)
        {
            var cut = text.IndexOf(FarFlag, System.StringComparison.Ordinal);
            text = text[..cut].TrimEnd().TrimEnd(',') + "\n}\n";
        }

        return ComputerOpponentLayoutTests.Started(tables, Layout.Read(text, path));
    }

    static Road? FirstWaterRoad(Game game)
    {
        for (var tick = 0; tick < Bound; tick++)
        {
            game.Tick();
            if (game.Network.Roads.FirstOrDefault(road => road.Water) is { } water)
            {
                return water;
            }
        }

        return null;
    }

    static (int X, int Y) NodeOf(Game game, int slot) => (game.Flags[slot].X, game.Flags[slot].Y);

    // The nodes the road runs over, its two flags included.
    static List<(int X, int Y)> NodesOf(Game game, Road road)
    {
        var nodes = new List<(int X, int Y)> { NodeOf(game, road.FromSlot) };
        foreach (var direction in road.Directions)
        {
            var (dx, dy) = Direction.Steps[direction];
            nodes.Add((nodes[^1].X + dx, nodes[^1].Y + dy));
        }

        return nodes;
    }

    // The first water road joins the computer player's flag on the east shore, which its flag goal places, to the far flag, and the boatman
    // who carries does so on that road.
    static void AssertABoatmanCarriesOverItsWaterRoad(RuleTables tables)
    {
        var game = Started(tables);
        game.Map.At(20, 10).FlagMark.Should().BeFalse(because: "the flag goal places the near flag");

        var road = FirstWaterRoad(game);

        road.Should().NotBeNull(because: "the computer player lays a water road");
        NodeOf(game, road!.FromSlot).Should().Be((20, 10));
        NodeOf(game, road.ToSlot).Should().Be(FarShore);
        var nodes = NodesOf(game, road);
        var carried = false;
        for (var tick = 0; tick < Bound && !carried; tick++)
        {
            game.Tick();
            carried = game.Settlers.Any(s =>
                s.Player == 1 && s.Job == new Boatman() && s.Activity.Carries && nodes.Contains((s.X, s.Y))
            );
        }

        carried.Should().BeTrue(because: "its boatman carries a good over it");
    }

    [TestMethod]
    public void TheComputerPlayersBoatmanCarriesAGoodOverItsWaterRoadOnTheBasicSet() =>
        AssertABoatmanCarriesOverItsWaterRoad(ComputerOpponentLayoutTests.Basic());

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheComputerPlayersBoatmanCarriesAGoodOverItsWaterRoadOnTheHistoryEdition() =>
        AssertABoatmanCarriesOverItsWaterRoad(ComputerOpponentLayoutTests.HistoryEdition());

    [TestMethod]
    public void TheComputerPlayerLaysAWaterRoadFromItsFlagToANewFlagAcrossTheLake()
    {
        var game = Started(ComputerOpponentLayoutTests.Basic(), farFlag: false);
        game.Map.At(20, 9).FlagMark.Should().BeFalse();
        game.Map.At(FarShore.X, FarShore.Y).FlagMark.Should().BeFalse();

        var road = FirstWaterRoad(game);

        road.Should().NotBeNull(because: "the computer player lays a water road");
        NodeOf(game, road!.FromSlot).Should().Be((20, 9), because: "the flag goal's flag stands on the east shore");
        NodeOf(game, road.ToSlot).Should().Be(FarShore, because: "the road's new end flag stands on the north shore");
        game.Flags[road.FromSlot].Player.Should().Be(1);
        game.Flags[road.ToSlot].Player.Should().Be(1);
    }

    [TestMethod]
    public void WithNoBoatAndNoBoatmanTheComputerPlayerLaysNoWaterRoad() =>
        FirstWaterRoad(Started(ComputerOpponentLayoutTests.Basic(), "\"boat\": 0", farFlag: false)).Should().BeNull();
}
