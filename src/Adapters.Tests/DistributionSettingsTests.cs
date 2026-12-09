using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The distribution settings (docs/rules/distribution.md) on made-up tables: the command that sets one, what it refuses, the order of two
// commands of a tick, the digest, and the history. The ranks they give a request are compared with the original in
// ConstructionMaterialsTests (the site's planks) and GrainSplitTests (the mill's and the pig farm's grain), which replay emulator fixtures.
[TestClass]
public sealed class DistributionSettingsTests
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

        return GameFactory.Create(MadeProgram.MadeTables(millRankBase: 0x7f), map);
    }

    static Command Set(Game game, DistributionSetting? setting, int? value, int x = 0, int y = 0) =>
        new()
        {
            Tick = game.TickCount,
            Player = 0,
            Kind = CommandKind.SetSetting,
            X = x,
            Y = y,
            Setting = setting,
            Value = value,
        };

    [TestMethod]
    public void EachPlayerStartsWithTheContentSetsDefaults()
    {
        var game = NewGame();

        game.Settings.Word(DistributionSetting.MillGrain).Should().Be((ushort)0x7f00, because: "the made-up mill word");
        game.Settings.Rank(DistributionSetting.MillGrain).Should().Be((byte)0x7f, because: "its rank, the high byte");
        ((int)game.Settings.Word(DistributionSetting.CoalMineFood))
            .Should()
            .Be(0, because: "a setting the tables do not name starts at 0");
    }

    static Game TwoPlayerGame() =>
        GameFactory.Create(
            MadeProgram.MadeTables(millRankBase: 0x7f),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x1234,
                    W1 = 0x5678,
                    W2 = 0x9ABC,
                },
                MapSize.Offered[0]
            ),
            setup: new GameStart { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1 }] }
        );

    [TestMethod]
    public void ASettingOfPlayer1ChangesTheDigestOfATwoPlayerGameAndTellsWhoseItIs()
    {
        var unchanged = TwoPlayerGame();
        var changed = TwoPlayerGame();
        var one = TwoPlayerGame();
        changed.Enqueue(Set(changed, DistributionSetting.CoalMineFood, 10) with { Player = 1 });
        changed.ApplyCommands();
        one.Enqueue(Set(one, DistributionSetting.CoalMineFood, 10));
        one.ApplyCommands();

        changed.SettingsOf(1).Word(DistributionSetting.CoalMineFood).Should().Be((ushort)13100);
        changed.Settings.Changed().Should().BeEmpty(because: "the command was player 1's");
        changed.Digest().Should().NotBe(unchanged.Digest());
        changed.Digest().Should().NotBe(one.Digest(), because: "the digest tells whose setting it is");
    }

    [TestMethod]
    public void ACommandSetsOneSettingToTheWordOfItsSliderStep()
    {
        var game = NewGame();
        var before = DistributionSetting.All.Select(entry => game.Settings.Word(entry.Setting)).ToArray();

        game.Enqueue(Set(game, DistributionSetting.CoalMineFood, 10));
        game.Tick();

        game.Settings.Word(DistributionSetting.CoalMineFood).Should().Be((ushort)13100, because: "10 steps of 1310");
        var after = DistributionSetting.All.Select(entry => game.Settings.Word(entry.Setting)).ToArray();
        after.Where((word, index) => word != before[index]).Count().Should().Be(1, because: "no other setting changed");
        game.Revision.Should().Be(1, because: "the command counts among those applied");
    }

    [TestMethod]
    public void TheCommandAimsAtNoNodeSoAnyTileValuesApply()
    {
        var game = NewGame();

        game.Enqueue(Set(game, DistributionSetting.GoldMineFood, 3, x: -5, y: 9999));
        game.Tick();

        game.Settings.Word(DistributionSetting.GoldMineFood).Should().Be((ushort)3930);
    }

    [TestMethod]
    [DataRow(null, 5, "no setting")]
    [DataRow("no-such-setting", 5, "a name that is no setting's")]
    [DataRow("coal-mine-food", null, "no value")]
    [DataRow("coal-mine-food", -1, "a value below 0")]
    [DataRow("coal-mine-food", 51, "a value above 50")]
    public void ACommandThatNamesNoSettingOrAValueOutOfRangeChangesNothing(string? name, int? value, string why)
    {
        var game = NewGame();
        var digest = game.Digest();
        var setting = name is null ? (DistributionSetting?)null : new DistributionSetting { Name = name };

        game.Enqueue(Set(game, setting, value));
        game.ApplyCommands();

        ((int)game.Settings.Word(DistributionSetting.CoalMineFood)).Should().Be(0, because: why);
        game.Revision.Should().Be(0, because: $"{why}: the command is not logged as applied");
        game.Digest().Should().Be(digest, because: $"{why}: the digest");
    }

    [TestMethod]
    public void TheBoundsOfTheSliderBothApply()
    {
        var game = NewGame();

        game.Enqueue(Set(game, DistributionSetting.CoalMineFood, 0));
        game.Enqueue(Set(game, DistributionSetting.IronMineFood, 50));
        game.Tick();

        game.Settings.Word(DistributionSetting.CoalMineFood).Should().Be((ushort)0);
        game.Settings.Word(DistributionSetting.IronMineFood)
            .Should()
            .Be((ushort)0xffdc, because: "50 steps are the original's 0xffdc");
    }

    [TestMethod]
    public void TwoCommandsOfOneTickBothApplyInTheOrderOfTheSettingThenTheValue()
    {
        var first = NewGame();
        var second = NewGame();
        var a = Set(first, DistributionSetting.CoalMineFood, 5);
        var b = Set(first, DistributionSetting.CoalMineFood, 20);
        var c = Set(first, DistributionSetting.GoldMineFood, 7);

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

        first.AppliedCommands.Count.Should().Be(3, because: "both commands of the same setting apply, and the third");
        second
            .AppliedCommands.ToArray()
            .Should()
            .Equal(first.AppliedCommands.ToArray(), because: "the order does not depend on the queueing");
        first
            .Settings.Word(DistributionSetting.CoalMineFood)
            .Should()
            .Be((ushort)26200, because: "the larger value, applied last, stands");
        second.Digest().Should().Be(first.Digest());
    }

    [TestMethod]
    public void TwoSettingCommandsThatDifferOnlyInTheirSettingOrValueAreDifferentCommands()
    {
        var game = NewGame();

        Set(game, DistributionSetting.CoalMineFood, 6).Should().NotBe(Set(game, DistributionSetting.CoalMineFood, 5));
        Set(game, DistributionSetting.IronMineFood, 5).Should().NotBe(Set(game, DistributionSetting.CoalMineFood, 5));
        Set(game, DistributionSetting.CoalMineFood, 5).Should().Be(Set(game, DistributionSetting.CoalMineFood, 5));
    }

    [TestMethod]
    public void TheSameSeedAndCommandsGiveTheSameDigestAndAChangedSettingChangesIt()
    {
        ulong Run(int? step)
        {
            var game = NewGame();
            if (step is { } value)
            {
                game.Enqueue(Set(game, DistributionSetting.ToolmakerPlanks, value));
            }

            game.Tick();
            game.Tick();

            return game.Digest();
        }

        Run(12).Should().Be(Run(12), because: "the same commands, twice");
        Run(13).Should().NotBe(Run(12), because: "another value");
        Run(12).Should().NotBe(Run(null), because: "no command");
    }

    [TestMethod]
    public void ASettingThatDiffersFromItsDefaultIsPartOfTheDigest()
    {
        var game = NewGame();
        var fresh = NewGame();

        // The mill's default word 0x7f00 is no step (a step is a multiple of 1310): the digest tells a changed word from a default one.
        game.Enqueue(Set(game, DistributionSetting.MillGrain, 25));
        game.Tick();
        fresh.Tick();

        game.Digest().Should().NotBe(fresh.Digest());
        game.Settings.Changed()
            .Select(entry => entry.Setting)
            .ToArray()
            .Should()
            .Equal([DistributionSetting.MillGrain]);
    }

    [TestMethod]
    public void TheCastlesHistoryNamesTheSettingAndItsNewWord()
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

        game.Enqueue(Set(game, DistributionSetting.WeaponsmithCoal, 40));
        game.Tick();

        var events = game.History.EventsOf(game.History.BuildingId(0));
        events.Last(e => e.Type == EventType.SettingSet).Other.Should().Be("weaponsmith-coal=52400");
    }

    [TestMethod]
    public void EverySettingHasAStableNameAndAnOffsetOfTheOriginalsPlayerBlock()
    {
        DistributionSetting.All.Count.Should().Be(23, because: "twelve words, the two grain words, and nine weights");
        DistributionSetting.All.Select(entry => entry.Setting.Name).Distinct().Count().Should().Be(23);
        DistributionSetting.AtOffset(0x148).Should().Be(DistributionSetting.ConstructionPlanks);
        DistributionSetting.AtOffset(-0x76).Should().Be(DistributionSetting.HatchetWeight);
        DistributionSetting.Named("coal-mine-food").Should().Be(DistributionSetting.CoalMineFood);
        DistributionSetting.Named("coal").Should().BeNull();
    }
}
