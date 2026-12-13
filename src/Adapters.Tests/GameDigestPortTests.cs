using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The game asks the digest port for its digest: the encoding is the adapter's.
[TestClass]
public sealed class GameDigestPortTests
{
    sealed class FixedDigest(ulong value) : IGameDigest
    {
        public Game? Asked { get; private set; }

        public ulong Of(Game game)
        {
            Asked = game;

            return value;
        }
    }

    [TestMethod]
    public void TheDigestOfTheGameIsWhatTheDigestPortGivesForTheGame()
    {
        var tables = MadeProgram.Made();
        var map = MapGenerator.Generate(
            tables,
            new MapSeed
            {
                W0 = 0x6359,
                W1 = 0xA0D2,
                W2 = 0xB4FA,
            },
            MapSize.Offered[0]
        );
        var port = new FixedDigest(42);
        var game = GameFactory.Create(tables, map, digest: port);

        game.Digest().Should().Be(42UL);
        port.Asked.Should().BeSameAs(game);
    }

    [TestMethod]
    public void TheDigestOfTheGameThePortBuildsFollowsTheCommandsApplied()
    {
        var tables = MadeProgram.Made();
        Game Make() =>
            GameFactory.Create(
                tables,
                MapGenerator.Generate(
                    tables,
                    new MapSeed
                    {
                        W0 = 0x6359,
                        W1 = 0xA0D2,
                        W2 = 0xB4FA,
                    },
                    MapSize.Offered[0]
                )
            );
        var a = Make();
        var b = Make();
        a.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 17,
                Y = 0,
            }
        );
        b.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 18,
                Y = 0,
            }
        );
        a.Tick();
        b.Tick();

        b.Digest().Should().NotBe(a.Digest());
    }

    // The castle's placement sets 7 planks and 2 stones aside for the player's emergency program (0x442704, docs/rules/emergency-program.md) when
    // the command names no stock of its own. A game that places the castle with an empty stock named and a game whose castle stock is emptied by
    // hand hold the same stock and the same everything else, and differ only in the program's owed amounts.
    [TestMethod]
    public void TheDigestOfTheGameFollowsTheStateOfAPlayersEmergencyProgram()
    {
        var tables = MadeProgram.Made();
        Game Make(IReadOnlyDictionary<Good, int>? stock)
        {
            var game = GameFactory.Create(
                tables,
                MapGenerator.Generate(
                    tables,
                    new MapSeed
                    {
                        W0 = 0x6359,
                        W1 = 0xA0D2,
                        W2 = 0xB4FA,
                    },
                    MapSize.Offered[0]
                )
            );
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.PlaceCastle,
                    X = 17,
                    Y = 0,
                    Stock = stock,
                }
            );
            game.Tick();
            foreach (var entry in tables.Catalog.Goods)
            {
                var good = new Good { Name = entry.Name };
                while (game.CastleStock.Take(good)) { }
            }

            return game;
        }

        var setAside = Make(null);
        var named = Make(new Dictionary<Good, int>());

        named.Digest().Should().NotBe(setAside.Digest());
    }

    // Two recruit commands of counts the castle's swords and settlers both fall short of make the same knights: only the count differs.
    [TestMethod]
    public void TheDigestOfTheGameFollowsTheCountOfARecruitCommand()
    {
        var tables = MadeProgram.Made();
        Game Make(int count)
        {
            var game = GameFactory.Create(
                tables,
                MapGenerator.Generate(
                    tables,
                    new MapSeed
                    {
                        W0 = 0x6359,
                        W1 = 0xA0D2,
                        W2 = 0xB4FA,
                    },
                    MapSize.Offered[0]
                )
            );
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = 0,
                    Kind = CommandKind.PlaceCastle,
                    X = 17,
                    Y = 0,
                }
            );
            game.Tick();
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.Recruit,
                    X = 0,
                    Y = 0,
                    Value = count,
                }
            );
            game.Tick();

            return game;
        }

        var many = Make(65535);
        var most = Make(65534);

        many.AppliedCommands.Count(c => c.Kind == CommandKind.Recruit).Should().Be(1);
        most.Digest().Should().NotBe(many.Digest());
    }
}
