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

        Assert.AreEqual((ushort)0x7f00, game.Settings.Word(DistributionSetting.MillGrain), "the made-up mill word");
        Assert.AreEqual((byte)0x7f, game.Settings.Rank(DistributionSetting.MillGrain), "its rank, the high byte");
        Assert.AreEqual(
            0,
            game.Settings.Word(DistributionSetting.CoalMineFood),
            "a setting the tables do not name starts at 0"
        );
    }

    [TestMethod]
    public void ACommandSetsOneSettingToTheWordOfItsSliderStep()
    {
        var game = NewGame();
        var before = DistributionSetting.All.Select(entry => game.Settings.Word(entry.Setting)).ToArray();

        game.Enqueue(Set(game, DistributionSetting.CoalMineFood, 10));
        game.Tick();

        Assert.AreEqual((ushort)13100, game.Settings.Word(DistributionSetting.CoalMineFood), "10 steps of 1310");
        var after = DistributionSetting.All.Select(entry => game.Settings.Word(entry.Setting)).ToArray();
        Assert.AreEqual(1, after.Where((word, index) => word != before[index]).Count(), "no other setting changed");
        Assert.AreEqual(1, game.Revision, "the command counts among those applied");
    }

    [TestMethod]
    public void TheCommandAimsAtNoNodeSoAnyTileValuesApply()
    {
        var game = NewGame();

        game.Enqueue(Set(game, DistributionSetting.GoldMineFood, 3, x: -5, y: 9999));
        game.Tick();

        Assert.AreEqual((ushort)3930, game.Settings.Word(DistributionSetting.GoldMineFood));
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

        Assert.AreEqual(0, game.Settings.Word(DistributionSetting.CoalMineFood), why);
        Assert.AreEqual(0, game.Revision, $"{why}: the command is not logged as applied");
        Assert.AreEqual(digest, game.Digest(), $"{why}: the digest");
    }

    [TestMethod]
    public void TheBoundsOfTheSliderBothApply()
    {
        var game = NewGame();

        game.Enqueue(Set(game, DistributionSetting.CoalMineFood, 0));
        game.Enqueue(Set(game, DistributionSetting.IronMineFood, 50));
        game.Tick();

        Assert.AreEqual((ushort)0, game.Settings.Word(DistributionSetting.CoalMineFood));
        Assert.AreEqual(
            (ushort)0xffdc,
            game.Settings.Word(DistributionSetting.IronMineFood),
            "50 steps are the original's 0xffdc"
        );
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

        Assert.AreEqual(3, first.AppliedCommands.Count, "both commands of the same setting apply, and the third");
        CollectionAssert.AreEqual(
            first.AppliedCommands.ToArray(),
            second.AppliedCommands.ToArray(),
            "the order does not depend on the queueing"
        );
        Assert.AreEqual(
            (ushort)26200,
            first.Settings.Word(DistributionSetting.CoalMineFood),
            "the larger value, applied last, stands"
        );
        Assert.AreEqual(first.Digest(), second.Digest());
    }

    [TestMethod]
    public void TwoSettingCommandsThatDifferOnlyInTheirSettingOrValueAreDifferentCommands()
    {
        var game = NewGame();

        Assert.AreNotEqual(
            Set(game, DistributionSetting.CoalMineFood, 5),
            Set(game, DistributionSetting.CoalMineFood, 6)
        );
        Assert.AreNotEqual(
            Set(game, DistributionSetting.CoalMineFood, 5),
            Set(game, DistributionSetting.IronMineFood, 5)
        );
        Assert.AreEqual(Set(game, DistributionSetting.CoalMineFood, 5), Set(game, DistributionSetting.CoalMineFood, 5));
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

        Assert.AreEqual(Run(12), Run(12), "the same commands, twice");
        Assert.AreNotEqual(Run(12), Run(13), "another value");
        Assert.AreNotEqual(Run(null), Run(12), "no command");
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

        Assert.AreNotEqual(fresh.Digest(), game.Digest());
        CollectionAssert.AreEqual(
            new[] { DistributionSetting.MillGrain },
            game.Settings.Changed().Select(entry => entry.Setting).ToArray()
        );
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
        Assert.AreEqual("weaponsmith-coal=52400", events.Last(e => e.Type == EventType.SettingSet).Other);
    }

    [TestMethod]
    public void EverySettingHasAStableNameAndAnOffsetOfTheOriginalsPlayerBlock()
    {
        Assert.AreEqual(23, DistributionSetting.All.Count, "twelve words, the two grain words, and nine weights");
        Assert.AreEqual(23, DistributionSetting.All.Select(entry => entry.Setting.Name).Distinct().Count());
        Assert.AreEqual(DistributionSetting.ConstructionPlanks, DistributionSetting.AtOffset(0x148));
        Assert.AreEqual(DistributionSetting.HatchetWeight, DistributionSetting.AtOffset(-0x76));
        Assert.AreEqual(DistributionSetting.CoalMineFood, DistributionSetting.Named("coal-mine-food"));
        Assert.IsNull(DistributionSetting.Named("coal"));
    }
}
