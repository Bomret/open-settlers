using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Computer;

// The siting of a computer player's castle (0x474bf4, docs/rules/computer-executor.md, "The castle's siting") on a flat grass map, where a castle fits on
// every node. The goal list holds the entries a test writes: the survey of these tests only counts its calls. SeededCastlesTests in the adapters compares
// whole games with the emulator.
[TestClass]
public sealed class CastleSitingTests
{
    const int CastleGoal = 24;
    const int Computer = 1;

    sealed class FixedDraws(ushort word) : IRandomDraws
    {
        public int Count { get; private set; }

        public RandomGenerator Generator => default;

        public ushort Draw()
        {
            Count++;

            return word;
        }
    }

    sealed class World
    {
        public Game Game { get; } =
            GameBench.Create(
                MadeProgram.MadeTables(objectCounters: new ObjectCounterTable(new byte[ObjectCounterTable.Count])),
                GameBench.Flat(),
                setup: new GameStart
                {
                    Players =
                    [
                        new PlayerSetup { Player = 0 },
                        new PlayerSetup
                        {
                            Player = Computer,
                            Computer = new ComputerPlayer
                            {
                                Character = new Character { Value = 1 },
                                Intelligence = new Intelligence { Value = 0 },
                            },
                        },
                    ],
                }
            );

        public int Surveys { get; private set; }

        public List<(Command Command, string Cause)> Sent { get; } = [];

        public GoalLists Goals => Game.Players.GoalsOf(Computer)!;

        public void Turn(ushort clock, IRandomDraws draws) =>
            new CastleSiting(
                Game.Players,
                Game.Map,
                (BuildingTable)Game.Buildings,
                Game.Tables,
                draws,
                () => clock,
                _ => Surveys++,
                (command, cause) =>
                {
                    Sent.Add((command, cause));

                    return Game.Sink.Send(command, cause);
                }
            ).Run(Computer);

        public (int X, int Y)? Castle() =>
            Game.Players.HasCastle(Computer) ? (Sent[^1].Command.X, Sent[^1].Command.Y) : null;
    }

    // 0x474c06 to 0x474c50: no castle before the clock 2000; then one draw that must be 0 in its low 6, 5, or 4 bits; from 10000 on no draw.
    [TestMethod]
    [DataRow(1999, 0x0000, 0, false)]
    [DataRow(2000, 0xffc0, 1, true)]
    [DataRow(2000, 0x0001, 1, false)]
    [DataRow(5999, 0x0020, 1, false)]
    [DataRow(6000, 0xffe0, 1, true)]
    [DataRow(6000, 0x0010, 1, false)]
    [DataRow(8999, 0x0010, 1, false)]
    [DataRow(9000, 0xfff0, 1, true)]
    [DataRow(9000, 0x0008, 1, false)]
    [DataRow(9999, 0x0008, 1, false)]
    [DataRow(10000, 0xffff, 0, true)]
    public void TheClockAndOneDrawDecideWhetherATurnPlacesTheCastle(int clock, int word, int draws, bool places)
    {
        var world = new World();
        world.Goals.Put(CastleGoal, 0, 100, 20, 20);
        var generator = new FixedDraws((ushort)word);

        world.Turn((ushort)clock, generator);

        generator.Count.Should().Be(draws);
        world.Surveys.Should().Be(1, because: "every turn of state 0 surveys first");
        world.Castle().Should().Be(places ? (20, 20) : null);
    }
}
