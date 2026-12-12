using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The goal lists of a computer player's survey (docs/rules/computer-survey.md, "The goal lists"). The values of these tests are made up; the
// attack scorers' tests compare the lists with the emulator's.
[TestClass]
public sealed class GoalListsTests
{
    static GoalEntry[] Entries(GoalLists lists, int goal) =>
        [.. Enumerable.Range(0, GoalLists.Entries).Select(entry => lists[goal, entry])];

    [TestMethod]
    public void ANodeOfAnEntryTakesTheNewScoreEvenWhenItIsLower()
    {
        var lists = new GoalLists();
        lists.Record(27, 500, 4, 5);

        lists.Record(27, 20, 4, 5);

        Entries(lists, 27)
            .Where(entry => entry.X == 4 && entry.Y == 5)
            .Should()
            .ContainSingle()
            .Which.Score.Should()
            .Be(20);
    }

    [TestMethod]
    public void AFullListReplacesItsLeastEntryAndKeepsTheOthers()
    {
        var lists = new GoalLists();
        for (var node = 1; node <= 9; node++)
        {
            lists.Record(30, (ushort)(node * 10), node, 1);
        }

        Entries(lists, 30).Select(entry => (int)entry.Score).Should().BeEquivalentTo([20, 30, 40, 50, 60, 70, 80, 90]);
    }

    [TestMethod]
    public void AScoreBelowTheLeastOfAFullListIsNotRecorded()
    {
        var lists = new GoalLists();
        for (var node = 1; node <= 8; node++)
        {
            lists.Record(30, (ushort)(node * 10), node, 1);
        }

        lists.Record(30, 5, 20, 20);

        Entries(lists, 30).Should().NotContain(entry => entry.X == 20);
    }

    [TestMethod]
    public void AScoreEqualToTheLeastReplacesTheLastOfTheTiedEntries()
    {
        var lists = new GoalLists();
        for (var node = 1; node <= 8; node++)
        {
            lists.Record(3, 7, node, 1);
        }

        lists.Record(3, 7, 20, 20);

        lists[3, 7]
            .Should()
            .Be(
                new GoalEntry
                {
                    Score = 7,
                    X = 20,
                    Y = 20,
                }
            );
    }

    [TestMethod]
    public void TheGoalListsAreIndependent()
    {
        var lists = new GoalLists();

        lists.Record(1, 9, 2, 3);

        Entries(lists, 2).Should().OnlyContain(entry => entry.Score == 0);
    }

    static ContentCatalog CatalogOf(params int?[] codes) =>
        new(
            [],
            codes.Select(
                (code, at) =>
                    new BuildingEntry
                    {
                        Name = $"type-{at}",
                        OriginalCode = code,
                        TieRank = at + 1,
                        Size = BuildingSize.None,
                        Needs = new BuildingNeeds { Planks = 0, Stones = 0 },
                        StandingDoor = 0,
                        ConstructingDoor = 0,
                        EarlyBlowStep = 0,
                        LateBlowStep = 0,
                        SecondFigure = false,
                        IsStorage = false,
                    }
            ),
            []
        );

    [TestMethod]
    public void ATypeWithAnOriginalCodeOfAGoalIsThatGoalAndATypeWithoutOneIsNone()
    {
        var tables = MadeProgram.MadeTables().WithCatalog(CatalogOf(3, null, 24, 25, 0));
        BuildingType Type(int at) => new() { Name = $"type-{at}" };

        Enumerable.Range(0, 5).Select(at => GoalLists.GoalOf(Type(at), tables)).Should().Equal(3, null, 24, null, null);
    }
}
