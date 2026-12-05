using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The military settings (docs/rules/military-settings.md) on made-up tables: the start values, the command that sets one, what it refuses,
// the order of two commands of a tick, the digest, and the history. The castle's defenders and the knights a building asks for are compared
// with the original in CastleDefenderTests and KnightWalkTests, which replay emulator fixtures.
[TestClass]
public sealed class MilitarySettingsCommandTests
{
    static Game NewGame()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );

        return GameFactory.Create(MadeProgram.MadeTables(), map);
    }

    static Command Set(Game game, MilitarySetting? setting, int? value, DistributionSetting? other = null) =>
        new()
        {
            Tick = game.TickCount,
            Player = 0,
            Kind = CommandKind.SetSetting,
            X = 0,
            Y = 0,
            Military = setting,
            Setting = other,
            Value = value,
        };

    static int Value(Game game, MilitarySetting setting) => game.Players.Military[0].Value(setting);

    [TestMethod]
    public void EachPlayerStartsWithTheTablesMilitaryValues()
    {
        var game = NewGame();

        for (var player = 0; player < 4; player++)
        {
            game.Players.Military[player].OccupationOf(3).Should().Be(4);
            game.Players.Military[player].KeptOf(3).Should().Be(3);
            game.Players.Military[player].StrongAttackers.Should().BeFalse();
        }
    }

    [TestMethod]
    public void ACommandChangesEachMilitarySettingAndNoOtherOne()
    {
        foreach (
            var (setting, value) in new[]
            {
                (MilitarySetting.Attackers, 1),
                (MilitarySetting.CastleDefenders, 7),
                (MilitarySetting.Occupation(2), 4),
                (MilitarySetting.Kept(0), 1),
            }
        )
        {
            var game = NewGame();
            var before = MilitarySetting.All.Select(s => Value(game, s)).ToArray();

            game.Enqueue(Set(game, setting, value));
            game.Tick();

            Value(game, setting).Should().Be(value, because: setting.Name);
            MilitarySetting
                .All.Select(s => Value(game, s))
                .Where((v, i) => v != before[i])
                .Should()
                .HaveCount(1, because: $"{setting.Name}: no other setting changed");
        }
    }

    [TestMethod]
    [DataRow(null, 1, "no setting")]
    [DataRow("no-such-setting", 1, "a name that is no setting's")]
    [DataRow("attackers", null, "no value")]
    [DataRow("attackers", 2, "a choice above 1")]
    [DataRow("front-line-occupation", 5, "a step above 4")]
    [DataRow("front-line-occupation", -1, "a step below 0")]
    [DataRow("castle-defenders", 0, "a count below 1")]
    [DataRow("castle-defenders", 100, "a count above 99")]
    [DataRow("front-line-kept", 4, "a kept minimum above its line's occupation 3")]
    public void ACommandThatNamesNoSettingOrAValueOutOfItsRangeChangesNothing(string? name, int? value, string why)
    {
        var game = NewGame();
        var digest = game.Digest();
        var setting = name is null ? (MilitarySetting?)null : new MilitarySetting { Name = name };
        if (name == "front-line-kept")
        {
            game.Enqueue(Set(game, MilitarySetting.Occupation(3), 3));
            game.Tick();
            digest = game.Digest();
            game.Players.Military[0].KeptOf(3).Should().Be(3);
        }

        game.Enqueue(Set(game, setting, value));
        game.ApplyCommands();

        game.Digest().Should().Be(digest, because: why);
        game.Players.Military[0]
            .Changed()
            .Select(entry => entry.Setting.Name)
            .Where(changed => changed != "front-line-occupation")
            .Should()
            .BeEmpty(because: why);
    }

    [TestMethod]
    public void ACommandThatNamesBothKindsOfSettingChangesNothing()
    {
        var game = NewGame();

        game.Enqueue(Set(game, MilitarySetting.CastleDefenders, 9, DistributionSetting.CoalMineFood));
        game.Tick();

        Value(game, MilitarySetting.CastleDefenders).Should().Be(0);
        ((int)game.Settings.Word(DistributionSetting.CoalMineFood)).Should().Be(0);
        game.Revision.Should().Be(0);
    }

    [TestMethod]
    public void AnOccupationBelowTheKeptMinimumChangesNothing()
    {
        var game = NewGame();

        game.Enqueue(Set(game, MilitarySetting.Occupation(3), 2));
        game.ApplyCommands();

        Value(game, MilitarySetting.Occupation(3)).Should().Be(4, because: "the line keeps 3");
    }

    [TestMethod]
    public void TwoCommandsOfOneTickBothApplyInTheOrderOfTheSettingThenTheValue()
    {
        var first = NewGame();
        var second = NewGame();
        var a = Set(first, MilitarySetting.CastleDefenders, 5);
        var b = Set(first, MilitarySetting.CastleDefenders, 20);
        var c = Set(first, MilitarySetting.Attackers, 1);

        foreach (var command in new[] { a, b, c })
        {
            first.Enqueue(command);
        }

        foreach (var command in new[] { c, b, a })
        {
            second.Enqueue(command);
        }

        first.Tick();
        second.Tick();

        first.AppliedCommands.Count.Should().Be(3);
        second.AppliedCommands.Should().Equal(first.AppliedCommands);
        Value(first, MilitarySetting.CastleDefenders)
            .Should()
            .Be(20, because: "the larger value, applied last, stands");
        Value(first, MilitarySetting.Attackers).Should().Be(1);
        second.Digest().Should().Be(first.Digest());
    }

    [TestMethod]
    public void TwoSettingCommandsThatDifferInTheirMilitarySettingOrValueAreDifferentCommands()
    {
        var game = NewGame();

        Set(game, MilitarySetting.CastleDefenders, 5).Should().NotBe(Set(game, MilitarySetting.CastleDefenders, 6));
        Set(game, MilitarySetting.CastleDefenders, 5).Should().NotBe(Set(game, MilitarySetting.Attackers, 5));
        Set(game, MilitarySetting.CastleDefenders, 5).Should().Be(Set(game, MilitarySetting.CastleDefenders, 5));
        Set(game, null, 5).Should().NotBe(Set(game, MilitarySetting.CastleDefenders, 5));
    }

    [TestMethod]
    public void AChangedMilitarySettingIsPartOfTheDigestAndAGameThatChangedNoneKeepsItsOwn()
    {
        var changed = NewGame();
        var fresh = NewGame();

        changed.Enqueue(Set(changed, MilitarySetting.Attackers, 1));
        changed.Tick();
        fresh.Tick();

        changed.Digest().Should().NotBe(fresh.Digest());
        var other = NewGame();
        other.Tick();
        fresh.Digest().Should().Be(other.Digest());
    }

    [TestMethod]
    public void TheCastlesHistoryNamesTheMilitarySettingAndItsNewValue()
    {
        var game = NewGame();
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
            }
        );
        game.Tick();

        game.Enqueue(Set(game, MilitarySetting.CastleDefenders, 12));
        game.Tick();

        var events = game.History.EventsOf(game.History.BuildingId(0));
        events.Last(e => e.Type == EventType.SettingSet).Other.Should().Be("castle-defenders=12");
    }
}
