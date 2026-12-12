using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-phases.txt holds the output of the emulator verb phase (tools/GhidraDump/emulate.py, ADR 0008): the routine the phase table gives a
// phase from 33 to 48 (0x4293f6, 0x42944d, 0x4294a4, 0x4294fb) run on four player blocks, with the executor's entry 0x46986d stopped at. The
// command's arguments are the phase (hexadecimal), the phase count, the generator words, and the four blocks as FLAGS/THRESHOLD. ComputerPhases
// must leave the recorded phase, call the executor for the recorded player or for none, and draw the recorded number of times.
[TestClass]
public sealed class ComputerPhasesTests
{
    const string Recording = "computer-phases.txt";

    sealed class StepDraws(RandomGenerator start) : IRandomDraws
    {
        public RandomGenerator Generator { get; private set; } = start;

        public ushort Draw()
        {
            Generator = Generator.Step();

            return Generator.W0;
        }
    }

    public static IEnumerable<object[]> Cases => Load().Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // A block with both bits set is a computer player, whose intelligence its threshold names (13535 + 1300 * intelligence). A block with the in-game
    // bit alone is a player in the game; a block with bit 7 alone and an empty block are no player of the game, which no draw tells from a player
    // a person plays.
    static PlayerBlocks Blocks(string blocks)
    {
        var players = new List<PlayerSetup> { new() { Player = 0 } };
        var specs = blocks.Split(';').Select(block => block.Split('/')).ToArray();
        for (var player = 1; player < specs.Length; player++)
        {
            var flags = Hex(specs[player][0]);
            if (flags == 0xc0)
            {
                players.Add(
                    new PlayerSetup
                    {
                        Player = player,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = (Hex(specs[player][1]) - 13535) / 1300 },
                        },
                    }
                );
            }
            else if (flags == 0x40)
            {
                players.Add(new PlayerSetup { Player = player });
            }
        }

        return new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart { Players = players },
            characters: new CharacterTable(
                [.. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words])]
            )
        );
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheRoutinesLeaveTheRecordedPhaseCallTheRecordedExecutorAndDrawAsOftenAsTheOriginal(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var words = arguments[3].Split(',').Select(Hex).ToArray();
        var draws = new StepDraws(
            new RandomGenerator
            {
                W0 = (ushort)words[0],
                W1 = (ushort)words[1],
                W2 = (ushort)words[2],
            }
        );
        var called = new List<int>();
        var routines = new ComputerPhases(Blocks(arguments[4]), draws, called.Add);

        var end = routines.Run(Hex(arguments[1]));

        end.Should().Be(Hex(scenario.Lines[0]["end"]));
        (called.Count == 0 ? "-" : called.Single().ToString(CultureInfo.InvariantCulture))
            .Should()
            .Be(scenario.Lines[0]["exec"]);
        var generator = draws.Generator;
        $"{generator.W0:X4},{generator.W1:X4},{generator.W2:X4}".Should().Be(scenario.Lines[0]["rng"]);
    }
}
