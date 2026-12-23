using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Tests.Military;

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
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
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

        problem.Should().BeNull();
        (((int, bool, int))((KnightsInCastle(game), game.Buildings[1].Occupied, game.Buildings[1].Knights.Count)))
            .Should()
            .Be((1, true, 2));
        (game.OwnedNodes(0) > 217).Should().BeTrue();
    }

    [TestMethod]
    public void TheKnightsInsideStandInTheStateOfTheMissionStart()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _);

        var inside = game.Buildings[1].Knights.Select(slot => game.Settlers[slot].Activity).ToList();

        inside.All(activity => activity is KnightInside { Post: KnightPost.GuardHut }).Should().BeTrue();
    }

    [TestMethod]
    public void ABuildingWithoutKnightsClaimsNothing()
    {
        var game = Apply(Castle, """ "buildings": [{"type": "guard-hut", "x": 13, "y": 10}] """, out _);

        game.OwnedNodes(0).Should().Be(217);
    }

    [TestMethod]
    public void MoreKnightsThanTheBuildingsRoomAreRefusedNamingTheRoom()
    {
        _ = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 4}"""), out var problem);

        problem.Should().Contain("more than the 3 that the guard-hut has room for");
    }

    [TestMethod]
    public void MoreKnightsThanTheCastleHoldsAreRefusedNamingTheCount()
    {
        _ = Apply(
            """ "castle": {"x": 10, "y": 10, "settlers": {"knight-level-0": 1}}, """,
            Hut("guard-hut", """{"knight-level-0": 2}"""),
            out var problem
        );

        problem.Should().Contain("more than the 1 that the castle holds");
    }

    [TestMethod]
    public void KnightsOnABuildingThatIsNoMilitaryTypeAreRefused()
    {
        _ = Apply(Castle, Hut("woodcutter-hut", """{"knight-level-0": 1}"""), out var problem);

        problem.Should().Contain("has room for no knights");
    }

    [TestMethod]
    public void TheSameLayoutGivesTheSameDigestTwice()
    {
        var first = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _).Digest();
        var second = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _).Digest();

        second.Should().Be(first);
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

        game.Flags.Count.Should().Be(flags + 1);
    }

    [TestMethod]
    public void ACountAboveTheLargestRoomIsRefusedNamingTheCountAsked()
    {
        var read = Layout.Read(
            LayoutText.Text(extra: "\n" + Castle + Hut("guard-hut", """{"knight-level-0": 1000}""")),
            "test.jsonc"
        );

        read.Layout.Should().BeNull();
        string.Join("; ", read.Problems).Should().Contain("1000 knights are more than the 15");
    }

    // The guard hut at 17,10 (the castle's own claim ends at 18,10) claims the nodes to 23,10; 19,10 to 21,10 are only its.
    [TestMethod]
    public void ANodeOnlyTheOccupiedBuildingClaimsTakesASiteAndABuilding()
    {
        var unoccupied = Apply(Castle, """ "buildings": [{"type": "guard-hut", "x": 17, "y": 10}] """, out _);
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 1}""", x: 17), out _);

        BuildSite
            .Evaluate(unoccupied.Tables, unoccupied.Map, 21, 10, 0, true, unoccupied.Buildings)
            .Site.Should()
            .Be(SiteClass.None);
        (BuildSite.Evaluate(game.Tables, game.Map, 21, 10, 0, true, game.Buildings).Site.FitsSmall()).Should().BeTrue();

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
        game.Buildings.Count.Should().Be(buildings + 1);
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

        game.Network.Roads.Count.Should().Be(roads + 1);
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

        (BuildingEncoder.Status(hut) & 0x10).Should().Be(0x10);
        (BuildingEncoder.Fill(hut) & 0xf0).Should().Be(0x20);
        BuildingEncoder.Worker(hut).Should().Be(last);
        (lastWord.Heading | (lastWord.Next << 8)).Should().Be(first);
        (firstWord.Heading | (firstWord.Next << 8)).Should().Be(0);
    }

    [TestMethod]
    public void TheKnightsInsideChangeTheDigest()
    {
        var game = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _);
        var inside = game.Digest();

        game.Buildings[1].Knights.Clear();

        game.Digest().Should().NotBe(inside);
    }

    [TestMethod]
    public void ALayoutWithKnightsHasAnotherDigestThanTheSameLayoutWithout()
    {
        var with = Apply(Castle, Hut("guard-hut", """{"knight-level-0": 2}"""), out _).Digest();
        var without = Apply(Castle, """ "buildings": [{"type": "guard-hut", "x": 13, "y": 10}] """, out _).Digest();

        without.Should().NotBe(with);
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

        agreeing.Should().Be(0UL);
        stale.Should().NotBe(0UL);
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
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var game = GameFactory.Create(TestProgram.Tables(), read.Layout!.BuildMap(), setup: GameStart.Replay);

        read.Layout.Apply(game).Should().BeNull();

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
        Enumerable
            .Range(0, 32 * 32)
            .Select(index => game.Map.At(index).Owner.Code)
            .ToArray()
            .Should()
            .Equal([.. Enumerable.Range(0, 32 * 32).Select(index => owners.GetValueOrDefault(index))]);
        game.OwnedNodes(0).Should().Be(counts[0]);
    }
}
