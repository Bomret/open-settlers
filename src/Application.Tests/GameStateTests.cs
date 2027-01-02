using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The state of a game (ADR 0030): what Game.State takes between two ticks and a new game is built from. That a restored game goes on as the first one
// did is the adapters' test, which has the original's digest, and the launch tests', which have both content sets.
[TestClass]
public sealed class GameStateTests
{
    static readonly FieldRoundTrip Check = new()
    {
        Sample = () => [Sample()],
        Restored = sample => [GameBench.Restored(Tables, ((Game)sample[0]).State())],
        Exempt = Exempt(
            (
                "history alone: the causes of its next events, which no rule reads (INV-0007), and a restored game starts a new history",
                [
                    "CarrierBehavior._roadCauses",
                    "Causes.InLayout",
                    "Causes.Sender",
                    "Causes._placements",
                    "EventStore.Count",
                    "EventStore.LastTick",
                    "EventStore.ReachesBackTo",
                    "EventStore._byThing",
                    "EventStore._events",
                    "GameHistory._carried",
                    "Removal._raze",
                    "Removal._razedBuildings",
                    "WalkHomeBehavior._walking",
                ]
            ),
            (
                "wiring: set while the game is built and the same in every game of the setup",
                [
                    "ActivityRegistry._behaviours",
                    "BoatBuilderRules._settings",
                    "BuildingPlacement._placeable",
                    "ConverterWorkerRules._settings",
                    "FightBehavior._registry",
                    "HutWork._modules",
                    "JobParts.Settings",
                    "MillerRules._settings",
                    "MinerRules._settings",
                    "PigFarmerRules._settings",
                    "SettlerSupplies._supplies",
                    "SiteLists.All",
                    "SmelterWorkerRules._settings",
                    "StorageItem._places",
                    "Territory.TakeDownLost",
                    "ToolmakerRules._settings",
                    "WeaponsmithRules._settings",
                ]
            ),
            ("a table of constants, which no game writes", ["MinerRules.FoodSettings"]),
            (
                "the setup, which the start parameters hold and the constructor reads again",
                [
                    "PlayerBlocks._computer",
                    "PlayerBlocks._inGame",
                    "PlayerBlocks._outOfGame",
                    "PlayerBlocks._secondParty",
                ]
            ),
            (
                "made at its first use from what the state holds",
                ["Game._appliedView", "Game._sink", "MainPass._computerPhases"]
            ),
            (
                "an object of one call, gone when a tick ends",
                [
                    "GoalConditions._p",
                    "MilitaryPlan.Kept",
                    "MilitaryPlan.Occupation",
                    "NeedWords._words",
                    "Scorer.Offsets",
                    "Walk.Own",
                    "Walk._ring",
                    "Walk._weight",
                    "Walk.x",
                    "Walk.y",
                    "Walked.Settlers",
                ]
            )
        ),
        Values = new Dictionary<Type, (object, object)>
        {
            [typeof(IReadOnlySet<(int X, int Y)>)] = (
                new HashSet<(int X, int Y)> { (1, 2), (3, 4) },
                new HashSet<(int X, int Y)> { (5, 6) }
            ),
            [typeof(IReadOnlyList<int>)] = (
                Enumerable.Repeat(3, Tables.Catalog.Goods.Length).ToArray(),
                Enumerable.Repeat(4, Tables.Catalog.Goods.Length).ToArray()
            ),
        },
        Changes = new Dictionary<Type, Action<object>>
        {
            [typeof(Map)] = map => ((Map)map).Resource1Total++,
            [typeof(FlagTable)] = flags => ((FlagTable)flags)[0].Player++,
            [typeof(BuildingTable)] = buildings => ((BuildingTable)buildings)[0].EnemyDistance++,
            [typeof(SettlerTable)] = settlers => ((SettlerTable)settlers)[0].Frame++,
            [typeof(RoadNetwork)] = network =>
                ((RoadNetwork)network).Add(
                    new Road
                    {
                        FromSlot = 0,
                        FromDirection = 0,
                        ToSlot = 1,
                        ToDirection = 3,
                        Directions = [0],
                        Water = false,
                    }
                ),
            [typeof(MilitarySettings)] = settings =>
                ((MilitarySettings)settings).TrySet(MilitarySetting.CastleDefenders, 7).Should().BeTrue(),
            [typeof(DistributionSettings)] = settings =>
                ((DistributionSettings)settings).TrySetWord(DistributionSetting.CoalMineFood, 1).Should().BeTrue(),
        },
    };

    static RuleTables Tables => MadeProgram.MadeTables();

    [TestMethod]
    public void TheStateHoldsEveryMutableFieldOfTheApplication()
    {
        var problems = Check.Problems(MutableFields.Of(typeof(Game).Assembly));

        problems.Should().BeEmpty(because: string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void EveryThingThatStandsIsReadableInARestoredGameAndKeepsItsId()
    {
        var game = Sample();
        GameBench.Run(game, 3);

        var restored = GameBench.Restored(Tables, game.State());

        var standing = Ids(game);
        Ids(restored).Should().Equal(standing);
        restored
            .History.Events.All.Select(e => (e.Thing, e.Type, e.Tick))
            .Should()
            .BeEquivalentTo(standing.Select(id => (id, EventType.Restored, 3L)));
        restored.History.StateAt(standing[0], 3).State.Should().NotBeNull();
        restored.History.StateAt(standing[0], 2).Refusal.Should().Contain("first appears");
    }

    [TestMethod]
    public void AStateThatDoesNotFitTheGameIsRefused()
    {
        var state = Sample().State();

        var fewerPlayers = () =>
            GameBench.Restored(
                Tables,
                state with
                {
                    Players = state.Players with { Blocks = [.. state.Players.Blocks.Take(3)] },
                }
            );
        var noSupply = () => GameBench.Restored(Tables, state with { Supplies = [] });
        var noOpponent = () =>
            GameBench.Restored(
                Tables,
                state with
                {
                    Players = state.Players with
                    {
                        Blocks = [.. state.Players.Blocks.Select(block => block with { Opponent = null })],
                    },
                }
            );
        var lateCommand = () => GameBench.Restored(Tables, state with { TickCount = 100 });

        fewerPlayers.Should().Throw<ArgumentException>().WithMessage("*Blocks*");
        noSupply.Should().Throw<ArgumentException>().WithMessage("*Supplies*");
        noOpponent.Should().Throw<ArgumentException>().WithMessage("*Opponent*");
        lateCommand.Should().Throw<ArgumentException>();
    }

    static ThingId[] Ids(Game game) =>
        [
            .. Enumerable
                .Range(0, game.Buildings.Count)
                .Where(slot => !game.Buildings[slot].IsFree)
                .Select(game.History.BuildingId),
            .. Enumerable
                .Range(0, game.Flags.Count)
                .Where(slot => !game.Flags[slot].IsFree)
                .Select(game.History.FlagId),
            .. Enumerable
                .Range(0, game.Settlers.Count)
                .Where(slot => game.Settlers[slot].Activity is not Freed)
                .Select(game.History.SettlerId),
        ];

    // A game at tick 0 that holds an object of every type with a mutable field: the castle of player 0 fell, the one of the computer player 1 stands and
    // took the freed storage, and a command waits.
    static Game Sample()
    {
        var game = GameBench.Create(
            Tables,
            GameBench.Flat(MapSize.Offered[2]),
            handsOutGoods: true,
            settlerSupply: true,
            settlerRate: 20,
            setup: new GameStart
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
            }
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 10, 10).Should().BeTrue();
        game.TakeCastleDown(0).Should().BeTrue();
        game.Enqueue(Castle(1, 40, 40, 0));
        game.ApplyCommands();
        game.Storages.Count.Should().Be(1, because: "the second castle takes the slot the first one left");
        game.Storages[0].Entry(new Jobless()) = 3;
        game.Enqueue(Castle(0, 3, 3, 5));

        return game;
    }

    static Command Castle(int player, int x, int y, long tick) =>
        new()
        {
            Tick = tick,
            Player = player,
            Kind = CommandKind.PlaceCastle,
            X = x,
            Y = y,
        };

    static Dictionary<string, string> Exempt(params (string Reason, string[] Fields)[] groups) =>
        groups
            .SelectMany(group => group.Fields.Select(field => (field, group.Reason)))
            .ToDictionary(entry => entry.field, entry => entry.Reason);
}
