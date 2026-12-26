using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

[TestClass]
public sealed class PlayKeysTests
{
    const long KeyA = 65;
    static readonly KeyMasks Masks = new()
    {
        Shift = 1L << 25,
        Ctrl = 1L << 26,
        Alt = 1L << 27,
        Meta = 1L << 28,
        Code = 0x007FFFFF,
    };

    [TestMethod]
    public void TheBareKeyIsTheBitsTheCodeMaskNames()
    {
        var narrow = Masks with { Code = 0xFF };

        PlayKeys.Split("x", 0x1A41, narrow, out var chord).Should().BeNull();
        chord.Key.Should().Be(0x41);
    }

    [TestMethod]
    public void ABareKeyHasNoFlags()
    {
        var problem = PlayKeys.Split("A", KeyA, Masks, out var chord);

        problem.Should().BeNull();
        chord
            .Should()
            .Be(
                new KeyChord
                {
                    Key = KeyA,
                    Shift = false,
                    Ctrl = false,
                    Alt = false,
                    Meta = false,
                }
            );
    }

    [TestMethod]
    public void EachModifierAloneSplitsOffItsFlagAndTheBareKeyHasNoModifierBits()
    {
        (long Mask, KeyChord Expected)[] cases =
        [
            (
                Masks.Shift,
                new KeyChord
                {
                    Key = KeyA,
                    Shift = true,
                    Ctrl = false,
                    Alt = false,
                    Meta = false,
                }
            ),
            (
                Masks.Ctrl,
                new KeyChord
                {
                    Key = KeyA,
                    Shift = false,
                    Ctrl = true,
                    Alt = false,
                    Meta = false,
                }
            ),
            (
                Masks.Alt,
                new KeyChord
                {
                    Key = KeyA,
                    Shift = false,
                    Ctrl = false,
                    Alt = true,
                    Meta = false,
                }
            ),
            (
                Masks.Meta,
                new KeyChord
                {
                    Key = KeyA,
                    Shift = false,
                    Ctrl = false,
                    Alt = false,
                    Meta = true,
                }
            ),
        ];

        foreach (var (mask, expected) in cases)
        {
            PlayKeys.Split("x", KeyA | mask, Masks, out var chord).Should().BeNull();
            chord.Should().Be(expected);
        }
    }

    [TestMethod]
    public void ModifiersInCombinationSplitOffEachOfTheirFlags()
    {
        var code = KeyA | Masks.Shift | Masks.Alt | Masks.Meta;

        PlayKeys.Split("x", code, Masks, out var chord).Should().BeNull();
        chord
            .Should()
            .Be(
                new KeyChord
                {
                    Key = KeyA,
                    Shift = true,
                    Ctrl = false,
                    Alt = true,
                    Meta = true,
                }
            );
    }

    [TestMethod]
    public void AllFourModifiersTogetherSplitOffAllFourFlags()
    {
        var code = KeyA | Masks.Shift | Masks.Ctrl | Masks.Alt | Masks.Meta;

        PlayKeys.Split("x", code, Masks, out var chord).Should().BeNull();
        chord
            .Should()
            .Be(
                new KeyChord
                {
                    Key = KeyA,
                    Shift = true,
                    Ctrl = true,
                    Alt = true,
                    Meta = true,
                }
            );
    }

    [TestMethod]
    public void ANameThatResolvesToNoKeyIsRefused()
    {
        var problem = PlayKeys.Split("Banana", 0, Masks, out _);

        problem.Should().Be("'Banana' is no Godot key name");
    }

    [TestMethod]
    public void ModifierBitsWithoutAKeyAreNoKey()
    {
        var problem = PlayKeys.Split("Shift", Masks.Shift, Masks, out _);

        problem.Should().Be("'Shift' is no Godot key name");
    }

    [TestMethod]
    public void ExactlyTheHeldKeysTheWindowReleasedArePressedAgain()
    {
        var held = new HeldKeys([10, 20, 30]);
        held.Hold(10);
        held.Hold(20);
        held.Hold(30);
        HashSet<long> pressed = [20];

        var again = held.ToPressAgain(pressed.Contains);

        again.ToArray().Should().BeEquivalentTo(new long[] { 10, 30 });
    }

    [TestMethod]
    public void AKeyReleasedByAStepIsNotPressedAgain()
    {
        var held = new HeldKeys([10, 20, 30]);
        held.Hold(10);
        held.Hold(20);
        held.Release(10);

        var again = held.ToPressAgain(_ => false);

        again.ToArray().Should().Equal([20]);
    }

    // A key the view acts on at each press, such as a zoom key, would act a second time.
    [TestMethod]
    public void AHeldKeyTheViewDoesNotPollIsNotPressedAgain()
    {
        var held = new HeldKeys([10]);
        held.Hold(10);
        held.Hold(40);

        var again = held.ToPressAgain(_ => false);

        again.ToArray().Should().Equal([10]);
    }

    [TestMethod]
    public void NoKeyIsPressedAgainWhileTheWindowReportsAllHeldKeysPressed()
    {
        var held = new HeldKeys([10, 20, 30]);
        held.Hold(10);

        held.ToPressAgain(_ => true).Count.Should().Be(0);
    }
}
