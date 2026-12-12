using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The openness proof (ADR 0020): `ai-token`, a good the original lacks, moves through the game as catalog data only. A carrier
// takes it from a flag over a road into the castle, whose stock counts it by name. The castle is at 15,5, its flag at 16,6, and
// a road leads to a flag at 18,6.
[TestClass]
public sealed class AiTokenTests
{
    static Game NewGame(bool withAiToken)
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        for (var index = 0; index < map.Count; index++)
        {
            if (map.At(index).Object.Kind == MapObjectKind.Tree)
            {
                map.At(index).Object = MapObject.None;
            }
        }

        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        classes[2] = 4;
        var game = GameFactory.Create(
            new RuleTables(
                classes,
                MadeProgram.MadeStartStock(),
                [.. Enumerable.Repeat((ushort)100, RuleTables.StepTimeCount)],
                [.. Enumerable.Repeat((ushort)16, RuleTables.ScanWindowCount)],
                catalog: withAiToken ? TestCatalog.WithAiToken(door: 8) : TestCatalog.WithDoors(),
                noBuildingDoor: 8
            ),
            map
        );
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 18, 6);
        Do(game, CommandKind.BuildRoad, 16, 6, [0, 0]);

        return game;
    }

    static void Do(Game game, int kind, int x, int y, int[]? directions = null)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = kind,
                X = x,
                Y = y,
                Directions = directions,
            }
        );
        game.Tick();
    }

    // The game with the road built and a token on the far flag, run until the castle holds it. The far flag is flag 1, the castle's flag 0.
    static Game Delivered()
    {
        var game = NewGame(withAiToken: true);
        game.LayGood(1, 0, TestCatalog.AiToken, destination: 0);
        for (var i = 0; i < 3000 && game.CastleStock.Count(TestCatalog.AiToken) == 0; i++)
        {
            game.Tick();
        }

        return game;
    }

    [TestMethod]
    public void ATokenLaidOnAFlagEndsInTheCastleStockCountedByItsName()
    {
        var game = Delivered();

        game.CastleStock.Count(new Good { Name = "ai-token" }).Should().Be(1);
    }

    [TestMethod]
    public void TwoRunsOfTheSameGameGiveTheSameDigest()
    {
        Delivered().Digest().Should().Be(Delivered().Digest());
    }

    [TestMethod]
    public void TheDigestDiffersFromTheSameGameWithoutTheGood()
    {
        var with = Delivered();
        var without = NewGame(withAiToken: true);
        while (without.TickCount < with.TickCount)
        {
            without.Tick();
        }

        with.CastleStock.Count(TestCatalog.AiToken).Should().Be(1, because: "the token reached the castle");
        with.Digest().Should().NotBe(without.Digest());
    }

    // After the delivery no flag and no carrier holds the token, so only the stock's name hash (GameDigest) tells the games apart.
    [TestMethod]
    public void TheDigestCountsTheTokenInTheCastleStock()
    {
        var game = Delivered();
        var before = game.Digest();

        game.CastleStock.Take(TestCatalog.AiToken).Should().BeTrue(because: "the token was in the castle");
        game.Digest().Should().NotBe(before);
    }

    [TestMethod]
    public void TheCastleReadoutNamesTheTokenWithNoRawValue()
    {
        var game = Delivered();

        var text = CastleReadout.Text(
            game.CastleStock.Logs,
            game.CastleStock.Planks,
            game.CastleStock.Stones,
            game.CastleStock.FoodCounts,
            CastleReadout.AddedGoods(game.CastleStock, game.Tables.StartStock)
        );

        text.Should()
            .Be(
                "Logs 6  Planks 7  Stones 7  Fish 0  Pigs 1  Meat 2  Grain 3  Flour 4  Bread 5  ai-token 1",
                because: "the name and the count, no raw value; the made-up castle holds no plank, so the player's plank emergency "
                    + "pays the 7 planks the castle's placement set aside back (docs/rules/emergency-program.md)"
            );
    }

    [TestMethod]
    public void TheCastleReadoutOfAnOriginalOnlyGameIsUnchanged()
    {
        var game = NewGame(withAiToken: false);

        CastleReadout.AddedGoods(game.CastleStock, game.Tables.StartStock).Should().BeEmpty();
    }
}
