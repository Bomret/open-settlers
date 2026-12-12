using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The computer key of a layout's castle entry (docs/rules/layouts.md, "Players"): player 1, 2, or 3 becomes a computer player with the character and
// intelligence it names. The map is flat grass; player 0's castle stands at 10,10 and player 1's at 10,26, as in layouts/two-players.jsonc.
[TestClass]
public sealed class LayoutComputerPlayerTests
{
    const string Zero = "{\"x\": 10, \"y\": 10}";

    static string Castles(string computer, int player = 1) =>
        "[" + Zero + ", {\"x\": 10, \"y\": 26, \"player\": " + player + ", \"computer\": " + computer + "}]";

    static Layout Read(string castle, string more = "")
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n\"castle\": " + castle + more), "t.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));

        return read.Layout!;
    }

    static string[] Problems(string castle) =>
        [.. Layout.Read(LayoutText.Text(extra: "\n\"castle\": " + castle), "t.jsonc").Problems];

    static Game GameOf(Layout layout) =>
        GameFactory.Create(MadeProgram.MadeTables(), layout.BuildMap(), setup: layout.Setup);

    [TestMethod]
    public void ACastleEntryOfPlayer1WithAComputerKeyStartsAGameWhereItIsAComputerPlayerWithThatCharacterAndIntelligence()
    {
        var layout = Read(Castles("{\"character\": 5, \"intelligence\": 20}"));
        var game = GameOf(layout);

        layout.Apply(game).Should().BeNull();

        game.Players.IsComputer(1).Should().BeTrue();
        game.Players.ComputerOf(1)!.Value.Character.Value.Should().Be(5);
        game.Players.ComputerOf(1)!.Value.Intelligence.Value.Should().Be(20);
        game.Players.IsComputer(0).Should().BeFalse();
        game.Players.PhaseCount.Should().Be(49);
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(11, 40)]
    public void TheCharacterAndTheIntelligenceMayBeAtTheEdgesOfTheirRanges(int character, int intelligence)
    {
        var layout = Read(Castles("{\"character\": " + character + ", \"intelligence\": " + intelligence + "}"));

        layout.Setup.Players.Single(entry => entry.Player == 1).Computer.Should().NotBeNull();
    }

    [TestMethod]
    public void ALayoutWithNoComputerKeyHasNoComputerPlayerAndKeeps33Phases()
    {
        var layout = Read("[" + Zero + ", {\"x\": 10, \"y\": 26, \"player\": 1}]");
        var game = GameOf(layout);

        layout.Apply(game).Should().BeNull();

        game.Players.HasComputer.Should().BeFalse();
        game.Players.PhaseCount.Should().Be(33);
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(3)]
    public void PlayersTwoAndThreeMayBeComputerPlayersToo(int player)
    {
        var layout = Read(
            "["
                + Zero
                + ", {\"x\": 10, \"y\": 26, \"player\": "
                + player
                + ", \"computer\": {\"character\": 3, \"intelligence\": 7}}]"
        );

        layout.Setup.Players.Single(entry => entry.Player == player).Computer.Should().NotBeNull();
    }

    [TestMethod]
    public void AComputerPlayerAndASecondPartyShareAGame()
    {
        var layout = Read(
            Castles("{\"character\": 2, \"intelligence\": 10}"),
            ", \"buildings\": [{\"type\": \"guard-hut\", \"x\": 24, \"y\": 12, \"player\": 2}]"
        );
        var game = GameOf(layout);

        layout.Apply(game).Should().BeNull();

        game.Players.IsComputer(1).Should().BeTrue();
        game.Players.IsSecondParty(2).Should().BeTrue();
        game.Players.PhaseCount.Should().Be(49);
    }

    [TestMethod]
    [DataRow(
        "{\"character\": 0, \"intelligence\": 20}",
        "castle[1]: computer: character must be a whole number from 1 to 11"
    )]
    [DataRow(
        "{\"character\": 12, \"intelligence\": 20}",
        "castle[1]: computer: character must be a whole number from 1 to 11"
    )]
    [DataRow(
        "{\"character\": 1.5, \"intelligence\": 20}",
        "castle[1]: computer: character must be a whole number from 1 to 11"
    )]
    [DataRow(
        "{\"character\": \"3\", \"intelligence\": 20}",
        "castle[1]: computer: character must be a whole number from 1 to 11"
    )]
    [DataRow("{\"intelligence\": 20}", "castle[1]: computer: character must be a whole number from 1 to 11")]
    [DataRow(
        "{\"character\": 3, \"intelligence\": -1}",
        "castle[1]: computer: intelligence must be a whole number from 0 to 40"
    )]
    [DataRow(
        "{\"character\": 3, \"intelligence\": 41}",
        "castle[1]: computer: intelligence must be a whole number from 0 to 40"
    )]
    [DataRow(
        "{\"character\": 3, \"intelligence\": 2.5}",
        "castle[1]: computer: intelligence must be a whole number from 0 to 40"
    )]
    [DataRow("{\"character\": 3}", "castle[1]: computer: intelligence must be a whole number from 0 to 40")]
    [DataRow(
        "{\"character\": 3, \"intelligence\": 20, \"speed\": 1}",
        "castle[1]: computer: unknown key speed, a computer is {\"character\", \"intelligence\"}"
    )]
    [DataRow("3", "castle[1]: computer must be {\"character\", \"intelligence\"}")]
    [DataRow("[3, 20]", "castle[1]: computer must be {\"character\", \"intelligence\"}")]
    public void ABadComputerKeyIsOneProblemThatNamesTheEntry(string computer, string problem)
    {
        Problems(Castles(computer)).Should().Equal(["t.jsonc: " + problem]);
    }

    [TestMethod]
    public void AComputerKeyOnPlayer0sCastleIsRefusedWhetherTheCastleIsASingleObjectOrAListEntry()
    {
        const string Key = "\"computer\": {\"character\": 3, \"intelligence\": 20}";

        Problems("{\"x\": 10, \"y\": 10, " + Key + "}")
            .Should()
            .Equal([
                "t.jsonc: castle: computer: player 0 is played by a person, only the players 1 to 3 are computer players",
            ]);
        Problems("[{\"x\": 10, \"y\": 10, " + Key + "}]")
            .Should()
            .Equal([
                "t.jsonc: castle[0]: computer: player 0 is played by a person, only the players 1 to 3 are computer players",
            ]);
    }

    [TestMethod]
    [DataRow(
        "flags",
        "{\"x\": 1, \"y\": 1, \"player\": 1, \"computer\": {}}",
        "flags[0]: unknown key computer, an entry is {\"x\", \"y\"}"
    )]
    [DataRow(
        "roads",
        "{\"x\": 1, \"y\": 1, \"directions\": [0], \"computer\": {}}",
        "roads[0]: unknown key computer, an entry is {\"x\", \"y\", \"directions\"}"
    )]
    public void AComputerKeyOnAnEntryThatIsNoCastleIsAnUnknownKey(string key, string entry, string problem)
    {
        Layout
            .Read(
                LayoutText.Text(
                    extra: $"\n\"castle\": {Castles("{\"character\": 3, \"intelligence\": 20}")}, \"{key}\": [{entry}]"
                ),
                "t.jsonc"
            )
            .Problems.ToArray()
            .Should()
            .Equal(["t.jsonc: " + problem]);
    }
}
