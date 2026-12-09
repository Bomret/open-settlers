using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The knights' counts and the morale step of a player's block (docs/rules/military-gold.md), through the block's public members.
[TestClass]
public sealed class PlayerBlocksTests
{
    static PlayerBlocks NewBlocks() => new(new Dictionary<MilitarySetting, int>());

    [TestMethod]
    public void AKnightMadeAddsItsWeightToTheStrengthAndOneToTheCountOfItsLevel()
    {
        var blocks = NewBlocks();

        blocks.KnightMade(0);
        blocks.KnightMade(0, 2);

        blocks.Strength[0].Should().Be(5);
        blocks.KnightsAt[0].Should().Equal(1, 0, 1, 0, 0);
    }

    [TestMethod]
    public void APromotionMovesTheKnightUpALevelAndAddsTheWeightOfTheLevelItLeaves()
    {
        var blocks = NewBlocks();
        blocks.KnightMade(0);

        blocks.KnightPromoted(0, 0);

        blocks.Strength[0].Should().Be(2);
        blocks.KnightsAt[0].Should().Equal(0, 1, 0, 0, 0);
    }

    [TestMethod]
    public void TheMoraleStepSetsTheGoldTotalAndTheMoraleThenClearsTheSums()
    {
        var blocks = NewBlocks();
        // The inputs of morale-01 of morale-formula.txt (the original's routine on a castle holding 4 of 0xdc): the morale is 0x4ba.
        blocks.CastleGold[0] = 4;

        blocks.StepMorale(totalGold: 0xdc);

        blocks.GoldTotal[0].Should().Be(4);
        blocks.Morale[0].Value.Should().Be(0x4ba);
        blocks.GoldInBuildings[0].Should().Be(0);
        blocks.CastleGold[0].Should().Be(0);
    }

    [TestMethod]
    public void AGameWithNoGoldGivesEveryPlayerTheMoraleOfNoGold()
    {
        var blocks = NewBlocks();
        blocks.GoldInBuildings[0] = 5;

        blocks.StepMorale(totalGold: 0);

        blocks.Morale[0].Value.Should().Be(Morale.NoGold);
    }

    [TestMethod]
    [DataRow(new[] { 0, 4 }, false)]
    [DataRow(new[] { 0, -1 }, false)]
    [DataRow(new[] { 0, 1, 1 }, false)]
    [DataRow(new[] { 0 }, true)]
    public void ASetupWithAPlayerOutsideTheGameOrTwiceOrPlayer0AsASecondPartyIsRefused(
        int[] players,
        bool firstIsSecondParty
    )
    {
        var setup = new GameStart
        {
            Players =
            [
                .. players.Select(
                    (player, i) => new PlayerSetup { Player = player, SecondParty = i == 0 && firstIsSecondParty }
                ),
            ],
        };

        var build = () => new PlayerBlocks(new Dictionary<MilitarySetting, int>(), setup);

        build.Should().Throw<ArgumentException>().WithMessage("Player *");
    }

    [TestMethod]
    public void TheCastleFlagOfAPlayerOutsideTheGameIsFalse()
    {
        var blocks = NewBlocks();

        blocks.CastlePlaced(Territory.Players);
        blocks.CastleStands(Territory.Players).Should().BeFalse();
        blocks.CastleStands(-1).Should().BeFalse();
    }

    [TestMethod]
    public void ASecondPartyInTheSetupDoublesTheShare()
    {
        var one = NewBlocks().Share;

        var blocks = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), GameStart.WithSecondParty());

        blocks.Share.Should().Be(2 * one);
    }

    [TestMethod]
    public void TheShareFollowsTheNumberOfPlayersInTheGameNotTheHighestPlayer()
    {
        var one = NewBlocks().Share;

        var blocks = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart { Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 3 }] }
        );

        blocks.InGame.Should().Be(2);
        blocks.Share.Should().Be(2 * one);
    }

    [TestMethod]
    public void TheDefaultSetupHasPlayer0AloneAsAnEconomyPlayer()
    {
        var blocks = NewBlocks();

        blocks.IsInGame(0).Should().BeTrue();
        blocks.IsInGame(1).Should().BeFalse();
        blocks.IsSecondParty(0).Should().BeFalse();
    }

    [TestMethod]
    public void TheSetupMarksTheSecondPartyAndGivesItTheMissionStartSettings()
    {
        var blocks = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), GameStart.WithSecondParty());

        blocks.IsSecondParty(1).Should().BeTrue();
        blocks.IsSecondParty(0).Should().BeFalse();
        blocks.Military[1].OccupationOf(0).Should().Be(4);
    }

    [TestMethod]
    public void ACastlePlacedSetsTheCastleBitOfItsPlayerOnly()
    {
        var blocks = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), GameStart.WithSecondParty());

        blocks.CastlePlaced(0);

        blocks.CastleStands(0).Should().BeTrue();
        blocks.CastleStands(1).Should().BeFalse();
    }

    [TestMethod]
    public void TheMoraleStepRunsForEachOfTheFourBlocksAsTheProgramsStepDoes()
    {
        var blocks = NewBlocks();
        blocks.GoldInBuildings[0] = 5;
        blocks.GoldInBuildings[2] = 7;

        blocks.StepMorale(totalGold: 10);

        blocks.GoldInBuildings[0].Should().Be(0);
        blocks.GoldInBuildings[2].Should().Be(0);
    }
}
