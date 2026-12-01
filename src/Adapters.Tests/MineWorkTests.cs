using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;
using OpenSettlers.Testing;

namespace OpenSettlers.Tests;

// The lines of mine-work.txt are the output of the emulator verb mine (tools/GhidraDump/emulate.py, ADR 0008; docs/rules/mining.md): the
// original's passes of a game with a castle, flags, roads, and a finished mine, in which the castle's miner walks in, eats, digs the
// deposits laid around the mine, and carries out what he digs. The engine runs the same command and must hold the same values at each
// listed pass: the 16 bytes of the miner (s19=), the 14 first bytes of the mine (b2=), the request words of its flag (f4=), each deposit
// byte that changed (dep=x,y:byte), the generator (rng=), and the mine-empty messages the player holds (empty=, their number). The fixture's
// header says what the test lends the engine: the food the original's castle hands out and its carriers deliver (fill2+= lines, as in the
// construction fixtures), because the engine's hand-out is no part of what the miner's rules decide.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class MineWorkTests
{
    const string Fixture = "mine-work.txt";

    [TestMethod]
    [DataRow("mine-granite-fed")]
    [DataRow("mine-granite-no-food")]
    [DataRow("mine-granite-empties")]
    [DataRow("mine-coal")]
    [DataRow("mine-iron")]
    [DataRow("mine-gold")]
    public void TheMinerWorksAsTheOriginalDoes(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        // mine:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS[:SETS]]
        var parts = scenario.Command.Split(':');
        var map = RemovalGame.MapOf(parts);
        var width = map.Size.Width;
        var game = RemovalGame.Started(parts, map, handsOutGoods: true);
        var at = int.Parse(parts[8], CultureInfo.InvariantCulture);
        var passes = int.Parse(parts[9], CultureInfo.InvariantCulture);
        var linesOf = scenario
            .Lines.GroupBy(line => int.Parse(line["pass"], CultureInfo.InvariantCulture))
            .ToDictionary(group => group.Key, group => group.ToList());
        var stockClicks = parts[10]
            .Split(';')
            .Where(spec => spec.Contains("=k@"))
            .Select(spec =>
                (
                    Pass: int.Parse(spec[..spec.IndexOf('=')], CultureInfo.InvariantCulture),
                    Click: spec[(spec.IndexOf('=') + 3)..]
                )
            )
            .ToList();
        // d@PASS,X,Y,BYTE writes a deposit byte (the type in the top three bits, the amount in the low five); PASS,X,Y,CODE an object code.
        var sets = (parts.Length > 12 ? parts[12].Split(';') : [])
            .Select(text =>
                (
                    Deposit: text.StartsWith("d@", StringComparison.Ordinal),
                    Numbers: text.Replace("d@", "")
                        .Split(',')
                        .Select(number => int.Parse(number, CultureInfo.InvariantCulture))
                        .ToArray()
                )
            )
            .ToList();
        var food = new[] { Good.Fish, Good.Meat, Good.Bread };
        var resource1 = 0;

        for (var pass = 0; pass < passes; pass++)
        {
            if (pass == at)
            {
                game.ApplyCommands();
                resource1 = map.Resource1Total;
            }

            foreach (var (_, click) in stockClicks.Where(candidate => candidate.Pass == pass))
            {
                var numbers = click
                    .Split(',')
                    .Select(number => int.Parse(number, CultureInfo.InvariantCulture))
                    .ToArray();
                var good = TestCatalog.GoodOf(numbers[0]);
                while (game.CastleStock.Take(good)) { }

                for (var i = 0; i < numbers[1]; i++)
                {
                    game.CastleStock.Add(good);
                }
            }

            foreach (var set in sets.Where(candidate => candidate.Numbers[0] == pass))
            {
                ref var node = ref map.At(set.Numbers[1], set.Numbers[2]);
                if (set.Deposit)
                {
                    node.LakeDetail = set.Numbers[3];
                }
                else
                {
                    node.Object = new MapObject { Code = (byte)set.Numbers[3] };
                }
            }

            // The original's castle hands food out and its carriers deliver it: the fixture lends the deliveries, so the engine's own
            // hand-out has none to make.
            while (game.CastleStock.Take(Good.Plank) || game.CastleStock.Take(Good.Stone)) { }

            foreach (var good in food)
            {
                while (game.CastleStock.Take(good)) { }
            }

            game.Tick();
            foreach (var line in linesOf.GetValueOrDefault(pass) ?? [])
            {
                RemovalGame.ApplyFills(game, line);
                if (line.Any(field => field.Key.StartsWith("fill", StringComparison.Ordinal) && field.Value == "01"))
                {
                    // The hand-out also takes the rank of the request it serves back to 0 (0x42a0ad), as the engine's own does.
                    var mine = game.Buildings.Single(building =>
                        game.Tables.SizeOf(building.Type) == BuildingSize.Mine
                    );
                    game.Flags[mine.Flag].RankRequest(RequestWord.First, 0);
                }

                Check(game, map, line, width, $"{name}: after pass {pass}");
            }

            // The map's gold count does not follow a dig (docs/rules/mining.md, "The count of gold"): no routine of the miner writes it.
            if (pass >= at)
            {
                Assert.AreEqual(resource1, map.Resource1Total, $"{name}: the gold count after pass {pass}");
            }
        }
    }

    static void Check(Game game, Map map, Dictionary<string, string> line, int width, string when)
    {
        foreach (var (key, value) in line)
        {
            switch (key[0], key.Length > 1 && char.IsDigit(key[1]))
            {
                case ('s', true):
                    var slot = int.Parse(key[1..], CultureInfo.InvariantCulture);
                    Assert.AreEqual(
                        value,
                        WorkerBytes.BuilderHex(game.Settlers[slot], width),
                        $"{when}: the settler {slot}"
                    );
                    break;
                case ('b', true):
                    Assert.AreEqual(
                        value,
                        RemovalGame.BuildingBytes(
                            game.Buildings[int.Parse(key[1..], CultureInfo.InvariantCulture) - 1],
                            width
                        )[..value.Length],
                        $"{when}: the mine {key[1..]}"
                    );
                    break;
                case ('f', true):
                    var flag = game.Flags[int.Parse(key[1..], CultureInfo.InvariantCulture) - 1];
                    Assert.AreEqual(
                        value,
                        Convert.ToHexString([
                            ClassByte(flag.RequestOf(RequestWord.First)),
                            flag.RequestOf(RequestWord.First).Rank,
                            ClassByte(flag.RequestOf(RequestWord.Second)),
                            flag.RequestOf(RequestWord.Second).Rank,
                        ]),
                        $"{when}: the request words of flag {key[1..]}"
                    );
                    break;
                case ('d', false) when key == "dep":
                    foreach (var deposit in value.Split(';'))
                    {
                        var at = deposit.Split(':');
                        var xy = at[0]
                            .Split(',')
                            .Select(number => int.Parse(number, CultureInfo.InvariantCulture))
                            .ToArray();
                        Assert.AreEqual(
                            at[1],
                            map.At(xy[0], xy[1]).LakeDetail.ToString("X2", CultureInfo.InvariantCulture),
                            $"{when}: the deposit at {at[0]}"
                        );
                    }

                    break;
                case ('e', false) when key == "empty":
                    var mine = game.Buildings.Single(building => building.Type == BuildingType.GraniteMine);
                    Assert.AreEqual(
                        int.Parse(value, CultureInfo.InvariantCulture),
                        game.History.EventsOf(game.History.BuildingId(game.Buildings.ToList().IndexOf(mine)))
                            .Count(candidate => candidate.Type == EventType.MineEmpty),
                        $"{when}: the mine's reports"
                    );
                    break;
                case ('r', false) when key == "rng":
                    var words = game.RandomState;
                    Assert.AreEqual(value, $"{words.W0:X4},{words.W1:X4},{words.W2:X4}", $"{when}: the generator");
                    break;
            }
        }
    }

    // The emulator's class byte of a request word: bit k set asks for the class k.
    static byte ClassByte(Request request) => request.Asks is { } asked ? (byte)(1 << asked.Class) : (byte)0;
}
