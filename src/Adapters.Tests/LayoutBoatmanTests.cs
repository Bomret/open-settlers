using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using static OpenSettlers.Adapters.Testing.LayoutGames;
using static OpenSettlers.Testing.LayoutText;

namespace OpenSettlers.Tests;

// A layout's boatman entry (docs/rules/layouts.md). The map is flat grass but for a strip of water under the three steps from the flag at
// 14,11 east to the one at 17,11: the castle stands at 10,10, and a land road joins its flag at 11,11 to the flag at 14,11.
[TestClass]
public sealed class LayoutBoatmanTests
{
    // The triangles beside the three steps: the upper ones of the row above and the lower ones of the row.
    const int Above = 10;

    const int Along = 11;

    const string Built = """
        "flags": [{"x": 14, "y": 11}, {"x": 17, "y": 11}],
        "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0]}, {"x": 14, "y": 11, "directions": [0, 0, 0]}],
        """;

    const string Boatman = """{"job": "boatman", "state": "waiting-on-road", "x": 14, "y": 11, "direction": 0}""";

    static string Water(int row, int steps = 3) =>
        Grid('g', (row, new string('g', 14) + new string('w', steps) + new string('g', 18 - steps)));

    static Layout Read(string castle, string extra, int steps = 3)
    {
        var read = Layout.Read(
            Text(
                terrain: Water(Above, steps),
                lower: Water(Along),
                extra: $"\n\"castle\": {{\"x\": 10, \"y\": 10{castle}}},\n{extra}"
            ),
            "test.jsonc"
        );
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));

        return read.Layout!;
    }

    static Game Applied(string castle, string extra)
    {
        var layout = Read(castle, extra);
        var game = NewGame(layout);
        layout.Apply(game).Should().BeNull();

        return game;
    }

    static string? Refused(string castle, string extra, int steps = 3)
    {
        var layout = Read(castle, extra, steps);

        return layout.Apply(NewGame(layout));
    }

    static int Waiting(Game game, Job job) =>
        game.Settlers.Count(settler => settler.Job == job && settler.Activity is WaitsInCastle);

    [TestMethod]
    public void ALayoutStandsTheCastlesWaitingBoatmanOnItsWaterRoadAndTakesNoBoat()
    {
        const string Castle = """, "stock": {"boat": 1}, "settlers": {"boatman": 1, "jobless": 2}""";

        var game = Applied(Castle, Built + $"\"settlers\": [{Boatman}]");

        game.Settlers.Single(settler => settler.Job == new Boatman()).Activity.Should().BeOfType<WaitsAtFlag>();
        game.Flags[1].Side(0).Carriers.Should().Be(1);
        game.Flags[2].Side(3).Carriers.Should().Be(1);
        Waiting(game, new Jobless()).Should().Be(2);
        game.CastleStock.Count(Good.Boat).Should().Be(1);
    }

    [TestMethod]
    public void ALayoutMakesABoatmanOfASettlerWithoutAJobAndABoat()
    {
        const string Castle = """, "stock": {"boat": 1}, "settlers": {"jobless": 2}""";

        var game = Applied(Castle, Built + $"\"settlers\": [{Boatman}]");

        game.Settlers.Single(settler => settler.Job == new Boatman()).Activity.Should().BeOfType<WaitsAtFlag>();
        Waiting(game, new Jobless()).Should().Be(1);
        game.CastleStock.Count(Good.Boat).Should().Be(0);
    }

    [TestMethod]
    [DataRow(""", "stock": {}, "settlers": {"jobless": 2}""", DisplayName = "no boat")]
    [DataRow(""", "stock": {"boat": 1}, "settlers": {}""", DisplayName = "no settler without a job")]
    public void ABoatmanTheCastleCannotGiveFailsTheLoad(string castle) =>
        Refused(castle, Built + $"\"settlers\": [{Boatman}]")
            .Should()
            .Be("test.jsonc: settlers[0]: no storage holds a boatman, or a settler without a job and a boat");

    [TestMethod]
    public void ABoatmanOnALandRoadFailsTheLoad()
    {
        var onLand = Boatman.Replace("\"x\": 14", "\"x\": 11");

        Refused("", Built + $"\"settlers\": [{onLand}]")
            .Should()
            .Be("test.jsonc: settlers[0]: no water road leaves a flag there in that direction");
    }

    [TestMethod]
    public void ACarrierOnAWaterRoadFailsTheLoad()
    {
        var carrier = Boatman.Replace("\"boatman\"", "\"carrier\"");

        Refused("", Built + $"\"settlers\": [{carrier}]")
            .Should()
            .Be("test.jsonc: settlers[0]: no land road leaves a flag there in that direction");
    }

    [TestMethod]
    public void ASecondBoatmanForTheSameRoadFailsTheLoad()
    {
        const string Castle = """, "stock": {"boat": 2}""";

        Refused(Castle, Built + $"\"settlers\": [{Boatman}, {Boatman}]")
            .Should()
            .Be("test.jsonc: settlers[1]: the road has its boatman already");
    }

    [TestMethod]
    public void AWaitingBoatmanCarriesForNoLandRoad()
    {
        const string Castle = """, "settlers": {"boatman": 1}""";
        const string Carrier = """{"job": "carrier", "state": "waiting-on-road", "x": 11, "y": 11, "direction": 0}""";

        Refused(Castle, Built + $"\"settlers\": [{Carrier}]")
            .Should()
            .Be("test.jsonc: settlers[0]: no storage holds a carrier or a settler without a job");
    }

    [TestMethod]
    [DataRow("boatman", false)]
    [DataRow("carrier", true)]
    public void AStorehouseTakesAWaitingCarrierForItsKeeperAndNoBoatman(string job, bool taken)
    {
        // Two of the job, so that the land road to the storehouse leaves one for the keeper.
        var castle = $$""", "settlers": {"{{job}}": 2}""";
        const string Road = """
            "flags": [{"x": 11, "y": 16}],
            "roads": [{"x": 11, "y": 11, "directions": [2, 2, 2, 2, 2]}]
            """;

        var game = Applied(castle, Road);
        // A layout's storehouse stands with its keeper, so this one is placed finished and asks for its own.
        Huts.Place(game, 10, 15, BuildingType.Storehouse).Should().BeTrue();
        for (var tick = 0; tick < 6000; tick++)
        {
            game.Tick();
        }

        var storehouse = game.Buildings.Single(building => building.Type == BuildingType.Storehouse);
        (storehouse.WorkerOnTheWay || storehouse.WorkerInside).Should().Be(taken);
        Waiting(game, new Boatman()).Should().Be(taken ? 0 : 2);
    }

    [TestMethod]
    public void ARoadPartLandAndPartWaterFailsTheLoadNamingTheRoad() =>
        Refused("", Built, steps: 2).Should().StartWith("test.jsonc: roads[1]: ");

    [TestMethod]
    public void AFlagWithWaterAllAroundFailsTheLoadNamingTheFlag()
    {
        // The six triangles around the node 14,11 lie in the columns 13 and 14 of its row and of the row above.
        var pond = new string('g', 13) + "ww" + new string('g', 17);
        var water = Grid('g', (Above, pond), (Along, pond));
        var layout = Layout.Read(
            Text(
                terrain: water,
                lower: water,
                extra: "\n\"castle\": {\"x\": 10, \"y\": 10},\n\"flags\": [{\"x\": 14, \"y\": 11}]"
            ),
            "test.jsonc"
        );

        layout
            .Layout!.Apply(NewGame(layout.Layout!))
            .Should()
            .StartWith("test.jsonc: flags[0]: the original's flag button does not allow a flag on the node");
    }

    [TestMethod]
    public void TheSameLayoutAndTicksGiveTheSameDigest()
    {
        const string Castle = """, "stock": {"boat": 1}""";
        var extra =
            Built
            + $"\"settlers\": [{Boatman}], \"goods\": [{{\"x\": 17, \"y\": 11, \"place\": 0, \"good\": \"log\"}}]";

        var first = Applied(Castle, extra);
        var second = Applied(Castle, extra);
        var stocked = first.CastleStock.Logs;
        for (var tick = 0; tick < 6000; tick++)
        {
            first.Tick();
            second.Tick();
        }

        second.Digest().Should().Be(first.Digest());
        first.CastleStock.Logs.Should().Be(stocked + 1, because: "the boatman carries the log across the water");
    }
}
