using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The geologist's sending, search, test, signs, and return (docs/rules/geologist.md) on made-up tables and the bench's flat map, with no
// install. The castle stands at 15,5 with its flag at 16,6 and a road east to the flag 18,6, where the geologist is sent; the flag 15,9
// has no road. The replays of the original's walks are in src/Adapters.Tests (GeologistWalkTests, which need the install).
[TestClass]
public sealed class GeologistTests
{
    const int FlagX = 18;
    const int FlagY = 6;

    // A world with the castle, its flag, a road to the flag 18,6, and the flag 15,9 that no road reaches. Applied at the tick 0 with no
    // pass run, so no settler waits in the castle yet.
    static Game Built(bool everyPassTurns = false)
    {
        var game = GameBench.Create(ConstructionTables.Tables(stepTime: 100), GameBench.Flat(), everyPassTurns);
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, FlagX, FlagY).Should().BeTrue();
        GameBench.Apply(game, CommandKind.PlaceFlag, 15, 9).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [0, 0]).Should().BeTrue();

        return game;
    }

    // The same world after the castle's settlers have entered their lists, with hammers in the stock.
    static Game Ready(int hammers = 2, bool everyPassTurns = false)
    {
        var game = Built(everyPassTurns);
        GameBench.Run(game, 20);
        while (game.CastleStock.Count(ConstructionTables.BuilderTool) < hammers)
        {
            game.CastleStock.Add(ConstructionTables.BuilderTool);
        }

        while (game.CastleStock.Count(ConstructionTables.BuilderTool) > hammers)
        {
            game.CastleStock.Take(ConstructionTables.BuilderTool);
        }

        return game;
    }

    // Every node with no object and no link is mountain with the deposit given: a type 0 and amount 0 is no deposit byte.
    static void Mountain(Game game, int type, int amount)
    {
        for (var index = 0; index < game.Map.Count; index++)
        {
            ref var node = ref game.Map.At(index);
            node.Upper = new Terrain { Code = 11 };
            node.Lower = new Terrain { Code = 11 };
            if (node.Link is null)
            {
                node.DepositType = type;
                node.DepositAmount = amount;
            }
        }
    }

    static bool Click(Game game, int x, int y, int player = 0)
    {
        var revision = game.Revision;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = player,
                Kind = CommandKind.SendGeologist,
                X = x,
                Y = y,
            }
        );
        game.ApplyCommands();

        return game.Revision > revision;
    }

    static Settler Sent(Game game) =>
        game.Settlers.Single(settler =>
            settler.Job == new Geologist() && settler.Activity is Leaving { Errand: ToFlag }
        );

    static IEnumerable<(int X, int Y, MapObject Object)> Signs(Game game) =>
        Enumerable
            .Range(0, game.Map.Count)
            .Where(index => game.Map.At(index).Object.Kind == MapObjectKind.Sign)
            .Select(index => (index % game.Map.Size.Width, index / game.Map.Size.Width, game.Map.At(index).Object));

    // Ticks until the condition holds or the limit passes, and tells whether it held.
    static bool Until(Game game, System.Func<bool> condition, int limit = 20000)
    {
        for (var tick = 0; tick < limit && !condition(); tick++)
        {
            game.Tick();
        }

        return condition();
    }

    // What a refusal leaves unchanged: the settlers' activities, the stock of hammers, the settlers leaving, and the changes applied.
    static (string, int, int, int) Unchanged(Game game) =>
        (
            string.Join(',', game.Settlers.Select(settler => settler.Activity.Code)),
            game.CastleStock.Count(ConstructionTables.BuilderTool),
            game.CastleLeavingCount,
            game.Revision
        );

    [TestMethod]
    public void AClickOnAFlagTheRoadsReachSendsTheListedGeologistWithNoHammer()
    {
        var game = Ready(hammers: 0);

        Click(game, FlagX, FlagY).Should().BeTrue();

        ((game.CastleStock.Count(ConstructionTables.BuilderTool), Sent(game).Job == new Geologist()))
            .Should()
            .Be((0, true));
    }

    [TestMethod]
    public void ASecondClickAtTheSamePassMakesAGeologistOfAJoblessSettlerAndAHammer()
    {
        var game = Ready(hammers: 1);
        Click(game, FlagX, FlagY).Should().BeTrue();

        Click(game, FlagX, FlagY).Should().BeTrue();

        (
            (
                game.CastleStock.Count(ConstructionTables.BuilderTool),
                game.Settlers.Count(settler => settler.Job == new Geologist() && settler.Activity is Leaving)
            )
        )
            .Should()
            .Be((0, 2));
    }

    [TestMethod]
    public void ASecondClickAtTheSamePassWithNoHammerIsRefusedAndChangesNothing()
    {
        var game = Ready(hammers: 0);
        Click(game, FlagX, FlagY).Should().BeTrue();
        var before = Unchanged(game);

        Click(game, FlagX, FlagY).Should().BeFalse();

        Unchanged(game).Should().Be(before);
    }

    [TestMethod]
    public void AClickWhereNoGeologistIsListedAndNoJoblessSettlerWaitsIsRefusedAndChangesNothing()
    {
        var game = Built();
        game.CastleStock.Add(ConstructionTables.BuilderTool);
        var before = Unchanged(game);

        Click(game, FlagX, FlagY).Should().BeFalse();

        Unchanged(game).Should().Be(before);
    }

    [TestMethod]
    [DataRow(13, 5, DisplayName = "a node with no flag")]
    [DataRow(17, 6, DisplayName = "a road node")]
    [DataRow(15, 9, DisplayName = "a flag no road reaches")]
    public void AClickOnAnythingButAFlagTheRoadsReachIsRefusedAndChangesNothing(int x, int y)
    {
        var game = Ready();
        var before = Unchanged(game);

        Click(game, x, y).Should().BeFalse();

        Unchanged(game).Should().Be(before);
    }

    [TestMethod]
    public void AClickOnAnotherPlayersFlagIsRefusedAndChangesNothing()
    {
        var game = Ready();
        var before = Unchanged(game);

        Click(game, FlagX, FlagY, player: 1).Should().BeFalse();

        Unchanged(game).Should().Be(before);
    }

    [TestMethod]
    public void AClickWithNoCastleIsRefused()
    {
        var game = GameBench.Create(ConstructionTables.Tables(stepTime: 100), GameBench.Flat());

        Click(game, FlagX, FlagY).Should().BeFalse();
    }

    [TestMethod]
    public void TheGeologistTestsANodePutsTheSignOfItsDepositAndReportsTheFind()
    {
        var game = Ready();
        Mountain(game, type: 1, amount: 20);
        Click(game, FlagX, FlagY);
        var geologist = Sent(game);

        Until(game, () => Signs(game).Any()).Should().BeTrue(because: "a sign is put");

        var sign = Signs(game).First();
        var found = game
            .History.EventsOf(game.History.SettlerId(game.Settlers.ToList().IndexOf(geologist)))
            .Where(e => e.Type == EventType.FoundDeposit)
            .ToArray();
        (((int, int, string?))((sign.Object.Code, found.Length, found.Single().Other)))
            .Should()
            .Be((0x70, 1, $"type-1@{sign.X},{sign.Y}"));
    }

    [TestMethod]
    public void ANodeWithNoDepositGetsTheSignThatNothingWasFoundAndReportsNothing()
    {
        var game = Ready();
        Mountain(game, type: 0, amount: 0);
        Click(game, FlagX, FlagY);
        var slot = game.Settlers.ToList().IndexOf(Sent(game));

        Until(game, () => Signs(game).Any()).Should().BeTrue(because: "a sign is put");

        (
            ((int, int))(
                (
                    Signs(game).First().Object.Code,
                    game.History.EventsOf(game.History.SettlerId(slot)).Count(e => e.Type == EventType.FoundDeposit)
                )
            )
        )
            .Should()
            .Be((0x78, 0));
    }

    [TestMethod]
    public void ASignOfTheSameTypeNearTheNodeKeepsTheReportBack()
    {
        var game = Ready();
        Mountain(game, type: 1, amount: 20);
        // One sign near the flag, which counts one of the two that send him home and is of the type he finds.
        game.Map.At(FlagX + 2, FlagY - 2).Object = MapObject.SignOf(1, 20);
        Click(game, FlagX, FlagY);
        var slot = game.Settlers.ToList().IndexOf(Sent(game));

        Until(game, () => Signs(game).Count() > 1).Should().BeTrue(because: "he puts a sign of his own");

        game.History.EventsOf(game.History.SettlerId(slot)).Count(e => e.Type == EventType.FoundDeposit).Should().Be(0);
    }

    [TestMethod]
    public void AGeologistWhoFindsNoNodeToTestInEightDrawsGoesHome()
    {
        var game = Ready();
        Click(game, FlagX, FlagY);
        var geologist = Sent(game);

        Until(game, () => geologist.Activity is Walks { Errand: ToStorage }).Should().BeTrue(because: "he walks home");

        Signs(game).Any().Should().BeFalse(because: "he tested nothing on the lowland");
    }

    [TestMethod]
    public void AGeologistWhoMeetsTwoSignsGoesHomeAndTestsNothing()
    {
        var game = Ready();
        Mountain(game, type: 1, amount: 20);
        // Every node of the search holds a sign, so the second draw ends it.
        for (var entry = 1; entry <= 64; entry++)
        {
            var (x, y) = JobSearch.NodeAt(game.Map, entry, FlagX, FlagY);
            if (!game.Map.At(x, y).Object.Exists)
            {
                game.Map.At(x, y).Object = MapObject.SignOf(2, 20);
            }
        }

        var signsBefore = Signs(game).Count();
        Click(game, FlagX, FlagY);
        var geologist = Sent(game);
        var tested = false;

        Until(
                game,
                () =>
                {
                    tested |= geologist.Activity is TestsGround;

                    return geologist.Activity is Walks { Errand: ToStorage };
                }
            )
            .Should()
            .BeTrue(because: "he walks home");

        (((bool, int))((tested, Signs(game).Count()))).Should().Be((false, signsBefore));
    }

    [TestMethod]
    public void AGeologistWalksBackToTheFlagAfterASignAndSearchesAgain()
    {
        var game = Ready();
        Mountain(game, type: 2, amount: 3);
        Click(game, FlagX, FlagY);
        var geologist = Sent(game);

        Until(game, () => geologist.Activity is TestsGround).Should().BeTrue(because: "he tests a node");
        Until(game, () => geologist.Activity is WalksFree { Trip.Purpose: BackToHut })
            .Should()
            .BeTrue(because: "he walks back");
        var searches = 0;

        Until(
                game,
                () =>
                {
                    searches += geologist.Activity is LooksForDeposit ? 1 : 0;

                    return searches > 0;
                }
            )
            .Should()
            .BeTrue(because: "he searches again at the flag");
        (((int, int))((geologist.X, geologist.Y))).Should().Be((FlagX, FlagY));
    }

    // The view's every-pass turn reaches the searching geologist, so he leaves the search, which the view does not draw, after at most one
    // pass: on his first arrival at the flag and on his return from a tested node (docs/rules/geologist.md, Search).
    [TestMethod]
    public void TheSearchingGeologistSpendsAtMostOnePassInTheSearchWhenEveryPassGivesATurn()
    {
        var game = Ready(everyPassTurns: true);
        Mountain(game, type: 2, amount: 3);
        Click(game, FlagX, FlagY);
        var geologist = Sent(game);
        var tested = false;
        var returned = false;
        var run = 0;
        var runs = new List<int>();

        // The condition changes state only while it is false, so the call after the loop leaves the counts as they are.
        Until(
                game,
                () =>
                {
                    if (returned)
                    {
                        return true;
                    }

                    if (geologist.Activity is LooksForDeposit)
                    {
                        run++;
                    }
                    else if (run > 0)
                    {
                        runs.Add(run);
                        run = 0;
                        returned = tested;
                    }

                    tested |= geologist.Activity is TestsGround;

                    return returned;
                }
            )
            .Should()
            .BeTrue(because: "he searches on his arrival and again on his return");

        runs.Should().HaveCountGreaterThanOrEqualTo(2, because: "the first arrival and the return were both seen");
        runs.Should().OnlyContain(length => length <= 1);
    }

    // A sign is class 0 in the program's class table, so a site takes the node over it as it takes an empty node (docs/rules/geologist.md,
    // Return). The made-up tables give every code but the flag and the buildings class 0 as well, so this test pins the
    // rule on them; ProgramTablesTests.TheSignsAreClass0InTheClassTableOfTheInstall pins that the program's table gives the codes 0x70 to 0x78 class 0.
    [TestMethod]
    public void ABuildingSiteTakesTheNodeOverASign()
    {
        var game = Built();
        GameBench.Apply(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]).Should().BeTrue();
        game.Map.At(14, 8).Object = MapObject.SignOf(1, 20);
        var revision = game.Revision;

        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = 14,
                Y = 8,
                Building = BuildingType.Sawmill,
            }
        );
        game.ApplyCommands();

        (((bool, MapObjectKind))((game.Revision > revision, game.Map.At(14, 8).Object.Kind)))
            .Should()
            .Be((true, MapObjectKind.LargeHut), because: "the site stands where the sign was");
    }

    [TestMethod]
    public void AFlagTakenDownWhileHeWorksSendsHimHomeWhenHeIsBackAtItsNode()
    {
        var game = Ready();
        // A second road joins the flag, as the original needs to take it down.
        GameBench.Apply(game, CommandKind.PlaceFlag, 19, 4).Should().BeTrue();
        GameBench.Apply(game, CommandKind.BuildRoad, FlagX, FlagY, [5, 5, 0]).Should().BeTrue();
        Mountain(game, type: 1, amount: 20);
        Click(game, FlagX, FlagY);
        var geologist = Sent(game);
        Until(game, () => geologist.Activity is TestsGround).Should().BeTrue(because: "he tests a node");

        game.Removal.RemoveFlagAt(FlagX, FlagY).Should().BeTrue(because: "the flag comes down");

        Until(game, () => geologist.Activity is SearchesHome or Walks { Errand: ToStorage })
            .Should()
            .BeTrue(because: "he goes home");
        game.Map.At(FlagX, FlagY).Object.Exists.Should().BeFalse();
    }
}
