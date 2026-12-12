using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The build task (docs/rules/computer-build.md) in a game: a computer player with a castle runs the executor's rotation, and the task places what its
// needs choose through the player's commands (ADR 0024). The land is flat, the object tables are those of the original's recordings
// (computer-placement.txt), so trees count in the counters the goal conditions read.
[TestClass]
public sealed class ComputerBuildGameTests
{
    const int CastleX = 22;
    const int CastleY = 18;

    // The construction tests' made-up tables with the object counter table of the recordings' last line. The made-up needs name none for the
    // woodcutter's and the guard hut's site, and a site that needs no good asks for none (its request rank is 0), so the tables here give
    // the woodcutter two planks and the guard hut two planks and a stone.
    static RuleTables Tables()
    {
        var needs = ConstructionTables.Needs();
        needs[2 * TestCatalog.CodeOf(BuildingType.Woodcutter)] = 2;
        needs[2 * TestCatalog.CodeOf(BuildingType.GuardHut)] = 2;
        needs[2 * TestCatalog.CodeOf(BuildingType.GuardHut) + 1] = 1;

        return ConstructionTables.Tables(
            needs: needs,
            objectCounters: new ObjectCounterTable(
                Convert.FromHexString(EmulatorFixture.Load("computer-placement.txt")[0].Lines[^1]["table"])
            )
        );
    }

    static Game World(Action<Map>? seed = null)
    {
        var map = new Map(MapSize.Offered[0]);
        for (var index = 0; index < map.Count; index++)
        {
            map.At(index).Height = 1;
            map.At(index).Upper = Terrain.Lowland;
            map.At(index).Lower = Terrain.Lowland;
        }

        seed?.Invoke(map);
        var tables = Tables();
        var game = GameFactory.Create(
            tables,
            map,
            everyPassTurns: true,
            handsOutGoods: true,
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
                            Intelligence = new Intelligence { Value = 20 },
                        },
                    },
                ],
            }
        );
        game.Sink.Send(
                new Command
                {
                    Tick = 0,
                    Player = 1,
                    Kind = CommandKind.PlaceCastle,
                    X = CastleX,
                    Y = CastleY,
                    Stock = StartStock
                        .At(tables, 0)
                        .ToDictionary(
                            entry => entry.Key,
                            entry => entry.Value + (entry.Key == Good.Plank || entry.Key == Good.Stone ? 20 : 0)
                        ),
                },
                "test"
            )
            .Should()
            .BeTrue();

        return game;
    }

    // A grove of trees west of the castle, two columns wide, as the play script's layout has it.
    static void Grove(Map map)
    {
        for (var y = 16; y <= 21; y++)
        {
            for (var x = 16; x <= 17; x++)
            {
                map.At(x, y).Object = new MapObject { Code = MapObject.FirstTreeCode };
            }
        }
    }

    static void Run(Game game, int ticks, Func<bool>? until = null)
    {
        for (var tick = 0; tick < ticks && until?.Invoke() != true; tick++)
        {
            game.Tick();
        }
    }

    // What the player's block and the world hold, for the message of a failed check.
    static string Describe(Game game)
    {
        var fields = game.Players.FieldsOf(1)!;
        var goals = game.Players.GoalsOf(1)!;
        var lists = string.Join(
            ";",
            Enumerable
                .Range(0, 26)
                .Select(list =>
                    $"{list}:{string.Join(",", Enumerable.Range(0, GoalLists.Entries).Select(entry => goals[list, entry].Score.ToString("x")).Where(score => score != "0"))}"
                )
                .Where(list => !list.EndsWith(':'))
        );

        var settlers = string.Join(
            ",",
            game.Settlers.Where(settler => settler.Player == 1)
                .GroupBy(settler => $"{settler.Job.GetType().Name}/{settler.Activity.GetType().Name}")
                .Select(group => $"{group.Key}x{group.Count()}")
        );

        return $"roads {game.Network.Roads.Count}, flags {game.Flags.Count(f => !f.IsFree)}, sites {string.Join(",", Own(game).Select(b => $"{b.Type.Name}@{b.X},{b.Y}c{b.Constructing}p{b.FillLow}s{b.FillHigh}"))}, settlers {settlers}, tick {game.TickCount}, needs {string.Join(",", fields.Needs.Select(need => need.ToString("x")))}, threshold {fields.BuildThreshold:x}, lists {lists}, buildings {string.Join(",", game.Buildings.Where(b => !b.IsFree).Select(b => $"{b.Type.Name}/{b.Player}"))}";
    }

    static IEnumerable<Building> Own(Game game) =>
        game.Buildings.Where(building =>
            !building.IsFree && building.Player == 1 && building.Type != BuildingType.Castle
        );

    static void Seed(Game game, int list, params (int X, int Y)[] sites)
    {
        foreach (var (x, y) in sites)
        {
            game.Players.GoalsOf(1)!.Record(list, 0xfff0, x, y);
        }
    }

    [TestMethod]
    public void TheTaskTriesTheSitesOfTheChosenGoalAndChangesNothingWhereNoneSuits()
    {
        var game = World();
        Seed(game, 2, (19, 17), (19, 19), (20, 21), (24, 21), (25, 17), (18, 18), (26, 19), (21, 22));

        Run(game, 4000);

        // The need of the woodcutter's goal is 0xffff, the task takes the best site of its list for each try and clears its score, and the flat land
        // without a tree weighs every one at 0 (the rescore), so no site is placed, no flag, no road, and the threshold stays 0.
        var goals = game.Players.GoalsOf(1)!;
        game.Players.FieldsOf(1)!.Needs[1].Should().Be(ushort.MaxValue);
        Enumerable
            .Range(0, GoalLists.Entries)
            .Select(entry => goals[2, entry].Score)
            .Should()
            .OnlyContain(score => score == 0);
        Own(game).Should().BeEmpty();
        game.Network.Roads.Count.Should().Be(0);
        game.Players.FieldsOf(1)!.BuildThreshold.Should().Be(0);
    }

    [TestMethod]
    public void AComputerPlayerPlacesAWoodcutterItsFlagAndARoadAndTheCastlesBuildersComeToTheSite()
    {
        var game = World(Grove);
        Seed(game, 2, (21, 19), (20, 20), (20, 17), (19, 19), (21, 21), (19, 17));

        Run(game, 4000);

        var huts = Own(game).Where(building => building.Type == BuildingType.Woodcutter).ToList();
        huts.Should().NotBeEmpty(Describe(game));
        huts.Should()
            .OnlyContain(
                hut => game.Flags.SlotAt(hut.X + 1, hut.Y + 1) >= 0,
                "each site's flag stands south-east of it"
            );
        game.Network.Roads.Count.Should()
            .BeGreaterThanOrEqualTo(huts.Count, "each flag is joined to the castle's by a road");
        game.Settlers.Count(settler => settler.Player == 1 && settler.Job is Builder && settler.Activity.IsDrawn)
            .Should()
            .BeGreaterThan(0, because: "a builder of the player's own castle is on the way to a site or at work");
        huts.Should()
            .Contain(hut => !hut.Constructing, "the castle's builders finish a site with the planks the castle hands out");
    }
}
