using System.Collections.Generic;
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
    public void ASecondPartyDoublesTheShare()
    {
        var blocks = NewBlocks();
        var one = blocks.Share;

        blocks.StartSecondParty(1);

        blocks.Share.Should().Be(2 * one);
    }
}
