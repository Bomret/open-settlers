using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Buildings;

// The lines of construction-builder.txt are the output of the emulator verb construct (tools/GhidraDump/emulate.py, ADR 0008): the
// original's passes of a game with a castle, flags, roads, and building sites, in which the castle's builder walks out to a site, takes its
// planks, and builds it, and the finished forester's worker, a settler without a job, walks out to it (docs/rules/construction.md). The
// engine runs the same commands, with the goods a scenario lays on a flag by hand, and must hold the same bytes at each checkpoint: the
// 16 bytes of the builder, the worker, a carrier, and the castle's keeper (with the draw of each blow), the castle's outstanding slots, the
// site's 18 bytes, its flag's request bytes, and the generator. The castle hands the materials out, and its keeper and the carriers bring
// them. The rules on made-up tables are in BuilderTests.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class ConstructionBuilderTests
{
    const string Fixture = "construction-builder.txt";

    [TestMethod]
    [DataRow("builder-forester")]
    [DataRow("builder-two-sites")]
    [DataRow("builder-no-hammer")]
    [DataRow("builder-no-jobless")]
    [DataRow("builder-waits-at-the-door")]
    public void TheBuilderBuildsTheSiteAsTheOriginalDoes(string name) => Replay(Fixture, name);

    // The three military buildings (docs/rules/military-buildings.md), each to the end of its construction, which the original follows with
    // the call of 0x45f402: a guard hut takes a plank and a stone from the castle and 16 blows, and the two large ones wait for the digger.
    [TestMethod]
    [DataRow("builder-guard-hut")]
    [DataRow("builder-watchtower")]
    [DataRow("builder-large-castle")]
    public void TheBuilderBuildsAMilitarySiteAsTheOriginalDoes(string name) =>
        Replay("construction-military.txt", name);

    // The mines, the smelters, the toolmaker, and the weaponsmith (docs/rules/mining-buildings.md): a mine site needs no digger, the large
    // ones wait for it, and each takes its planks and stones in the order of its type's order word.
    [TestMethod]
    [DataRow("builder-granite-mine")]
    [DataRow("builder-coal-mine")]
    [DataRow("builder-iron-mine")]
    [DataRow("builder-gold-mine")]
    [DataRow("builder-iron-smelter")]
    [DataRow("builder-gold-smelter")]
    [DataRow("builder-toolmaker")]
    [DataRow("builder-weaponsmith")]
    public void TheBuilderBuildsAMiningSiteAsTheOriginalDoes(string name) => Replay("construction-mining.txt", name);

    // The finished mining buildings' requests for a worker, the two tools of the weaponsmith's included (the fixture's header says what each
    // scenario holds).
    [TestMethod]
    [DataRow("worker-weaponsmith-with-tools")]
    [DataRow("worker-weaponsmith-no-pliers")]
    [DataRow("worker-weaponsmith-no-hammer")]
    [DataRow("worker-toolmaker")]
    [DataRow("worker-toolmaker-second-with-tools")]
    [DataRow("worker-toolmaker-second-no-saw")]
    [DataRow("worker-toolmaker-second-no-hammer")]
    [DataRow("worker-iron-smelter")]
    [DataRow("worker-gold-smelter")]
    [DataRow("worker-granite-mine")]
    public void AMiningBuildingAsksForItsWorkerAndHeWalksInAsTheOriginalDoes(string name) =>
        Replay("worker-tools.txt", name);

    // The boat builder (docs/rules/boat-builder.md): his site takes 3 planks and no stone with no digger, and the finished house asks
    // for him, with a settler without a job and a hammer, and again after the retry scan where the castle holds no hammer.
    [TestMethod]
    [DataRow("boat-builder")]
    [DataRow("boat-builder-no-hammer")]
    public void TheBoatBuildersHouseIsBuiltAndGetsItsWorkerAsTheOriginalDoes(string name) =>
        Replay("construction-boat-builder.txt", name);

    internal static void Replay(string fixture, string name)
    {
        var scenario = EmulatorFixture.Load(fixture).Single(candidate => candidate.Name == name);
        // construct:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS][#dummy=settler]
        var command = scenario.Command.Split('#');
        var parts = command[0].Split(':');
        var map = RemovalGame.MapOf(parts);
        var width = map.Size.Width;
        var game = RemovalGame.Started(
            parts,
            map,
            handsOutGoods: true,
            settlerDummy: command.Contains("dummy=settler")
        );
        var at = int.Parse(parts[8], CultureInfo.InvariantCulture);
        var passes = int.Parse(parts[9], CultureInfo.InvariantCulture);
        var linesOf = scenario
            .Lines.GroupBy(line => int.Parse(line["pass"], CultureInfo.InvariantCulture))
            .ToDictionary(group => group.Key, group => group.ToList());

        // A click written PASS=click runs before that pass instead of before AT, as the verb runs it.
        var clicks = parts[10]
            .Split(';')
            .Select(spec =>
                spec.Contains('=')
                    ? (
                        Pass: int.Parse(spec[..spec.IndexOf('=')], CultureInfo.InvariantCulture),
                        Click: spec[(spec.IndexOf('=') + 1)..]
                    )
                    : (Pass: at, Click: spec)
            )
            .ToList();
        // PASS,FLAG,PLACE,GOOD,DEST: a good laid by hand on a place of the flag of that slot before that pass, as RemovalReplay lays it.
        var puts =
            parts.Length > 11
                ? parts[11]
                    .Split(';')
                    .Select(text =>
                        text.Split(',').Select(number => int.Parse(number, CultureInfo.InvariantCulture)).ToArray()
                    )
                    .ToList()
                : [];

        for (var pass = 0; pass < passes; pass++)
        {
            if (pass == at)
            {
                game.ApplyCommands();
            }

            foreach (var (_, click) in clicks.Where(click => click.Pass == pass))
            {
                var node = click[2..]
                    .Split(',')
                    .Select(number => int.Parse(number, CultureInfo.InvariantCulture))
                    .ToArray();
                if (click[0] == 'c')
                {
                    // c@x,y: a classification the original made; it changes nothing the engine keeps.
                    continue;
                }

                if (click[0] == 'w')
                {
                    // w@OFFSET,V: a player word written by hand. The scenarios with it set the word the boat builder's handler
                    // shifts for the rank of its planks.
                    game.SettingsOf(0)
                        .TrySetWord(DistributionSetting.AtOffset(node[0])!.Value, node[1])
                        .Should()
                        .BeTrue(because: $"{name}: the word at +{node[0]}");
                    continue;
                }

                if (click[0] == 'k')
                {
                    // k@G,N: the castle's stock of the good G written by hand to N.
                    var good = TestCatalog.GoodOf(node[0]);
                    while (game.CastleStock.Take(good)) { }

                    for (var i = 0; i < node[1]; i++)
                    {
                        game.CastleStock.Add(good);
                    }

                    continue;
                }

                game.Enqueue(
                    new Command
                    {
                        Tick = game.TickCount,
                        Player = 0,
                        Kind = CommandKind.PlaceBuilding,
                        X = node[0],
                        Y = node[1],
                        Building = TestCatalog.BuildingOf(node[2]),
                    }
                );
                game.ApplyCommands();
            }

            foreach (var put in puts.Where(candidate => candidate[0] == pass))
            {
                game.LayGood(
                    put[1] - 1,
                    put[2],
                    TestCatalog.GoodOf(put[3] & 0x1f),
                    put[4] == 0 ? null : put[4] - 1,
                    put[3] >> 5 == 0 ? null : (put[3] >> 5) - 1
                );
            }

            game.Tick();
            foreach (var line in linesOf.GetValueOrDefault(pass) ?? [])
            {
                Check(game, line, width, $"{name}: after pass {pass}");
            }
        }
    }

    // The original's flag table as the harness lays it out, and the size of a flag's item.
    const uint FlagTable = 0x23000000;

    const uint FlagItemSize = 0x46;

    static void Check(Game game, Dictionary<string, string> line, int width, string when)
    {
        foreach (var (key, value) in line)
        {
            switch (key[0], key.Length > 1 && char.IsDigit(key[1]))
            {
                case ('s', true):
                    var slot = int.Parse(key[1..], CultureInfo.InvariantCulture);
                    var settler = game.Settlers[slot];
                    var expected = value;
                    if (settler.Activity.GoingTo is ToStorage)
                    {
                        // The walk to the storage has no target word until the first flag, where the original writes its storage's flag
                        // slot (1 for the castle, the dummy before it); the engine's walk keeps the castle's flag, slot 0, in its errand.
                        expected = value[..24] + "0000" + value[28..];
                    }

                    if (settler.Job == new Carrier() && value[20..22] == "42")
                    {
                        // A waiting carrier holds in bytes 12 to 15 the address of his flag's item, where the engine keeps the flag's
                        // slot. The item of the original's slot n lies 0x46 * n past the table, and its slot is one more than the engine's.
                        var address = BinaryPrimitives.ReadUInt32LittleEndian(Convert.FromHexString(value[24..32]));
                        var engine = WorkerBytes.BuilderHex(settler, width);
                        var slotAndRest = Convert.FromHexString(engine[24..32]);
                        (BinaryPrimitives.ReadUInt32LittleEndian(slotAndRest) + 1)
                            .Should()
                            .Be(
                                (address - FlagTable) / FlagItemSize,
                                because: $"{when}: the flag the settler {slot} waits at"
                            );
                        expected = value[..24] + engine[24..32];
                    }

                    if (settler.Job == new Carrier() && value[20..24] == "0300")
                    {
                        // A carrier that walks his road with no good keeps in the word at 12 the low word of the pointer to the flag item he
                        // waited for (0x46 for each slot); the engine keeps no such word.
                        expected = value[..24] + WorkerBytes.BuilderHex(settler, width)[24..28] + value[28..];
                    }

                    WorkerBytes
                        .BuilderHex(settler, width)
                        .Should()
                        .Be(expected, because: $"{when}: the settler {slot}");
                    break;
                case ('b', true):
                    var site = int.Parse(key[1..], CultureInfo.InvariantCulture);
                    RemovalGame
                        .BuildingBytes(game.Buildings[site - 1], width)[..value.Length]
                        .Should()
                        .Be(value, because: $"{when}: the building {site}");
                    break;
                case ('f', true):
                    var flag = game.Flags[int.Parse(key[1..], CultureInfo.InvariantCulture) - 1];
                    Convert
                        .ToHexString([
                            ClassByte(flag.RequestOf(RequestWord.First)),
                            flag.RequestOf(RequestWord.First).Rank,
                            ClassByte(flag.RequestOf(RequestWord.Second)),
                            flag.RequestOf(RequestWord.Second).Rank,
                        ])
                        .Should()
                        .Be(value, because: $"{when}: the request words of flag {key[1..]}");
                    break;
                case ('o', false) when key == "out":
                    Storehouses
                        .OutstandingBytes(game.CastleStock)
                        .Should()
                        .Be(value, because: $"{when}: the castle's outstanding slots");
                    break;
                case ('t', false) when key == "tools":
                    // The stock words of the first and the second tool of the weaponsmith (the hammer, good 17, and the pliers, good 24).
                    $"{game.CastleStock.Count(TestCatalog.GoodOf(17))},{game.CastleStock.Count(TestCatalog.GoodOf(24))}"
                        .Should()
                        .Be(value, because: $"{when}: the tools in the stock");
                    break;
                case ('t', false) when key == "toolmaker":
                    // The stock words of the first and the second tool of the toolmaker (the hammer, good 17, and the saw, good 22).
                    $"{game.CastleStock.Count(TestCatalog.GoodOf(17))},{game.CastleStock.Count(TestCatalog.GoodOf(22))}"
                        .Should()
                        .Be(value, because: $"{when}: the toolmaker's tools in the stock");
                    break;
                case ('r', false) when key == "rng":
                    var words = game.RandomState;
                    $"{words.W0:X4},{words.W1:X4},{words.W2:X4}".Should().Be(value, because: $"{when}: the generator");
                    break;
            }
        }
    }

    // The emulator's class byte of a request word: bit k set asks for the class k.
    static byte ClassByte(Request request) => request.Asks is { } asked ? (byte)(1 << asked.Class) : (byte)0;
}
