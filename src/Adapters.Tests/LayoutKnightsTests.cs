using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A finished military building's `knights` key: the castle's own knights go inside, the building is occupied, and the territory grows
// (docs/rules/territory.md). The map is flat grass: the castle stands at 10,10 with its flag at 11,11; the made-up room of a guard hut is 3.
[TestClass]
public sealed class LayoutKnightsTests
{
    const string Castle = """ "castle": {"x": 10, "y": 10}, """;

    static Game Apply(string castle, string building, out string? problem)
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + castle + building), "test.jsonc");
        Assert.AreEqual(0, read.Problems.Count, string.Join("; ", read.Problems));
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var tables = new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings())
        );
        var game = GameFactory.Create(tables, read.Layout!.BuildMap());
        problem = read.Layout.Apply(game);

        return game;
    }

    static string Hut(string type, string knights) =>
        $$""" "buildings": [{"type": "{{type}}", "x": 13, "y": 10, "knights": {{knights}}}] """;

    static int KnightsInCastle(Game game) =>
        game.Settlers.Count(settler => settler.Job is Knight && settler.Activity is WaitsInCastle);

    [TestMethod]
    public void TheKnightsComeOutOfTheCastleTheBuildingIsOccupiedAndTheTerritoryGrows()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out var problem);

        Assert.IsNull(problem);
        Assert.AreEqual((1, true, 2), (KnightsInCastle(game), game.Buildings[1].Occupied, game.Buildings[1].Knights.Count));
        Assert.IsTrue(game.Territory.OwnedNodes(0) > 217);
    }

    [TestMethod]
    public void TheKnightsInsideStandInTheStateOfTheMissionStart()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _);

        var inside = game.Buildings[1].Knights.Select(slot => game.Settlers[slot].Activity).ToList();

        Assert.IsTrue(inside.All(activity => activity is KnightInside { StateCode: 0x46 }));
    }

    [TestMethod]
    public void ABuildingWithoutKnightsClaimsNothing()
    {
        var game = Apply(Castle, """ "buildings": [{"type": "guard-hut", "x": 13, "y": 10}] """, out _);

        Assert.AreEqual(217, game.Territory.OwnedNodes(0));
    }

    [TestMethod]
    public void MoreKnightsThanTheBuildingsRoomAreRefusedNamingTheRoom()
    {
        _ = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 4}"""), out var problem);

        StringAssert.Contains(problem, "more than the 3 that the guard-hut has room for");
    }

    [TestMethod]
    public void MoreKnightsThanTheCastleHoldsAreRefusedNamingTheCount()
    {
        _ = Apply(
            """ "castle": {"x": 10, "y": 10, "settlers": {"knight-level-0": 1}}, """,
            Hut("guard-hut", """{"knight-level-0": 2}"""),
            out var problem
        );

        StringAssert.Contains(problem, "more than the 1 that the castle holds");
    }

    [TestMethod]
    public void KnightsOnABuildingThatIsNoMilitaryTypeAreRefused()
    {
        _ = Apply(Castle, Hut("woodcutter-hut", """{"knight-level-0": 1}"""), out var problem);

        StringAssert.Contains(problem, "has room for no knights");
    }

    [TestMethod]
    public void TheSameLayoutGivesTheSameDigestTwice()
    {
        var first = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _).Digest();
        var second = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _).Digest();

        Assert.AreEqual(first, second);
    }

    [TestMethod]
    public void AFlagIsAcceptedOnANodeTheOccupiedBuildingClaimed()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 1}"""), out _);
        var flags = game.Flags.Count;

        game.Enqueue(new Command { Tick = 0, Player = 0, Kind = CommandKind.PlaceFlag, X = 19, Y = 12 });
        game.ApplyCommands();

        Assert.AreEqual(flags + 1, game.Flags.Count);
    }
}
