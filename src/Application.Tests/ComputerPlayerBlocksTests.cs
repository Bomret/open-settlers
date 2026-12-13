using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The player setup's marking of a computer player (0x42055e, docs/rules/computer-player.md), through the block's public members. The
// character table is made up here, each row different, so a copy of the wrong row shows.
[TestClass]
public sealed class ComputerPlayerBlocksTests
{
    static CharacterTable MadeCharacters() =>
        new([
            .. Enumerable.Range(1, 11).Select(c => Enumerable.Range(0, 6).Select(w => (ushort)(100 * c + w)).ToArray()),
        ]);

    static ComputerPlayer Computer(int character, int intelligence) =>
        new()
        {
            Character = new Character { Value = character },
            Intelligence = new Intelligence { Value = intelligence },
        };

    static PlayerBlocks Blocks(params PlayerSetup[] players) =>
        new(
            new Dictionary<MilitarySetting, int>(),
            new GameStart { Players = [new PlayerSetup { Player = 0 }, .. players] },
            characters: MadeCharacters()
        );

    [TestMethod]
    public void APlayerSetUpWithAComputerPlayerIsAComputerPlayerAndHoldsItsCharacterAndIntelligence()
    {
        var blocks = Blocks(new PlayerSetup { Player = 1, Computer = Computer(5, 20) });

        blocks.IsComputer(1).Should().BeTrue();
        blocks.ComputerOf(1).Should().Be(Computer(5, 20));
    }

    [TestMethod]
    public void PlayersWithNoComputerKeyAreNoComputerPlayers()
    {
        var blocks = Blocks(new PlayerSetup { Player = 1 }, new PlayerSetup { Player = 2, Computer = Computer(1, 0) });

        blocks.IsComputer(0).Should().BeFalse();
        blocks.IsComputer(1).Should().BeFalse();
        blocks.IsComputer(2).Should().BeTrue();
        blocks.IsComputer(3).Should().BeFalse();
        blocks.HasComputer.Should().BeTrue();
    }

    [TestMethod]
    public void AGameWithNoComputerPlayerHas33PhasesAndOneWithAComputerPlayerHas49()
    {
        Blocks().PhaseCount.Should().Be(33);
        Blocks(new PlayerSetup { Player = 1, SecondParty = true }).PhaseCount.Should().Be(33);
        Blocks(new PlayerSetup { Player = 1, Computer = Computer(1, 0) }).PhaseCount.Should().Be(49);
    }

    [TestMethod]
    public void TheThresholdOfAComputerPlayerIs13535PlusThe1300ForEachStepOfIntelligence()
    {
        var blocks = Blocks(
            new PlayerSetup { Player = 1, Computer = Computer(1, 0) },
            new PlayerSetup { Player = 2, Computer = Computer(1, 20) },
            new PlayerSetup { Player = 3, Computer = Computer(1, 40) }
        );

        blocks.Threshold(1).Should().Be(13535);
        blocks.Threshold(2).Should().Be(39535);
        blocks.Threshold(3).Should().Be(65535);
    }

    [TestMethod]
    public void TheSixWordsOfAComputerPlayerAreTheRowOfItsCharacter()
    {
        var blocks = Blocks(new PlayerSetup { Player = 2, Computer = Computer(7, 3) });

        blocks.WordsOf(2).Should().Equal(700, 701, 702, 703, 704, 705);
    }

    [TestMethod]
    public void AComputerPlayerStartsAtExecutorState0()
    {
        var blocks = Blocks(new PlayerSetup { Player = 1, Computer = Computer(1, 0) });

        blocks.ExecutorState[1].Should().Be(0);
    }

    [TestMethod]
    public void ASetupWithAComputerPlayerAndTablesWithNoCharactersIsRefused()
    {
        var setup = new GameStart
        {
            Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1, Computer = Computer(1, 0) }],
        };

        Action make = () => _ = new PlayerBlocks(new Dictionary<MilitarySetting, int>(), setup);

        make.Should().Throw<ArgumentException>().WithMessage("*character*");
    }

    [TestMethod]
    public void AComputerPlayerOnPlayer0OrOnASecondPartyIsRefused()
    {
        Action onZero = () =>
            _ = new PlayerBlocks(
                new Dictionary<MilitarySetting, int>(),
                new GameStart { Players = [new PlayerSetup { Player = 0, Computer = Computer(1, 0) }] },
                characters: MadeCharacters()
            );
        Action onSecondParty = () =>
            Blocks(
                new PlayerSetup
                {
                    Player = 1,
                    SecondParty = true,
                    Computer = Computer(1, 0),
                }
            );

        onZero.Should().Throw<ArgumentException>();
        onSecondParty.Should().Throw<ArgumentException>();
    }
}
