using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView.Panels;

namespace OpenSettlers.Tests.Panels;

// The texts and the 10 seconds are the view's own. The original opens a panel that stops the game (docs/rules/statistics.md).
[TestClass]
public sealed class ResultMessageTests
{
    const string Won = "You have won the game.";
    const string Lost = "You have lost the game.";

    [TestMethod]
    [DataRow(0, Won)]
    [DataRow(1, Lost)]
    [DataRow(3, Lost)]
    public void TheResultShowsAsAWinToPlayer0AndAsALossOtherwise(int winner, string text)
    {
        var message = new ResultMessage(winnerAtStart: null);
        message.Update(winner: null, seconds: 100);
        message.Text.Should().Be("", because: "no one has won");

        message.Update(winner, seconds: 0.5);

        message.Text.Should().Be(text);
    }

    [TestMethod]
    public void TheResultShowsForTenSecondsFromTheFrameThatToldItAndDoesNotComeBack()
    {
        var message = new ResultMessage(winnerAtStart: null);
        // A long frame that ends with the result takes nothing of its time.
        message.Update(winner: 2, seconds: 20);
        message.Update(winner: 2, seconds: 9.5);
        message.Text.Should().Be(Lost);

        message.Update(winner: 2, seconds: 0.5);
        message.Text.Should().Be("");

        message.Update(winner: 2, seconds: 0.5);
        message.Text.Should().Be("");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    public void AWinnerWhoStandsWhenTheViewTakesTheGameIsNotTold(int winner)
    {
        var message = new ResultMessage(winnerAtStart: winner);

        message.Update(winner, seconds: 0);

        message.Text.Should().Be("");
    }
}
