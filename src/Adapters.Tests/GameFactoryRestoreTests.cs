using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Tests.Military;

namespace OpenSettlers.Tests;

// The game factory builds a game from the state of another (ADR 0030): the adapters' own part of the state, the free slots of the tables, and what the
// state holds beside the digest. RestoredGameTests in the launch tests plays restored games on both content sets.
[TestClass]
public sealed class GameFactoryRestoreTests
{
    static readonly FieldRoundTrip Check = new()
    {
        Sample = () =>
            [
                new GeneratorDraws(
                    new RandomGenerator
                    {
                        W0 = 1,
                        W1 = 2,
                        W2 = 3,
                    }
                ),
            ],
        Restored = sample =>
        {
            var game = GameFactory.Create(Tables, new Map(MapSize.Offered[0]), draws: (GeneratorDraws)sample[0]);

            return [new GeneratorDraws(GameFactory.Restore(Tables, game.State()).RandomState)];
        },
        Exempt = new[]
        {
            "Generation._flags",
            "Generation._generator",
            "Generation._heights",
            "Generation._lake",
            "Generation._objects",
            "Generation._resource",
            "Generation._terrain",
            "Layout._height",
            "Layout._lakes",
            "Layout._terrain",
            "Layout._terrainLower",
            "LayoutProblems._lines",
            "MapLayers.Generator",
            "MapLayers.Resource1Total",
            "MapLayers._layers",
        }
            .Select(field =>
                (Field: field, Reason: "it builds a map or reads a layout, which is done before a game starts")
            )
            .Append((Field: "LayoutEntryReader.JobsByName", Reason: "a table of constants, which nothing writes"))
            .Append((Field: "NameTable.Names", Reason: "a table of constants, which nothing writes"))
            .ToDictionary(entry => entry.Field, entry => entry.Reason),
    };

    static RuleTables Tables => MadeProgram.MadeTables();

    [TestMethod]
    public void TheStateHoldsEveryMutableFieldOfTheAdapters()
    {
        var problems = Check.Problems(MutableFields.Of(typeof(GameFactory).Assembly));

        problems.Should().BeEmpty(because: string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void TheStorageOfAFallenCastleAndTheFreeSlotsSurviveTheRestoreAndAreTakenInTheSameOrder()
    {
        var game = CastleFallsTests.Built();
        CastleFallsTests.BuildCastles(game);
        game.Storages.Count.Should().Be(3, because: "the storehouse took its storage behind the two castles'");
        game.TakeCastleDown(1).Should().BeTrue();
        // The fallen castle burns to its end, so its slot of the building table is free too, between the one of the other castle and the watchtower's.
        for (var tick = 0; tick < 12000; tick++)
        {
            game.Tick();
        }

        var restored = GameFactory.Restore(CastleFallsTests.MadeTables(), game.State());

        foreach (var each in new[] { game, restored })
        {
            each.Storages.IsUsed(1).Should().BeFalse(because: "the castle's storage is free");
            each.Storages.IsUsed(2).Should().BeTrue(because: "the storehouse's stands behind it");
            each.Players.FreedCastleItem[1]!.Planks.Should().Be(4, because: "the emergency check still reads it");
            each.Buildings[1].IsFree.Should().BeTrue();
            each.Buildings[2].IsFree.Should().BeFalse();
            each.Enqueue(
                new Command
                {
                    Tick = each.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceBuilding,
                    X = 12,
                    Y = 12,
                    Building = BuildingType.Woodcutter,
                }
            );
            each.Tick();
            each.Buildings[1]
                .Type.Should()
                .Be(BuildingType.Woodcutter, because: "a building takes the first free slot");
        }

        GameStates.Difference(game.State(), restored.State()).Should().BeNull();
        restored.History.BuildingId(1).Should().Be(game.History.BuildingId(1));
    }

    [TestMethod]
    public void TheComparisonOfTwoStatesSeesWhatTheDigestLeavesOut()
    {
        var game = CastleFallsTests.Built();
        var state = game.State();
        var flag = new Command
        {
            Tick = 50,
            Player = 0,
            Kind = CommandKind.PlaceFlag,
            X = 1,
            Y = 1,
        };
        (string Names, GameState Changed)[] changes =
        [
            ("Statistics.Winner", state with { Statistics = state.Statistics with { Winner = 1 } }),
            ("WaitingCommands", state with { WaitingCommands = [flag] }),
            ("Fills", state with { Fills = state.Fills with { Flags = state.Fills.Flags.SetItem(0, 7) } }),
        ];

        foreach (var (names, changed) in changes)
        {
            var other = GameFactory.Restore(CastleFallsTests.MadeTables(), changed);

            other.Digest().Should().Be(game.Digest(), because: $"the digest leaves {names} out");
            GameStates.Difference(state, other.State()).Should().StartWith($"state.{names}");
        }
    }
}
