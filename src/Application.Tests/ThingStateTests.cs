using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The state of a thing is its fields in order (ThingState): the lookup of a field and the equality of two states.
[TestClass]
public sealed class ThingStateTests
{
    [TestMethod]
    public void AFieldTheStateDoesNotListAnswersNull()
    {
        var state = new ThingState { Fields = [("x", 4)] };

        state.Get("y").Should().BeNull();
    }

    [TestMethod]
    public void AFieldListedTwiceAnswersItsFirstValue()
    {
        var state = new ThingState { Fields = [("x", 4), ("y", 1), ("x", 9)] };

        state.Get("x").Should().Be(4);
    }

    [TestMethod]
    public void StatesWithTheSameFieldsInTheSameOrderAreEqualWithEqualHashes()
    {
        var one = new ThingState { Fields = [("x", 4), ("y", 1)] };
        var other = new ThingState { Fields = [("x", 4), ("y", 1)] };

        other.Should().Be(one);
        other.GetHashCode().Should().Be(one.GetHashCode());
    }

    [TestMethod]
    public void StatesDifferWhereAValueDiffers()
    {
        new ThingState { Fields = [("x", 4), ("y", 2)] }
            .Should()
            .NotBe(new ThingState { Fields = [("x", 4), ("y", 1)] });
    }

    [TestMethod]
    public void StatesDifferWhereTheOrderDiffers()
    {
        new ThingState { Fields = [("y", 1), ("x", 4)] }
            .Should()
            .NotBe(new ThingState { Fields = [("x", 4), ("y", 1)] });
    }
}
