using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Panels;

[TestClass]
public sealed class ViewMessageTests
{
    // Settlers that cannot be drawn (their step offsets or sprites did not load) are named in the view, as the objects
    // and the roads are, and not left out of the game view without a word.
    [TestMethod]
    public void ASettlersProblemIsShownInTheView()
    {
        ViewMessage
            .Of(graphics: null, state: null, objects: null, roads: null, settlers: "no entry 2")
            .Should()
            .Be("Cannot draw the settlers: no entry 2");
    }

    // The wording of each line is the view's own (src/MapView/Panels/ViewMessage.cs): a prefix for each part but the
    // state, which shows as is.
    [TestMethod]
    public void AGraphicsProblemIsShownWithItsPrefix() =>
        ViewMessage
            .Of("no archive", state: null, objects: null, roads: null, settlers: null)
            .Should()
            .Be("Cannot draw the map: no archive");

    [TestMethod]
    public void AStateProblemIsShownAsItIs() =>
        ViewMessage.Of(graphics: null, "Loading", objects: null, roads: null, settlers: null).Should().Be("Loading");

    [TestMethod]
    public void AnObjectsProblemIsShownWithItsPrefix() =>
        ViewMessage
            .Of(graphics: null, state: null, "no entry 3", roads: null, settlers: null)
            .Should()
            .Be("Cannot draw the objects: no entry 3");

    [TestMethod]
    public void ARoadsProblemIsShownWithItsPrefix() =>
        ViewMessage
            .Of(graphics: null, state: null, objects: null, "no entry 4", settlers: null)
            .Should()
            .Be("Cannot draw the roads: no entry 4");

    [TestMethod]
    public void NoProblemGivesAnEmptyLine() => ViewMessage.Of(null, null, null, null, null).Should().Be("");

    // The order the summary of the type states: the graphics, the state, the objects, the roads, the settlers.
    [TestMethod]
    public void TheFirstProblemInOrderWins()
    {
        ViewMessage.Of("g", "s", "o", "r", "t").Should().Be("Cannot draw the map: g");
        ViewMessage.Of(null, "s", "o", "r", "t").Should().Be("s");
        ViewMessage.Of(null, null, "o", "r", "t").Should().Be("Cannot draw the objects: o");
        ViewMessage.Of(null, null, null, "r", "t").Should().Be("Cannot draw the roads: r");
    }
}
