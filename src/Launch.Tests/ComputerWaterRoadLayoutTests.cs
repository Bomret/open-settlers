using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// layouts/computer-water-road.jsonc: the computer player lays a water road over the lake beside its castle while it holds a boat, and its boatman
// carries the goods of the far flag over it (play/computer-water-road.play checks the same in the game view). The roads-and-flags task also
// joins the far flag over water, so the water road of the flag goal is tested on the layout without that flag.
[TestClass]
public sealed class ComputerWaterRoadLayoutTests
{
    // The first water road stands at tick 698 and its boatman carries a log at 981 on the basic set and at 1141 on the History Edition.
    const int Bound = 2000;

    // The boats of the layout's castle of player 1.
    const string Boats = "\"boat\": 4";

    // The layout's far flag and its logs: without them nothing but the computer player's own flags asks for a road over the lake.
    const string FarFlag = "\"flags\": [";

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

    static bool HasAWaterRoad(Game game)
    {
        for (var tick = 0; tick < Bound; tick++)
        {
            game.Tick();
            if (game.Network.Roads.Any(road => road.Water))
            {
                return true;
            }
        }

        return false;
    }

    static bool Carries(Game game) =>
        game.Settlers.Any(s => s.Player == 1 && s.Job == new Boatman() && s.Activity.Carries);

    static void AssertABoatmanCarriesOverAWaterRoad(RuleTables tables)
    {
        var game = Started(tables);
        var carried = false;
        for (var tick = 0; tick < Bound && !carried; tick++)
        {
            game.Tick();
            carried = Carries(game);
        }

        game.Network.Roads.Should().Contain(road => road.Water, because: "the computer player lays a water road");
        carried.Should().BeTrue(because: "its boatman carries a good over it");
    }

    [TestMethod]
    public void TheComputerPlayersBoatmanCarriesAGoodOverItsWaterRoadOnTheBasicSet() =>
        AssertABoatmanCarriesOverAWaterRoad(ComputerOpponentLayoutTests.Basic());

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheComputerPlayersBoatmanCarriesAGoodOverItsWaterRoadOnTheHistoryEdition() =>
        AssertABoatmanCarriesOverAWaterRoad(ComputerOpponentLayoutTests.HistoryEdition());

    [TestMethod]
    public void TheComputerPlayerLaysAWaterRoadFromItsFlagToANewFlagAcrossTheLake() =>
        HasAWaterRoad(Started(ComputerOpponentLayoutTests.Basic(), farFlag: false)).Should().BeTrue();

    [TestMethod]
    public void WithNoBoatAndNoBoatmanTheComputerPlayerLaysNoWaterRoad() =>
        HasAWaterRoad(Started(ComputerOpponentLayoutTests.Basic(), "\"boat\": 0", farFlag: false)).Should().BeFalse();
}
