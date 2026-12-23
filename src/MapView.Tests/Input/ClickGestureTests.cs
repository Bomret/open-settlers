using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Input;

[TestClass]
public sealed class ClickGestureTests
{
    [TestMethod]
    public void APressReleasedWithoutMovementIsAClickAtThePress()
    {
        var gesture = new ClickGesture();

        gesture.Press(10, 20);

        gesture.Release(out var x, out var y).Should().BeTrue();
        (((double, double))((x, y))).Should().Be((10.0, 20.0));
    }

    [TestMethod]
    public void AMovementWithinTheSlopStillCountsAsAClick()
    {
        var gesture = new ClickGesture();

        gesture.Press(10, 20);
        gesture.Move(10 + ClickGesture.Slop, 20 - ClickGesture.Slop);

        gesture.Release(out _, out _).Should().BeTrue();
    }

    [TestMethod]
    public void AMovedPressIsADragAndStaysOneWhenThePointerComesBack()
    {
        var gesture = new ClickGesture();

        gesture.Press(10, 20);
        gesture.Move(10 + ClickGesture.Slop + 1, 20);
        gesture.Move(10, 20);

        gesture.Release(out _, out _).Should().BeFalse();
    }

    [TestMethod]
    public void AReleaseWithoutAPressIsNoClick()
    {
        new ClickGesture().Release(out _, out _).Should().BeFalse();
    }

    [TestMethod]
    public void TheNextPressStartsANewGesture()
    {
        var gesture = new ClickGesture();
        gesture.Press(0, 0);
        gesture.Move(50, 50);
        gesture.Release(out _, out _);

        gesture.Press(5, 5);

        gesture.Release(out _, out _).Should().BeTrue();
    }
}
