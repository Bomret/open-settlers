using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Input;

// The map view's key mapping. The view hands it the bare key (Godot's Keycode, which holds no modifier), so Shift+Equal
// arrives as Equal and Ctrl+Minus as Minus: the Equal and Minus rows below are those cases.
[TestClass]
public sealed class MapKeysTests
{
    [TestMethod]
    public void EscapeLeavesRoadMode()
    {
        MapKeys
            .Action(MapKey.Escape, pressed: true, echo: false, seedFocused: false)
            .Should()
            .Be(MapKeyAction.LeaveRoadMode);
    }

    [TestMethod]
    [DataRow(MapKey.Plus)]
    [DataRow(MapKey.Equal)]
    [DataRow(MapKey.KeypadAdd)]
    public void PlusEqualAndKeypadPlusZoomIn(MapKey key)
    {
        MapKeys.Action(key, pressed: true, echo: false, seedFocused: false).Should().Be(MapKeyAction.ZoomIn);
    }

    [TestMethod]
    [DataRow(MapKey.Minus)]
    [DataRow(MapKey.KeypadSubtract)]
    public void MinusAndKeypadMinusZoomOut(MapKey key)
    {
        MapKeys.Action(key, pressed: true, echo: false, seedFocused: false).Should().Be(MapKeyAction.ZoomOut);
    }

    [TestMethod]
    public void PTogglesThePauseOnceForEachPress()
    {
        MapKeys.Action(MapKey.P, pressed: true, echo: false, seedFocused: false).Should().Be(MapKeyAction.TogglePause);
        MapKeys.Action(MapKey.P, pressed: true, echo: true, seedFocused: false).Should().Be(MapKeyAction.None);
        MapKeys.Action(MapKey.P, pressed: true, echo: false, seedFocused: true).Should().Be(MapKeyAction.None);
    }

    [TestMethod]
    public void F5SavesOnceForEachPress()
    {
        MapKeys.Action(MapKey.F5, pressed: true, echo: false, seedFocused: false).Should().Be(MapKeyAction.Save);
        MapKeys.Action(MapKey.F5, pressed: true, echo: true, seedFocused: false).Should().Be(MapKeyAction.None);
    }

    [TestMethod]
    public void AnotherKeyDoesNothing()
    {
        MapKeys.Action(MapKey.Other, pressed: true, echo: false, seedFocused: false).Should().Be(MapKeyAction.None);
    }

    [TestMethod]
    public void AnEchoDoesNothing()
    {
        MapKeys.Action(MapKey.Equal, pressed: true, echo: true, seedFocused: false).Should().Be(MapKeyAction.None);
    }

    [TestMethod]
    public void AReleasedKeyDoesNothing()
    {
        MapKeys.Action(MapKey.Equal, pressed: false, echo: false, seedFocused: false).Should().Be(MapKeyAction.None);
    }

    [TestMethod]
    public void AnyKeyWhileTheSeedFieldHasFocusDoesNothingEscapeIncluded()
    {
        MapKeys.Action(MapKey.Escape, pressed: true, echo: false, seedFocused: true).Should().Be(MapKeyAction.None);
        MapKeys.Action(MapKey.Equal, pressed: true, echo: false, seedFocused: true).Should().Be(MapKeyAction.None);
    }
}
