using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;

namespace OpenSettlers.Tests.Computer;

// The build task (docs/rules/computer-build.md) in a game: a computer player with a castle runs the executor's rotation, and the task places what its
// needs choose through the player's commands (ADR 0024). The land is flat, the object tables are those of the original's recordings
// (computer-placement.txt), so trees count in the counters the goal conditions read.
[TestClass]
public sealed class ComputerBuildGameTests
{
    const int CastleX = 22;
    const int CastleY = 18;

    // The construction tests' made-up tables with the object counter table of the recordings' last line. The made-up needs name none for the
    // woodcutter's and the guard hut's site, and a site that needs no good asks for none (its request rank is 0), and the made-up blow
    // steps name none for the guard hut, whose builder then never finishes it, so the tables here give the woodcutter two planks, the guard
    // hut two planks and a stone, and the guard hut the woodcutter's blow steps.
    static RuleTables Tables()
    {
        var needs = ConstructionTables.Needs();
        needs[2 * TestCatalog.CodeOf(BuildingType.Woodcutter)] = 2;
        needs[2 * TestCatalog.CodeOf(BuildingType.GuardHut)] = 2;
        needs[2 * TestCatalog.CodeOf(BuildingType.GuardHut) + 1] = 1;

        var blowSteps = ConstructionTables.BlowSteps();
        blowSteps[2 * TestCatalog.CodeOf(BuildingType.GuardHut)] = 0x1000;
        blowSteps[(2 * TestCatalog.CodeOf(BuildingType.GuardHut)) + 1] = 0x1000;

        return ConstructionTables.Tables(
            needs: needs,
            blowSteps: blowSteps,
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
    public void AComputerPlayerBuildsAGuardHutAKnightOccupiesItAndItsTerritoryGrows()
    {
        var game = World(Grove);
        var castleNodes = game.OwnedNodes(1);

        // The woodcutter's goal needs 0xffff until a woodcutter stands, so the guard hut's goal comes after the first hut is finished. The
        // entry takes the goal of the largest need, and the other goals' needs, which this land and economy leave larger than the guard hut's,
        // scale with their timers: the run holds those timers at 0 (the goals of the woodcutter and the guard hut keep theirs), so the guard
        // hut's goal is the largest once the woodcutter stands.
        Seed(game, 2, (21, 19));
        Seed(game, 11, (28, 18), (28, 16), (28, 20), (27, 14), (27, 22));
        var timers = game.Players.FieldsOf(1)!.GoalTimers;
        Run(
            game,
            100000,
            () =>
            {
                for (var timer = 0; timer < timers.Length; timer++)
                {
                    if (timer != 1 && timer != 10)
                    {
                        timers[timer] = 0;
                    }
                }

                return Own(game).Any(hut => hut.Type == BuildingType.GuardHut && hut.Occupied);
            }
        );

        var hut = Own(game).FirstOrDefault(building => building.Type == BuildingType.GuardHut);
        hut.Should().NotBeNull(Describe(game));
        hut!.Constructing.Should().BeFalse(Describe(game));
        hut.Occupied.Should().BeTrue("a knight of the castle walks in");
        game.Settlers[hut.Knights[0]].Player.Should().Be(1);
        game.OwnedNodes(1).Should().BeGreaterThan(castleNodes, "the first knight grows the territory");
        // The weight counter (+0x116): the castle's 20, and the woodcutter's hut (2) and the guard hut (3) the builders finished (0x43f053).
        game.Players.Weight[1].Should().Be(25u);
    }

    [TestMethod]
    public void AComputerPlayerPlacesAWoodcutterItsFlagAndARoadAndTheCastlesBuildersComeToTheSite()
    {
        var game = World(Grove);
        Seed(game, 2, (21, 19), (20, 20), (20, 17), (19, 19), (21, 21), (19, 17));

        var builderOutside = false;
        Run(
            game,
            4000,
            () =>
            {
                builderOutside |= game.Settlers.Any(settler =>
                    settler.Player == 1 && settler.Job is Builder && settler.Activity.IsDrawn
                );

                return false;
            }
        );

        var huts = Own(game).Where(building => building.Type == BuildingType.Woodcutter).ToList();
        huts.Should().NotBeEmpty(Describe(game));
        huts.Should()
            .OnlyContain(
                hut => game.Flags.SlotAt(hut.X + 1, hut.Y + 1) >= 0,
                "each site's flag stands south-east of it"
            );
        game.Network.Roads.Count.Should()
            .BeGreaterThanOrEqualTo(huts.Count, "each flag is joined to the castle's by a road");
        builderOutside.Should().BeTrue(because: "a builder of the player's own castle goes to a site and works there");
        huts.Should()
            .Contain(
                hut => !hut.Constructing,
                "the castle's builders finish a site with the planks the castle hands out"
            );
    }
}
