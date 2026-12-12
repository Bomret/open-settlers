using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A distribution setting takes a slider step from a person's panel and an exact word from the computer opponent's settings task
// (docs/rules/computer-settings.md, "The commands"). Each applies for every player by one rule (INV-0020).
[TestClass]
public sealed class SettingWordTests
{
    static Game NewGame() =>
        GameBench.Create(
            ConstructionTables.Tables(),
            GameBench.Flat(MapSize.Offered[2]),
            setup: new GameStart
            {
                Players = [.. Enumerable.Range(0, 4).Select(player => new PlayerSetup { Player = player })],
            }
        );

    static bool Apply(
        Game game,
        int player,
        int? value,
        int? word,
        DistributionSetting? setting,
        MilitarySetting? military = null
    )
    {
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = player,
                Kind = CommandKind.SetSetting,
                X = 0,
                Y = 0,
                Setting = setting,
                Military = military,
                Value = value,
                Word = word,
            }
        );
        game.ApplyCommands();

        return game.Revision > revision;
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void AWordSetsTheSettingExactlyForEachPlayerAndLeavesTheOthersAlone(int player)
    {
        var game = NewGame();
        var setting = DistributionSetting.WeaponsmithCoal;

        Apply(game, player, null, 0xafc8, setting).Should().BeTrue();

        game.SettingsOf(player).Word(setting).Should().Be(0xafc8);
        foreach (var other in Enumerable.Range(0, 4).Where(other => other != player))
        {
            game.SettingsOf(other).Word(setting).Should().NotBe(0xafc8);
        }
    }

    [TestMethod]
    public void AWordOutsideTheWordRangeIsRefusedWithNoChange()
    {
        var game = NewGame();
        var setting = DistributionSetting.WeaponsmithCoal;
        var before = game.SettingsOf(1).Word(setting);

        Apply(game, 1, null, 0x10000, setting).Should().BeFalse();
        Apply(game, 1, null, -1, setting).Should().BeFalse();

        game.SettingsOf(1).Word(setting).Should().Be(before);
    }

    [TestMethod]
    public void AStepAndAWordTogetherAndAWordForAMilitarySettingAreRefused()
    {
        var game = NewGame();
        var setting = DistributionSetting.WeaponsmithCoal;

        Apply(game, 1, 3, 0x1000, setting).Should().BeFalse();
        Apply(game, 1, null, 3, null, MilitarySetting.Occupation(1)).Should().BeFalse();
        game.SettingsOf(1).Changed().Should().BeEmpty();
    }
}
