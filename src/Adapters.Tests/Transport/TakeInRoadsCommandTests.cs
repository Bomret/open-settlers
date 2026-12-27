using Microsoft.VisualStudio.TestTools.UnitTesting;
using static OpenSettlers.Adapters.Testing.LayoutGames;
using static OpenSettlers.Testing.LayoutText;

namespace OpenSettlers.Tests.Transport;

// The refusals of the command TakeInRoads (INV-0020): the game decides, and a refused command changes nothing. Player 0's road runs east from its
// castle's flag at 11,11 to the flag at 15,11, and passes its flag at 13,12; player 1's castle stands too.
[TestClass]
public sealed class TakeInRoadsCommandTests
{
    static Game Started()
    {
        var layout = Layout
            .Read(
                Text(
                    extra: """
                    "castle": [{"x": 10, "y": 10}, {"x": 22, "y": 22, "player": 1}],
                    "flags": [{"x": 15, "y": 11}, {"x": 10, "y": 14}],
                    "roads": [{"x": 11, "y": 11, "directions": [0, 0, 0, 0]}],
                    """
                ),
                "test.jsonc"
            )
            .Layout!;
        var game = NewGame(layout);
        layout.Apply(game).Should().BeNull();
        Apply(game, 0, CommandKind.PlaceFlag, 13, 12).Should().BeTrue();

        return game;
    }

    static bool Apply(Game game, int player, int kind, int x, int y)
    {
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = player,
                Kind = kind,
                X = x,
                Y = y,
            }
        );
        game.ApplyCommands();

        return game.Revision > revision;
    }

    [TestMethod]
    [DataRow(0, 14, 12, DisplayName = "a node with no flag beside the road")]
    [DataRow(1, 13, 12, DisplayName = "another player's flag")]
    [DataRow(0, 10, 14, DisplayName = "a flag no road passes")]
    public void ATakeInTheRulesRefuseChangesNothing(int player, int x, int y)
    {
        var game = Started();
        var digest = game.Digest();

        Apply(game, player, CommandKind.TakeInRoads, x, y).Should().BeFalse();

        game.Digest().Should().Be(digest);
    }

    [TestMethod]
    public void TheFlagTheRoadPassesTakesItInForItsOwner()
    {
        var game = Started();
        var digest = game.Digest();

        Apply(game, 0, CommandKind.TakeInRoads, 13, 12).Should().BeTrue();

        game.Digest().Should().NotBe(digest);
    }
}
