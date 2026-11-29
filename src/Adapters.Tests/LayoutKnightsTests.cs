using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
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

    static string Hut(string type, string knights, int x = 13) =>
        $$""" "buildings": [{"type": "{{type}}", "x": {{x}}, "y": 10, "knights": {{knights}}}] """;

    static int KnightsInCastle(Game game) =>
        game.Settlers.Count(settler => settler.Job is Knight && settler.Activity is WaitsInCastle);

    [TestMethod]
    public void TheKnightsComeOutOfTheCastleTheBuildingIsOccupiedAndTheTerritoryGrows()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out var problem);

        Assert.IsNull(problem);
        Assert.AreEqual(
            (1, true, 2),
            (KnightsInCastle(game), game.Buildings[1].Occupied, game.Buildings[1].Knights.Count)
        );
        Assert.IsTrue(game.OwnedNodes(0) > 217);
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

        Assert.AreEqual(217, game.OwnedNodes(0));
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

        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 19,
                Y = 12,
            }
        );
        game.ApplyCommands();

        Assert.AreEqual(flags + 1, game.Flags.Count);
    }

    [TestMethod]
    public void ACountAboveTheLargestRoomIsRefusedNamingTheCountAsked()
    {
        var read = Layout.Read(
            LayoutText.Text(extra: "\n" + Castle + Hut("guard-hut", """{"knight-level-0": 1000}""")),
            "test.jsonc"
        );

        Assert.IsNull(read.Layout);
        StringAssert.Contains(string.Join("; ", read.Problems), "1000 knights are more than the 15");
    }

    // The guard hut at 17,10 (the castle's own claim ends at 18,10) claims the nodes to 23,10; 19,10 to 21,10 are only its.
    [TestMethod]
    public void ANodeOnlyTheOccupiedBuildingClaimsTakesASiteAndABuilding()
    {
        var unoccupied = Apply(Castle, """ "buildings": [{"type": "guard-hut", "x": 17, "y": 10}] """, out _);
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 1}""", x: 17), out _);

        Assert.AreEqual(
            0,
            BuildSite.Evaluate(unoccupied.Tables, unoccupied.Map, 21, 10, 0, true, unoccupied.Buildings).Site
        );
        Assert.IsTrue(BuildSite.Evaluate(game.Tables, game.Map, 21, 10, 0, true, game.Buildings).Site >= 3);

        var buildings = game.Buildings.Count;
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = 21,
                Y = 10,
                Building = BuildingType.Woodcutter,
            }
        );
        game.ApplyCommands();
        Assert.AreEqual(buildings + 1, game.Buildings.Count);
    }

    [TestMethod]
    public void ARoadIsAcceptedBetweenTwoFlagsOnNodesTheOccupiedBuildingClaimed()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 1}""", x: 17), out _);
        var roads = game.Network.Roads.Count;
        foreach (var x in new[] { 19, 21 })
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = x,
                    Y = 10,
                }
            );
        }
        game.ApplyCommands();

        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.BuildRoad,
                X = 19,
                Y = 10,
                Directions = [0, 0],
            }
        );
        game.ApplyCommands();

        Assert.AreEqual(roads + 1, game.Network.Roads.Count);
    }

    // The exporter's words for a guard hut with two knights inside: bit 4 of the status, the count in the high nibble of the fill, the
    // slot of the knight that went in last at the word 10, and for each knight the slot of the one before him at the settler's word 14.
    [TestMethod]
    public void AnOccupiedBuildingIsExportedWithItsKnightsAndEachKnightWithTheOneBeforeHim()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _);
        var hut = game.Buildings[1];
        var (first, last) = (hut.Knights[0], hut.Knights[1]);
        var lastWord = SettlerEncoder.Fields(game.Settlers[last], game.Tables.Catalog);
        var firstWord = SettlerEncoder.Fields(game.Settlers[first], game.Tables.Catalog);

        Assert.AreEqual(0x10, BuildingEncoder.Status(hut) & 0x10);
        Assert.AreEqual(0x20, BuildingEncoder.Fill(hut) & 0xf0);
        Assert.AreEqual(last, BuildingEncoder.Worker(hut));
        Assert.AreEqual(first, lastWord.Heading | (lastWord.Next << 8));
        Assert.AreEqual(0, firstWord.Heading | (firstWord.Next << 8));
    }

    [TestMethod]
    public void TheKnightsInsideChangeTheDigest()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _);
        var inside = game.Digest();

        game.Buildings[1].Knights.Clear();

        Assert.AreNotEqual(inside, game.Digest());
    }

    [TestMethod]
    public void ALayoutWithKnightsHasAnotherDigestThanTheSameLayoutWithout()
    {
        var with = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _).Digest();
        var without = Apply(Castle, """ "buildings": [{"type": "guard-hut", "x": 13, "y": 10}] """, out _).Digest();

        Assert.AreNotEqual(with, without);
    }

    // Where the count of a player's owned nodes differs from the nodes the map holds for him, the term mixes the count in; where it agrees,
    // the term leaves the hash as it is.
    [TestMethod]
    public void TheOwnedNodesTermMixesInAPlayersCountOnlyWhereItDiffersFromTheMapsNodes()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _);
        var agreeing = 0UL;
        GameDigest.MixOwnedNodes(game, ref agreeing);

        game.Map.At(10, 10).Owner = Owner.Nobody;
        var stale = 0UL;
        GameDigest.MixOwnedNodes(game, ref stale);

        Assert.AreEqual(0UL, agreeing);
        Assert.AreNotEqual(0UL, stale);
    }

    // The game holds no seam to its territory's counts, so the test reaches the territory's private count array through the
    // game's parts.
    [TestMethod]
    public void ADigestMixesInAnOwnedNodeCountThatNoLongerAgreesWithTheMap()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _);
        var agreeing = game.Digest();

        var parts = typeof(Game).GetField("_parts", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!;
        var territory = parts.GetType().GetProperty("Territory")!.GetValue(parts)!;
        var owned = (int[])territory.GetType().GetField("_owned", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(territory)!;
        for (var player = 0; player < owned.Length; player++)
        {
            owned[player]++;
        }

        Assert.AreNotEqual(agreeing, game.Digest());
    }

    // The emulator case of the castle at 15,5 and then a guard hut at 19,8, a watchtower at 12,8, and a large castle at 17,12 (each on a
    // node the territory so far owns, so a layout can place it), each with knights from the castle. The map's owners and the owned-node count after each building are the
    // ones the emulator's update gives (territory-updates.txt), whose changed nodes are replayed one update after the other.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [TestCategory(Needs.Install)]
    public void TheMilitaryBuildingsOfALayoutGiveTheOwnersAndCountsOfTheEmulator(int buildings)
    {
        var steps = "b:15,5,18,0,0;u:15,5;b:19,8,b,0,10;u:19,8;b:12,8,15,0,10;u:12,8;b:17,12,16,0,10;u:17,12";
        var expected = TerritoryUpdateTests
            .Cases.Select(row => ((string)row[0], (string)row[1]))
            .Single(row => row.Item1.EndsWith(steps))
            .Item2.Split('\n');
        var types = new[] { ("guard-hut", 19, 8), ("watchtower", 12, 8), ("large-castle", 17, 12) };
        var text = string.Join(
            ", ",
            types
                .Take(buildings)
                .Select(t =>
                    $$$"""{"type": "{{{t.Item1}}}", "x": {{{t.Item2}}}, "y": {{{t.Item3}}}, "knights": {"knight-level-0": 2}}"""
                )
        );
        var read = Layout.Read(
            LayoutText.Text(
                extra: $$$"""
                "castle": {"x": 15, "y": 5, "settlers": {"knight-level-0": 10}},
                "buildings": [{{{text}}}]
                """
            ),
            "test.jsonc"
        );
        Assert.AreEqual(0, read.Problems.Count, string.Join("; ", read.Problems));
        var game = GameFactory.Create(TestProgram.Tables(), read.Layout!.BuildMap());

        Assert.IsNull(read.Layout.Apply(game));

        var owners = new Dictionary<int, int>();
        foreach (
            var node in expected
                .Take(buildings + 1)
                .SelectMany(line => line.Split("changed=")[1].Split(';', System.StringSplitOptions.RemoveEmptyEntries))
        )
        {
            var (at, owner) = (node.Split(':')[0].Split(','), node.Split(':')[1]);
            owners[
                int.Parse(at[1], CultureInfo.InvariantCulture) * 32 + int.Parse(at[0], CultureInfo.InvariantCulture)
            ] = int.Parse(owner, CultureInfo.InvariantCulture);
        }

        var counts = expected[buildings].Split("counts=")[1].Split(' ')[0].Split(',').Select(int.Parse).ToArray();
        CollectionAssert.AreEqual(
            Enumerable.Range(0, 32 * 32).Select(index => owners.GetValueOrDefault(index)).ToArray(),
            Enumerable.Range(0, 32 * 32).Select(index => game.Map.At(index).Owner.Code).ToArray()
        );
        Assert.AreEqual(counts[0], game.OwnedNodes(0));
    }
}
