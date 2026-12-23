using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Military;

// The military settings of a player (docs/rules/military-settings.md): each has its own range, and the panels' clicks keep a line's kept
// minimum at or below its occupation.
[TestClass]
public sealed class MilitarySettingsTests
{
    static MilitarySettings Original() =>
        new(
            new Dictionary<MilitarySetting, int>
            {
                [MilitarySetting.Occupation(0)] = 1,
                [MilitarySetting.Occupation(1)] = 2,
                [MilitarySetting.Kept(1)] = 1,
                [MilitarySetting.CastleDefenders] = 3,
            }
        );

    [TestMethod]
    public void ASettingStartsAtTheDefaultAndOneThatIsNamedNoWhereStartsAtZero()
    {
        var settings = Original();

        settings.OccupationOf(1).Should().Be(2);
        settings.KeptOf(1).Should().Be(1);
        settings.WantedDefenders.Should().Be(3);
        settings.StrongAttackers.Should().BeFalse();
        settings.OccupationOf(3).Should().Be(0);
        settings.Changed().Should().BeEmpty();
    }

    [TestMethod]
    public void EverySettingHasItsOwnRange()
    {
        MilitarySetting
            .All.Select(setting => (setting.Name, setting.Minimum, setting.Maximum))
            .Should()
            .Equal(
                ("attackers", 0, 1),
                ("hinterland-occupation", 0, 4),
                ("hinterland-kept", 0, 4),
                ("third-line-occupation", 0, 4),
                ("third-line-kept", 0, 4),
                ("second-line-occupation", 0, 4),
                ("second-line-kept", 0, 4),
                ("front-line-occupation", 0, 4),
                ("front-line-kept", 0, 4),
                ("castle-defenders", 1, 99)
            );
    }

    [TestMethod]
    public void AValueOutsideTheSettingsRangeChangesNothing()
    {
        var settings = Original();

        settings.TrySet(MilitarySetting.Attackers, 2).Should().BeFalse();
        settings.TrySet(MilitarySetting.Attackers, -1).Should().BeFalse();
        settings.TrySet(MilitarySetting.Occupation(3), 5).Should().BeFalse();
        settings.TrySet(MilitarySetting.CastleDefenders, 0).Should().BeFalse();
        settings.TrySet(MilitarySetting.CastleDefenders, 100).Should().BeFalse();
        settings.Changed().Should().BeEmpty();
    }

    [TestMethod]
    public void AValueInsideTheRangeIsSetAndShowsAsChanged()
    {
        var settings = Original();

        settings.TrySet(MilitarySetting.Attackers, 1).Should().BeTrue();
        settings.TrySet(MilitarySetting.CastleDefenders, 99).Should().BeTrue();
        settings.TrySet(MilitarySetting.Occupation(3), 4).Should().BeTrue();

        settings
            .Changed()
            .Should()
            .Equal(
                (MilitarySetting.Attackers, 1),
                (MilitarySetting.Occupation(3), 4),
                (MilitarySetting.CastleDefenders, 99)
            );
    }

    [TestMethod]
    public void AnOccupationBelowTheKeptMinimumAndAKeptMinimumAboveTheOccupationChangeNothing()
    {
        var settings = Original();

        settings.TrySet(MilitarySetting.Occupation(1), 0).Should().BeFalse(because: "the line keeps 1");
        settings.TrySet(MilitarySetting.Kept(1), 3).Should().BeFalse(because: "the line's occupation is 2");
        settings.TrySet(MilitarySetting.Kept(1), 2).Should().BeTrue();
        settings.TrySet(MilitarySetting.Occupation(1), 2).Should().BeTrue();
    }

    [TestMethod]
    public void ANameThatIsNoSettingIsRefused()
    {
        MilitarySetting.Named("front-line").Should().BeNull();
        Original().TrySet(default, 1).Should().BeFalse();
    }
}
