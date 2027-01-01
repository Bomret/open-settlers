using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

[TestClass]
public sealed class PlayStateTests
{
    static readonly PlayState State = new()
    {
        CameraX = 120,
        CameraY = 40,
        Zoom = 1.25f,
        Seed = "1234567812345678",
        Size = 2,
    };

    static ExpectStep Expect(string field, string op, string value) =>
        new()
        {
            Line = 7,
            Field = field,
            Op = op,
            Value = value,
        };

    [TestMethod]
    public void TheDumpListsEveryFieldOnItsOwnLine()
    {
        var expected = "camera-x=120\ncamera-y=40\nzoom=1.2500\nseed=1234567812345678\nsize=2\n";

        State.Dump().Should().Be(expected);
    }

    [TestMethod]
    [DataRow("camera-x", "=", "120")]
    [DataRow("camera-x", "<", "121")]
    [DataRow("camera-x", "<=", "120")]
    [DataRow("camera-y", ">=", "40")]
    [DataRow("camera-y", ">", "39")]
    [DataRow("zoom", "=", "1.25")]
    [DataRow("zoom", ">", "1.2499")]
    [DataRow("seed", "=", "1234567812345678")]
    [DataRow("size", "=", "2")]
    public void AnExpectThatHoldsGivesNoProblem(string field, string op, string value)
    {
        State.Check(Expect(field, op, value)).Should().BeNull();
    }

    [TestMethod]
    public void AFailedExpectStatesTheExpectationAndTheActualValue()
    {
        var problem = State.Check(Expect("camera-x", ">", "200"));

        problem.Should().Be("expect camera-x > 200 failed: actual 120");
    }

    static readonly PlayState GameState = State with
    {
        Ticks = 300,
        Logs = 4,
        Planks = 9,
        Stones = 2,
        Food = [1, 2, 3, 4, 5, 6],
        Knights = 3,
        Swords = 2,
        Shields = 1,
    };

    [TestMethod]
    public void AGameViewDumpAddsTheTicksAndTheCastlesGoodsAfterTheMapViewFields()
    {
        var expected =
            "camera-x=120\ncamera-y=40\nzoom=1.2500\nseed=1234567812345678\nsize=2\nticks=300\ntime=0:24.00\nlogs=4\nplanks=9\nstones=2\n"
            + "fish=1\npigs=2\nmeat=3\ngrain=4\nflour=5\nbread=6\nknights=3\nswords=2\nshields=1\n";

        GameState.Dump().Should().Be(expected);
    }

    [TestMethod]
    [DataRow("planks", "=", "9", true)]
    [DataRow("planks", "=", "8", false)]
    [DataRow("planks", ">=", "9", true)]
    [DataRow("planks", "<", "9", false)]
    [DataRow("stones", "=", "2", true)]
    [DataRow("stones", ">", "2", false)]
    [DataRow("stones", "<=", "2", true)]
    public void AGameViewExpectOnPlanksOrStonesComparesWithEveryOperator(
        string field,
        string op,
        string value,
        bool holds
    )
    {
        var problem = GameState.Check(Expect(field, op, value));

        (problem is null).Should().Be(holds, because: problem);
    }

    [TestMethod]
    [DataRow("fish", 1)]
    [DataRow("pigs", 2)]
    [DataRow("meat", 3)]
    [DataRow("grain", 4)]
    [DataRow("flour", 5)]
    [DataRow("bread", 6)]
    public void AGameViewExpectReadsEachFoodGoodAndNoOther(string field, int count)
    {
        PlayFields.IsKnown(field).Should().BeTrue();
        GameState.Check(Expect(field, "=", count.ToString())).Should().BeNull();
        GameState.Check(Expect(field, "=", (count + 1).ToString())).Should().NotBeNull();
        State
            .Check(Expect(field, "=", "0"))
            .Should()
            .StartWith($"expect {field}: the map view has no {field}, use --game-view");
    }

    [TestMethod]
    public void AFailedPlanksExpectStatesTheActualCount()
    {
        var problem = GameState.Check(Expect("planks", ">", "20"));

        problem.Should().Be("expect planks > 20 failed: actual 9");
    }

    [TestMethod]
    public void TheCastlesPlanksAndStonesAreTheGoodsEightAndTenOfItsStock()
    {
        var stock = new Dictionary<Good, int>
        {
            [Good.Log] = 3,
            [Good.Plank] = 53,
            [Good.Stone] = 28,
        };
        var castle = new StorageItem(TestCatalog.Default);
        castle.Place(stock);
        var state = State with
        {
            Ticks = 1,
            Logs = castle.Logs,
            Planks = castle.Planks,
            Stones = castle.Stones,
            Food = castle.FoodCounts,
            Knights = 0,
            Swords = 0,
            Shields = 0,
        };

        state
            .Dump()
            .Should()
            .EndWith(
                "ticks=1\ntime=0:00.08\nlogs=3\nplanks=53\nstones=28\nfish=0\npigs=0\nmeat=0\ngrain=0\nflour=0\nbread=0\nknights=0\nswords=0\nshields=0\n"
            );
        state.Check(Expect("planks", "=", "53")).Should().BeNull();
        state.Check(Expect("stones", "=", "28")).Should().BeNull();
    }

    [TestMethod]
    public void AGameViewDumpEndsItsGameFieldsWithTheGamesDigest()
    {
        var game = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x6359,
                    W1 = 0xA0D2,
                    W2 = 0xB4FA,
                },
                MapSize.Offered[0]
            )
        );
        game.Enqueue(
            new Command
            {
                Tick = 3,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 17,
                Y = 0,
            }
        );
        game.Tick();
        var dump = (GameState with { Game = game }).Dump();

        dump.Should().Contain("shields=1\nsetting:shovel-weight=");
        dump.Should()
            .Contain($"setting:mill-grain={game.Settings.Word(DistributionSetting.MillGrain)}\nsetting:attackers=0\n");
        dump.Should()
            .EndWith(
                $"setting:front-line-kept=3\nsetting:castle-defenders={game.Players.Military[0].WantedDefenders}\nmorale=0\ngold-total=0\nstrength=0\nphases=33\nwinner=0\ndigest={game.Digest():x16}\n"
            );
    }

    [TestMethod]
    public void TheDumpOfAGameWithAComputerPlayerNamesThe49PhasesAndItsCharacterIntelligenceAndExecutorState()
    {
        var game = GameFactory.Create(
            MadeProgram.MadeTables(),
            new Map(MapSize.Offered[0]),
            setup: new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0 },
                    new PlayerSetup { Player = 1 },
                    new PlayerSetup
                    {
                        Player = 2,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 7 },
                            Intelligence = new Intelligence { Value = 12 },
                        },
                    },
                ],
            }
        );

        var dump = (GameState with { Game = game }).Dump();

        dump.Should()
            .Contain("strength=0\nphases=49\ncomputer-2=character:7,intelligence:12,executor:0\nwinner=none\ndigest=");
        dump.Should().NotContain("computer-1").And.NotContain("computer-0");
    }

    [TestMethod]
    public void AnExpectOnTheMoraleTheGoldTotalAndTheStrengthReadsPlayer0sBlock()
    {
        var game = GameFactory.Create(MadeProgram.Made(), new Map(MapSize.Offered[0]));
        game.Players.KnightMade(0, 2);
        game.Players.GoldInBuildings[0] = 3;
        game.Players.CastleGold[0] = 4;
        game.Players.StepMorale(10);
        var state = GameState with { Game = game };

        state.Check(Expect("morale", "=", game.Players.Morale[0].Value.ToString())).Should().BeNull();
        state.Check(Expect("gold-total", "=", "7")).Should().BeNull();
        state.Check(Expect("strength", "=", "4")).Should().BeNull();
    }

    [TestMethod]
    public void A_digest_expect_compares_the_games_digest_as_sixteen_hex_digits()
    {
        var game = GameFactory.Create(MadeProgram.Made(), new Map(MapSize.Offered[0]));
        var state = GameState with { Game = game };
        var digest = game.Digest().ToString("x16", System.Globalization.CultureInfo.InvariantCulture);

        state.Check(Expect("digest", "=", digest)).Should().BeNull();
        state
            .Check(Expect("digest", "=", "0000000000000000"))
            .Should()
            .Be($"expect digest = 0000000000000000 failed: actual {digest}");
    }

    // A game without another player has player 0 as its winner from the start (docs/rules/statistics.md); with an opponent there is none yet.
    [TestMethod]
    [DataRow(false, "0", "none")]
    [DataRow(true, "none", "0")]
    public void AnExpectOnTheWinnerReadsThePlayersNumberOrNone(bool opponent, string winner, string other)
    {
        var game = GameFactory.Create(
            MadeProgram.MadeTables(),
            new Map(MapSize.Offered[0]),
            setup: new GameStart
            {
                Players =
                [
                    .. Enumerable.Range(0, opponent ? 2 : 1).Select(player => new PlayerSetup { Player = player }),
                ],
            }
        );
        var state = GameState with { Game = game };

        state.Check(Expect("winner", "=", winner)).Should().BeNull();
        state.Check(Expect("winner", "=", other)).Should().Be($"expect winner = {other} failed: actual {winner}");
    }

    [TestMethod]
    public void A_digest_expect_in_the_map_view_is_a_problem()
    {
        State
            .Check(Expect("digest", "=", "0000000000000000"))
            .Should()
            .Be("expect digest: the map view has no digest, use --game-view");
    }

    static readonly PlayState FlagState = GameState with
    {
        FlagGoods = new System.Collections.Generic.Dictionary<(int X, int Y), int> { [(27, 5)] = 2, [(3, 1)] = 1 },
    };

    [TestMethod]
    public void AGameViewDumpListsTheGoodsOfEachFlagThatHoldsSomeByRowThenColumn()
    {
        var expected =
            "camera-x=120\ncamera-y=40\nzoom=1.2500\nseed=1234567812345678\nsize=2\nticks=300\ntime=0:24.00\nlogs=4\nplanks=9\nstones=2\n"
            + "fish=1\npigs=2\nmeat=3\ngrain=4\nflour=5\nbread=6\nknights=3\nswords=2\nshields=1\n"
            + "flag-goods:3,1=1\nflag-goods:27,5=2\n";

        FlagState.Dump().Should().Be(expected);
    }

    [TestMethod]
    [DataRow("flag-goods:27,5", ">=", "2", true)]
    [DataRow("flag-goods:27,5", "=", "1", false)]
    [DataRow("flag-goods:22,5", "=", "0", true)]
    public void AGameViewExpectOnAFlagsGoodsCountsTheGoodsOnThatNode(string field, string op, string value, bool holds)
    {
        var problem = FlagState.Check(Expect(field, op, value));

        (problem is null).Should().Be(holds, because: problem);
    }

    [TestMethod]
    [DataRow("ticks", "<", "301", true)]
    [DataRow("ticks", "<", "300", false)]
    [DataRow("ticks", "<=", "300", true)]
    [DataRow("ticks", "<=", "299", false)]
    [DataRow("ticks", "=", "300", true)]
    [DataRow("ticks", "=", "301", false)]
    [DataRow("ticks", ">=", "300", true)]
    [DataRow("ticks", ">=", "301", false)]
    [DataRow("ticks", ">", "299", true)]
    [DataRow("ticks", ">", "300", false)]
    [DataRow("logs", "<", "5", true)]
    [DataRow("logs", "<", "4", false)]
    [DataRow("logs", "<=", "4", true)]
    [DataRow("logs", "<=", "3", false)]
    [DataRow("logs", "=", "4", true)]
    [DataRow("logs", "=", "3", false)]
    [DataRow("logs", ">=", "4", true)]
    [DataRow("logs", ">=", "5", false)]
    [DataRow("logs", ">", "3", true)]
    [DataRow("logs", ">", "4", false)]
    public void AGameViewExpectOnTicksOrLogsComparesWithEveryOperator(string field, string op, string value, bool holds)
    {
        var problem = GameState.Check(Expect(field, op, value));

        (problem is null).Should().Be(holds, because: problem);
    }

    [TestMethod]
    public void AFailedLogsExpectStatesTheActualCount()
    {
        var problem = GameState.Check(Expect("logs", ">", "9"));

        problem.Should().Be("expect logs > 9 failed: actual 4");
    }

    [TestMethod]
    [DataRow("ticks")]
    [DataRow("logs")]
    [DataRow("planks")]
    [DataRow("stones")]
    [DataRow("flag-goods:27,5")]
    public void AMapViewExpectOnAGameFieldFails(string field)
    {
        var problem = State.Check(Expect(field, ">=", "0"));

        problem.Should().NotBeNull();
        problem.Should().Contain(field);
        problem.Should().Contain("map view");
    }

    [TestMethod]
    public void TheSameStepsOnTheSameSeedAndSizeGiveEqualGameViewDumps()
    {
        static string Dump()
        {
            var game = GameFactory.Create(
                MadeProgram.Made(),
                MapGenerator.Generate(
                    MadeProgram.Made(),
                    new MapSeed
                    {
                        W0 = 0x6359,
                        W1 = 0xA0D2,
                        W2 = 0xB4FA,
                    },
                    MapSize.Offered[0]
                )
            );
            game.Enqueue(
                new Command
                {
                    Tick = 3,
                    Player = 0,
                    Kind = CommandKind.PlaceCastle,
                    X = 17,
                    Y = 0,
                }
            );
            for (var i = 0; i < 400; i++)
            {
                game.Tick();
            }

            return (
                State with
                {
                    Ticks = game.TickCount,
                    Logs = game.CastleStock.Logs,
                    Planks = game.CastleStock.Planks,
                    Stones = game.CastleStock.Stones,
                    Food = game.CastleStock.FoodCounts,
                    Knights = CastleReadout.KnightsIn(game.Settlers),
                    Swords = 0,
                    Shields = 0,
                }
            ).Dump();
        }

        Dump().Should().Be(Dump());
    }

    [TestMethod]
    public void AGameWithNoCastleHoldsNoLogs()
    {
        var game = GameFactory.Create(
            MadeProgram.Made(),
            MapGenerator.Generate(
                MadeProgram.Made(),
                new MapSeed
                {
                    W0 = 0x6359,
                    W1 = 0xA0D2,
                    W2 = 0xB4FA,
                },
                MapSize.Offered[0]
            )
        );
        game.Tick();
        var state = State with { Ticks = game.TickCount, Logs = game.CastleStock.Logs };

        state.Check(Expect("logs", "=", "0")).Should().BeNull();
    }

    [TestMethod]
    public void ZoomComparesAtFourDecimals()
    {
        var zoom = new PlayState
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1.00001f,
            Seed = "1",
            Size = 1,
        };

        zoom.Check(Expect("zoom", "=", "1")).Should().BeNull();
        zoom.Check(Expect("zoom", "=", "1.0001")).Should().NotBeNull();
    }

    [TestMethod]
    public void AFailedSeedExpectStatesTheActualSeed()
    {
        var problem = State.Check(Expect("seed", "=", "1"));

        problem.Should().Be("expect seed = 1 failed: actual 1234567812345678");
    }
}
