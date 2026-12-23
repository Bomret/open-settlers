using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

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
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void APlayerNamedTwiceAsAnyMixOfEconomyPlayerAndSecondPartyIsRefused(
        bool firstIsSecondParty,
        bool secondIsSecondParty
    )
    {
        var setup = new GameStart
        {
            Players =
            [
                new PlayerSetup { Player = 0 },
                new PlayerSetup { Player = 1, SecondParty = firstIsSecondParty },
                new PlayerSetup { Player = 1, SecondParty = secondIsSecondParty },
            ],
        };

        var build = () => new PlayerBlocks(new Dictionary<MilitarySetting, int>(), setup);

        build.Should().Throw<ArgumentException>().WithMessage("Player 1 is in the setup twice.*");
    }

    [TestMethod]
    public void APlayerOutside0To3IsInNoGameAndNoSecondParty()
    {
        var blocks = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), Setups.WithSecondParty());

        blocks.IsInGame(Territory.Players).Should().BeFalse();
        blocks.IsInGame(-1).Should().BeFalse();
        blocks.IsSecondParty(Territory.Players).Should().BeFalse();
        blocks.IsSecondParty(-1).Should().BeFalse();
    }

    [TestMethod]
    public void ASecondPartyIsNotInTheGame()
    {
        var blocks = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), Setups.WithSecondParty());

        blocks.IsInGame(1).Should().BeFalse();
        blocks.IsSecondParty(1).Should().BeTrue();
        blocks.InGame.Should().Be(1);
        blocks.Share.Should().Be(0x2800);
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
        blocks.Share.Should().Be(0x5000);
        one.Should().Be(0x2800);
    }

    // The share 0x421cdc multiplies counts the players whose start byte is set (byte 2 bit 6), so a player a replay leaves out of the game adds nothing.
    [TestMethod]
    public void APlayerOutOfTheGameAddsNothingToTheNumberInTheGameAndTheShare()
    {
        var one = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players = [new PlayerSetup { Player = 0, OutOfGame = true }, new PlayerSetup { Player = 1 }],
            }
        );
        var none = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0, OutOfGame = true },
                    new PlayerSetup { Player = 1, OutOfGame = true },
                ],
            }
        );

        (one.InGame, one.Share).Should().Be((1, 0x2800));
        (none.InGame, none.Share).Should().Be((0, 0));
    }

    // The emulator verb gold writes the word +0x5a itself (the click z@), because it runs no 0x421cdc.
    [TestMethod]
    public void ASetupThatStatesTheShareHasItWhoeverIsInTheGame()
    {
        var blocks = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            GameStart.Replay with
            {
                MoraleShare = 0x2800,
            }
        );

        (blocks.InGame, blocks.Share).Should().Be((0, 0x2800));
    }

    // 0x428a75 acts only on a block whose byte 2 bit 6 is set (docs/rules/new-settlers.md), so a player out of the game, which still
    // gives commands, gets no countdown step.
    [TestMethod]
    public void APlayerOutOfTheGameGetsNoCountdownStepWhereAPlayerInTheGameDoes()
    {
        var blocks = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players = [new PlayerSetup { Player = 0, OutOfGame = true }, new PlayerSetup { Player = 1 }],
            }
        );
        foreach (var player in new[] { 0, 1 })
        {
            blocks.Countdowns(player).SurgeRuns = true;
            blocks.Countdowns(player).Surge = 9;
        }

        blocks.StepCountdowns();

        blocks.Countdowns(0).Surge.Should().Be(9);
        blocks.Countdowns(1).Surge.Should().Be(8);
    }

    [TestMethod]
    public void AComputerPlayerMarkedOutOfTheGameIsRefusedNamingThePlayer()
    {
        var setup = new GameStart
        {
            Players =
            [
                new PlayerSetup { Player = 0 },
                new PlayerSetup
                {
                    Player = 1,
                    OutOfGame = true,
                    Computer = new ComputerPlayer
                    {
                        Character = new Character { Value = 1 },
                        Intelligence = new Intelligence { Value = 0 },
                    },
                },
            ],
        };

        var build = () =>
            new PlayerBlocks(
                new Dictionary<MilitarySetting, int>(),
                setup,
                characters: new CharacterTable([
                    .. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words]),
                ])
            );

        build
            .Should()
            .Throw<ArgumentException>()
            .WithMessage("Player 1 is a computer player*cannot be out of the game*");
    }

    [TestMethod]
    public void ASecondPartyMarkedOutOfTheGameIsRefusedNamingThePlayer()
    {
        var setup = new GameStart
        {
            Players =
            [
                new PlayerSetup { Player = 0 },
                new PlayerSetup
                {
                    Player = 1,
                    SecondParty = true,
                    OutOfGame = true,
                },
            ],
        };

        var build = () => new PlayerBlocks(new Dictionary<MilitarySetting, int>(), setup);

        build.Should().Throw<ArgumentException>().WithMessage("Player 1 is a second party*already outside the game*");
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
        var blocks = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), Setups.WithSecondParty());

        blocks.IsSecondParty(1).Should().BeTrue();
        blocks.IsSecondParty(0).Should().BeFalse();
        blocks.Military[1].OccupationOf(0).Should().Be(4);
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

    [TestMethod]
    [DataRow(-1)]
    [DataRow(Territory.Players)]
    public void TheCastleEmergencyAndCountdownMembersRefuseAPlayerOutside0To3NamingIt(int player)
    {
        var blocks = NewBlocks();
        Action[] calls =
        [
            () => blocks.HasCastle(player),
            () => blocks.CastleOf(player),
            () => blocks.PlaceCastle(player, default),
            () => blocks.Emergency(player),
            () => blocks.Countdowns(player),
        ];

        foreach (var call in calls)
        {
            call.Should().Throw<ArgumentOutOfRangeException>().WithMessage($"player {player} is outside 0 to 3*");
        }
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(Territory.Players)]
    public void TheOtherMembersAnswerFalseOrNullOrThrowAsTheyDoForAPlayerOutside0To3(int player)
    {
        var blocks = NewBlocks();

        blocks.IsInGame(player).Should().BeFalse();
        blocks.HasGameBit(player).Should().BeFalse();
        blocks.IsSecondParty(player).Should().BeFalse();
        blocks.IsComputer(player).Should().BeFalse();
        blocks.ComputerOf(player).Should().BeNull();
        blocks.GoalsOf(player).Should().BeNull();
        blocks.FieldsOf(player).Should().BeNull();
        FluentActions.Invoking(() => blocks.Threshold(player)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => blocks.WordsOf(player)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => blocks.KnightMade(player)).Should().Throw<IndexOutOfRangeException>();
        FluentActions.Invoking(() => blocks.KnightPromoted(player, 0)).Should().Throw<IndexOutOfRangeException>();
        FluentActions.Invoking(() => blocks.SetExecutorState(player, 1)).Should().Throw<IndexOutOfRangeException>();
    }

    // 0x428a75 counts the words +0x1b0 and +0x1b2 down only where byte 2 has bit 7, and the surge word wherever its own bit is set.
    [TestMethod]
    public void TheCountdownStepCountsTheTwoWordsForAComputerPlayerAloneAndTheSurgeForEveryPlayer()
    {
        var blocks = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    new PlayerSetup
                    {
                        Player = 1,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = 0 },
                        },
                    },
                ],
            },
            characters: new CharacterTable([.. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words])])
        );
        foreach (var player in new[] { 0, 1 })
        {
            var countdowns = blocks.Countdowns(player);
            (countdowns.First, countdowns.Second, countdowns.Surge, countdowns.SurgeRuns) = (5, 7, 9, true);
        }

        blocks.StepCountdowns();

        var human = blocks.Countdowns(0);
        var computer = blocks.Countdowns(1);
        (human.First, human.Second, human.Surge).Should().Be((5, 7, 8));
        (computer.First, computer.Second, computer.Surge).Should().Be((4, 6, 8));
    }
}
