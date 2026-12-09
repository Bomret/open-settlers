using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;
using OpenSettlers.Testing;

namespace OpenSettlers.Tests;

// The players of a layout (docs/rules/layouts.md, "Players"): the castle, flag, road, and building entries take a "player", the castle
// entry also a list of castles, and the game's setup is read from the whole file. The map is flat grass.
[TestClass]
public sealed class LayoutPlayersTests
{
    static LayoutResult Read(string extra) => Layout.Read(LayoutText.Text(extra: "\n" + extra), "test.jsonc");

    static (int Player, bool SecondParty)[] Players(string extra) =>
        [.. Read(extra).Layout!.Setup.Players.Select(setup => (setup.Player, setup.SecondParty))];

    const string TwoCastles = """ "castle": [{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": 1}] """;

    [TestMethod]
    public void ACastleListNamesOneCastlePerPlayerAndEachPlayerIsInTheGame()
    {
        Players(TwoCastles).Should().Equal((0, false), (1, false));
    }

    [TestMethod]
    [DataRow(
        """[{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": 0}]""",
        "castle[1]: ",
        "player 0 has a castle already"
    )]
    [DataRow(
        """[{"x": 10, "y": 10, "player": 1}, {"x": 10, "y": 26, "player": 1}]""",
        "castle[1]: ",
        "player 1 has a castle already"
    )]
    [DataRow(
        """[{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": 5}]""",
        "castle[1]: ",
        "player 5 is no player of the game"
    )]
    [DataRow(
        """[{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": -1}]""",
        "castle[1]: ",
        "player -1 is no player of the game"
    )]
    [DataRow("""{"x": 10, "y": 10, "player": 4}""", "castle: ", "player 4 is no player of the game")]
    public void ARepeatedPlayerOrOneOutsideZeroToThreeInACastleIsRefusedWithTheEntryNamed(
        string castle,
        string entry,
        string reason
    )
    {
        var read = Read($$""" "castle": {{castle}} """);

        read.Layout.Should().BeNull();
        string.Join("; ", read.Problems).Should().StartWith("test.jsonc: " + entry).And.Contain(reason);
    }

    [TestMethod]
    [DataRow("""{"flags": [{"x": 14, "y": 11, "player": 4}]}""", "flags[0]: ")]
    [DataRow("""{"roads": [{"x": 11, "y": 11, "directions": [0], "player": 4}]}""", "roads[0]: ")]
    [DataRow("""{"buildings": [{"type": "sawmill", "x": 14, "y": 11, "player": 4}]}""", "buildings[0]: ")]
    public void APlayerOutsideZeroToThreeOnAFlagRoadOrBuildingIsRefusedWithTheEntryNamed(string entries, string entry)
    {
        var read = Read(entries.Trim('{', '}'));

        read.Layout.Should().BeNull();
        string.Join("; ", read.Problems)
            .Should()
            .StartWith("test.jsonc: " + entry)
            .And.Contain("player 4 is no player");
    }

    [TestMethod]
    public void APlayerWithBuildingEntriesAndNoCastleEntryIsASecondPartyWhereverItsBuildingsStandInTheFile()
    {
        Players(
                """
                "buildings": [{"type": "guard-hut", "x": 24, "y": 20, "player": 1}],
                "castle": {"x": 10, "y": 10}
                """
            )
            .Should()
            .Equal((0, false), (1, true));
    }

    [TestMethod]
    public void APlayerWithACastleEntryAfterItsBuildingsIsNoSecondParty()
    {
        Players(
                """
                "buildings": [{"type": "woodcutter-hut", "x": 13, "y": 26, "player": 1}],
                "castle": [{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": 1}]
                """
            )
            .Should()
            .Equal((0, false), (1, false));
    }

    [TestMethod]
    public void ABuildingOfPlayer1BeforeItsCastleEntryIsRefusedAsAFinishedBuildingBeforeItsCastleStands()
    {
        var layout = Read(
            """
            "buildings": [{"type": "woodcutter-hut", "x": 13, "y": 26, "player": 1}],
            "castle": [{"x": 10, "y": 10}, {"x": 10, "y": 26, "player": 1}]
            """
        ).Layout!;
        var game = GameFactory.Create(MadeProgram.MadeTables(buildingClass: 4), layout.BuildMap(), setup: layout.Setup);

        var problem = layout.Apply(game);

        problem.Should().Contain("the castle must stand").And.NotContain("second party");
    }

    [TestMethod]
    public void APlayerNamedOnlyByAFlagIsInTheGameWithAnEconomy()
    {
        Players(""" "castle": {"x": 10, "y": 10}, "flags": [{"x": 14, "y": 27, "player": 2}] """)
            .Should()
            .Equal((0, false), (2, false));
    }
}
