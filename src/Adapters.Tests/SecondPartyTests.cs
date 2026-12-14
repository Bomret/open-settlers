using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A layout's second party (docs/rules/military-buildings.md, "A second party's buildings"): military buildings of player 1 with knights
// created inside them, as the original's mission start places a mission enemy. The map is flat grass: the castle of player 0 stands at 10,10.
[TestClass]
public sealed class SecondPartyTests
{
    const string Castle = """ "castle": {"x": 10, "y": 10}, """;

    static Game Apply(string castle, string buildings, out string? problem, GameStart? setup = null)
    {
        var read = Layout.Read(LayoutText.Text(extra: "\n" + castle + buildings), "test.jsonc");
        read.Problems.Count.Should().Be(0, because: string.Join("; ", read.Problems));
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var tables = new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            catalog: TestCatalog.StandIn(TestCatalog.Buildings())
        );
        var game = GameFactory.Create(tables, read.Layout!.BuildMap(), setup: setup ?? read.Layout.Setup);
        problem = read.Layout.Apply(game);

        return game;
    }

    static string Enemy(string type, string extra = "", int x = 24, int y = 20) =>
        $$""" "buildings": [{"type": "{{type}}", "x": {{x}}, "y": {{y}}, "player": 1{{extra}}}] """;

    [TestMethod]
    public void ABuildingWithoutKnightsIsFilledToItsRoomWithLevelZeroKnightsInTheMissionState()
    {
        var game = Apply(Castle, Enemy("guard-hut"), out var problem);

        problem.Should().BeNull();
        var hut = game.Buildings[1];
        hut.Player.Should().Be(1);
        hut.Knights.Count.Should().Be(3);
        hut.Knights.All(slot =>
                game.Settlers[slot] is { Job: Knight { Level: 0 }, Player: 1, Timer: 6000 } settler
                && settler.Activity is KnightInside { Post: KnightPost.GuardHut }
            )
            .Should()
            .BeTrue();
    }

    [TestMethod]
    [DataRow("guard-hut", 3, KnightPost.GuardHut)]
    [DataRow("watchtower", 6, KnightPost.Watchtower)]
    [DataRow("large-castle", 12, KnightPost.LargeCastle)]
    public void EachTypeFillsItsRoomInItsState(string type, int room, KnightPost post)
    {
        var game = Apply(Castle, Enemy(type), out var problem);

        problem.Should().BeNull();
        game.Buildings[1]
            .Knights.Select(slot => game.Settlers[slot].Activity)
            .Should()
            .AllSatisfy(activity => activity.Should().BeOfType<KnightInside>().Which.Post.Should().Be(post))
            .And.HaveCount(room);
    }

    [TestMethod]
    public void AStatedListOfLevelsPlacesThoseKnights()
    {
        var game = Apply(
            Castle,
            Enemy("guard-hut", """, "knights": {"knight-level-2": 1, "knight-level-0": 1}"""),
            out _
        );

        game.Buildings[1].Knights.Select(slot => game.Settlers[slot].Job).Should().Equal(new Knight(2), new Knight(0));
    }

    [TestMethod]
    public void TheSecondPartysKnightsAreItsOwnAndTheCastleLosesNone()
    {
        var game = Apply(Castle, Enemy("guard-hut"), out _);

        game.Settlers.Count(settler => settler.Job is Knight && settler.Activity is WaitsInCastle).Should().Be(3);
        game.Players.Strength[1].Should().Be(3);
        game.Players.KnightsAt[1][0].Should().Be(3);
        game.Players.Strength[0]
            .Should()
            .Be(3, because: "the castle's three first knights are counted as the player's own");
    }

    [TestMethod]
    public void TheOccupiedBuildingClaimsTerritoryForTheSecondParty()
    {
        var game = Apply(Castle, Enemy("guard-hut"), out _);

        // The made-up claim of a guard hut (the stand-in's table, TestCatalog) over the flat map.
        game.OwnedNodes(1).Should().Be(122);
        game.Map.At(24, 20).Owner.Should().Be(Owner.Player(1));
        game.OwnedNodes(0).Should().Be(217);
    }

    [TestMethod]
    public void WhereTheClaimsMeetEachNodeGoesToTheHigherWeightAndThePartyKeepsItsCastlesNode()
    {
        // The made-up claim of a large castle reaches 8 nodes, so a large castle at 20,10 reaches the castle's own nodes at 12.
        var game = Apply(Castle, Enemy("large-castle", x: 20, y: 10), out var problem);

        problem.Should().BeNull();
        game.Map.At(10, 10).Owner.Should().Be(Owner.Player(0));
        game.Map.At(20, 10).Owner.Should().Be(Owner.Player(1));
        (game.OwnedNodes(0) + game.OwnedNodes(1))
            .Should()
            .Be(Enumerable.Range(0, game.Map.Count).Count(index => !game.Map.At(index).Owner.IsNobody));
    }

    [TestMethod]
    [DataRow("""{"type": "guard-hut", "x": 24, "y": 20, "player": 4}""", "player 4 is no player of the game")]
    [DataRow("""{"type": "guard-hut", "x": 24, "y": 20, "player": "1"}""", "player \"1\" is no player of the game")]
    [DataRow("""{"type": "guard-hut", "x": 24, "y": 20, "player": -1}""", "player -1 is no player of the game")]
    public void APlayerTheGameDoesNotHaveIsRefusedWithTheEntryNamed(string entry, string reason)
    {
        var read = Layout.Read(
            LayoutText.Text(extra: "\n" + Castle + $$""" "buildings": [{{entry}}] """),
            "test.jsonc"
        );

        read.Layout.Should().BeNull();
        string.Join("; ", read.Problems).Should().StartWith("test.jsonc: buildings[0]: ").And.Contain(reason);
    }

    [TestMethod]
    public void ACastleForTheSecondPartyIsRefused()
    {
        var game = Apply(Castle, Enemy("castle"), out var problem);

        problem.Should().StartWith("test.jsonc: buildings[0]: ");
        game.Buildings.Count.Should().Be(1);
    }

    [TestMethod]
    public void ANonMilitaryTypeForTheSecondPartyIsRefusedAndNothingIsPlaced()
    {
        var game = Apply(Castle, Enemy("woodcutter-hut"), out var problem);

        problem.Should().StartWith("test.jsonc: buildings[0]: ").And.Contain("no military building");
        (game.Buildings.Count, game.OwnedNodes(1), game.Flags.Count).Should().Be((1, 0, 1));
    }

    [TestMethod]
    public void MoreKnightsThanTheRoomAreRefusedAndNothingIsPlaced()
    {
        var game = Apply(Castle, Enemy("guard-hut", """, "knights": {"knight-level-0": 4}"""), out var problem);

        problem.Should().StartWith("test.jsonc: buildings[0]: ").And.Contain("more than the 3 that the guard-hut");
        (game.Buildings.Count, game.OwnedNodes(1), game.Settlers.Count).Should().Be((1, 0, 20));
    }

    [TestMethod]
    public void ANodeTheOtherPartyOwnsIsRefusedAndTheSeededNodesGoBack()
    {
        var game = Apply(Castle, Enemy("guard-hut", x: 12, y: 10), out var problem);

        problem.Should().StartWith("test.jsonc: buildings[0]: ").And.Contain("the other party owns it");
        (game.Buildings.Count, game.OwnedNodes(1)).Should().Be((1, 0));
        game.OwnedNodes(0).Should().Be(217);
    }

    [TestMethod]
    public void ANodeWhereTheShapeRefusesTheBuildingChangesNothingBeyondTheBuildingBefore()
    {
        const string First = """{"type": "guard-hut", "x": 24, "y": 20, "player": 1}""";
        var alone = Apply(Castle, $$""" "buildings": [{{First}}] """, out _);
        var game = Apply(
            Castle,
            $$$""" "buildings": [{{{First}}}, {"type": "guard-hut", "x": 25, "y": 20, "player": 1}] """,
            out var problem
        );

        problem.Should().StartWith("test.jsonc: buildings[1]: ").And.Contain("no site for a building");
        (game.Buildings.Count, game.OwnedNodes(1), game.Flags.Count, game.Settlers.Count, game.Digest())
            .Should()
            .Be((alone.Buildings.Count, alone.OwnedNodes(1), alone.Flags.Count, alone.Settlers.Count, alone.Digest()));
    }

    [TestMethod]
    public void WithNoRoomInTheSettlerTableForTheKnightsNothingIsPlaced()
    {
        // The map of size 1 holds a table of 2000 settlers, the game one less (SettlerTable.IsFull).
        var most = SettlerTable.SizeOf(Layout.Read(LayoutText.Text()).Layout!.Size) - 2;
        var castle = $$$""" "castle": {"x": 10, "y": 10, "settlers": {"jobless": {{{most - 2}}}}}, """;
        var without = Apply(castle, "", out _);

        var game = Apply(castle, Enemy("guard-hut"), out var problem);

        problem.Should().StartWith("test.jsonc: buildings[0]: ").And.Contain("settler table has room for");
        // The setup gave the second party its settings at the start, so the refusing game is compared with a game of the same setup that
        // got no building entry: nothing of the entry stays behind.
        var setup = Layout.Read(LayoutText.Text(extra: "\n" + castle + Enemy("guard-hut")), "test.jsonc").Layout!.Setup;
        game.Digest().Should().Be(Apply(castle, "", out _, setup).Digest());
        (game.Buildings.Count, game.OwnedNodes(1), game.Settlers.Count).Should().Be((1, 0, without.Settlers.Count));
    }

    [TestMethod]
    public void WithExactlyEnoughRoomInTheSettlerTableTheKnightsAreCreated()
    {
        var most = SettlerTable.SizeOf(Layout.Read(LayoutText.Text()).Layout!.Size) - 2;
        var probe = Apply($$$""" "castle": {"x": 10, "y": 10, "settlers": {"jobless": {{{most - 2}}}}}, """, "", out _);
        // The guard hut takes 3 knights: leave the table exactly 3 places.
        var jobless = most - 2 - (3 - probe.SettlerRoom);
        var castle = $$$""" "castle": {"x": 10, "y": 10, "settlers": {"jobless": {{{jobless}}}}}, """;

        var game = Apply(castle, Enemy("guard-hut"), out var problem);

        problem.Should().BeNull();
        (game.Buildings[1].Knights.Count, game.SettlerRoom).Should().Be((3, 0));
    }

    [TestMethod]
    public void TheSameNodeTwiceIsRefusedWhateverThePlayer()
    {
        var read = Layout.Read(
            LayoutText.Text(
                extra: "\n"
                    + Castle
                    + """ "buildings": [{"type": "guard-hut", "x": 24, "y": 20, "player": 1}, {"type": "guard-hut", "x": 24, "y": 20}] """
            ),
            "test.jsonc"
        );

        read.Layout.Should().BeNull();
        string.Join("; ", read.Problems).Should().Be("test.jsonc: buildings[1]: repeats buildings[0]");
    }

    [TestMethod]
    public void ACommandForPlayerOneChangesNothing()
    {
        var game = Apply(Castle, Enemy("guard-hut"), out _);
        var (revision, digest) = (game.Revision, game.Digest());

        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 1,
                Kind = CommandKind.PlaceFlag,
                X = 13,
                Y = 10,
            }
        );
        game.ApplyCommands();

        (game.Revision, game.Digest()).Should().Be((revision, digest));
    }

    // The observable rule holds without the player guard of CastleRoster.RequestKnight too: no road joins the building to the castle, as the road
    // building refuses every node the player does not own (RoadBuilding), so the route check fails first. The guard keeps a second party's building
    // from taking a knight should a route ever reach it; this test cannot tell the guard from the missing route.
    [TestMethod]
    public void ABuildingWithFewerKnightsThanItWantsGetsNoneAndTheCastleLosesNone()
    {
        var game = Apply(Castle, Enemy("large-castle", """, "knights": {"knight-level-0": 1}""", x: 20, y: 14), out _);
        var waiting = game.Settlers.Count(settler => settler.Job is Knight && settler.Activity is WaitsInCastle);

        for (var pass = 0; pass < 200; pass++)
        {
            game.Tick();
        }

        var building = game.Buildings[1];
        (building.Knights.Count, building.KnightsComing).Should().Be((1, 0));
        game.Settlers.Count(settler => settler.Job is Knight && settler.Activity is WaitsInCastle).Should().Be(waiting);
    }

    [TestMethod]
    public void TheSecondPartyChangesTheDigestAndTheSameLayoutGivesTheSameDigest()
    {
        var without = Apply(Castle, "", out _).Digest();
        var with = Apply(Castle, Enemy("guard-hut"), out _).Digest();

        with.Should().NotBe(without);
        Apply(Castle, Enemy("guard-hut"), out _).Digest().Should().Be(with);
    }

    // The knights of a second party tell its games apart; the knights of an economy player of the game do not.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AKnightOfPlayer1ChangesTheDigestOfASecondPartyAndNotOfAnEconomyPlayer(bool secondParty)
    {
        var setup = new GameStart
        {
            Players = [new PlayerSetup { Player = 0 }, new PlayerSetup { Player = 1, SecondParty = secondParty }],
        };
        var game = Apply(Castle, "", out _, setup);
        var before = game.Digest();

        game.Players.KnightMade(1);

        (game.Digest() != before).Should().Be(secondParty);
    }

    // The item's 14 bytes without what the engine does not hold as the original does: the flag slot, and the head of the knights' list (the
    // original's slots are one higher than the engine's). The status byte holds the enemy distance as the original's scan writes it.
    static string Normal(string item) => item[..12] + item[16..20] + item[24..];

    // The emulator's run of the mission placement 0x41f2d2 (mission-placements.txt) for the buildings of its command.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheMissionPlacementsGiveTheKnightsCountsAndOwnersOfTheEmulator()
    {
        var lines = RecordingLines.WithoutSlashComments("mission-placements.txt").ToList();
        var command = lines.Single(line => line.StartsWith("# ", StringComparison.Ordinal)).Split(' ')[2].Split(':');
        MapSize.TryFromValue(int.Parse(command[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = command[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var tables = TestProgram.Tables();
        var map = MapGenerator.Generate(
            tables,
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var game = GameFactory.Create(
            tables,
            map,
            int.Parse(command[3], CultureInfo.InvariantCulture),
            setup: Setups.ReplayWithSecondParty()
        );
        var castle = command[4].Split(',').Select(int.Parse).ToArray();
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = castle[0],
                Y = castle[1],
            }
        );
        game.ApplyCommands();
        var types = new Dictionary<int, BuildingType>
        {
            [11] = BuildingType.GuardHut,
            [21] = BuildingType.Watchtower,
            [22] = BuildingType.LargeCastle,
        };
        var width = map.Size.Width;
        var owners = Enumerable
            .Range(0, map.Count)
            .ToDictionary(index => index, index => game.Map.At(index).Owner.Code);

        foreach (var line in lines.Where(line => line.StartsWith("building=", StringComparison.Ordinal)))
        {
            var fields = line.Split(' ').Select(field => field.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
            var at = fields["building"].Split(',').Select(int.Parse).ToArray();

            game.PlaceFinishedBuilding(types[at[2]], at[0], at[1], 1).Should().BeTrue();
            game.StandKnightsInBuilding(at[0], at[1], null).Should().BeNull();

            var building = game.Buildings[^1];
            var item = WorkerBytes.Hex(building, width)[..28];
            var fill = BuildingEncoder.Fill(building);
            item =
                item[..16]
                + (fill & 0xff).ToString("X2", CultureInfo.InvariantCulture)
                + (fill >> 8).ToString("X2", CultureInfo.InvariantCulture)
                + item[20..];
            Normal(item).Should().Be(Normal(fields["item"]));

            var recorded = fields["knights"].Split(',');
            building.Knights.Count.Should().Be(recorded.Length);
            // The knights from the last created: each 16 bytes but the link to the one before (bytes 14 and 15).
            building
                .Knights.AsEnumerable()
                .Reverse()
                .Select(slot => WorkerBytes.Hex(game.Settlers[slot], width)[..28])
                .Should()
                .Equal(recorded.Select(knight => knight[..28]));

            var counts = fields["counts"].Split(',').Select(int.Parse).ToArray();
            Enumerable.Range(0, 4).Select(game.OwnedNodes).Should().Equal(counts);
            game.Players.Strength[1].Should().Be(int.Parse(fields["made"], CultureInfo.InvariantCulture));
            game.Players.KnightsAt[1][0].Should().Be(int.Parse(fields["held"], CultureInfo.InvariantCulture));

            foreach (var node in fields["changed"].Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var (xy, owner) = (node.Split(':')[0].Split(','), node.Split(':')[1]);
                owners[
                    int.Parse(xy[1], CultureInfo.InvariantCulture) * width
                        + int.Parse(xy[0], CultureInfo.InvariantCulture)
                ] = int.Parse(owner, CultureInfo.InvariantCulture);
            }
        }

        Enumerable
            .Range(0, map.Count)
            .Select(index => game.Map.At(index).Owner.Code)
            .Should()
            .Equal(Enumerable.Range(0, map.Count).Select(index => owners[index]));
    }
}
