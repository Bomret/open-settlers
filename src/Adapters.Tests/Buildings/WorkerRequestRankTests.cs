using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Buildings;

// The lines of worker-request-ranks.txt are the output of the emulator verb construct: finished buildings that take in goods stand after the
// castle's settlers wait in its lists, and each asks for its worker. The program writes the ranks of a building's requests on the turn of a request
// that makes the worker of a settler without a job, and writes none where a waiting settler of the job answers (docs/rules/construction.md, "What a
// request leaves"). The engine stands the same buildings and must hold the same request words and status bytes after each pass.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class WorkerRequestRankTests
{
    const string Fixture = "worker-request-ranks.txt";

    [TestMethod]
    [DataRow("mill")]
    [DataRow("baker")]
    [DataRow("butcher")]
    [DataRow("pig-farm")]
    [DataRow("sawmills")]
    [DataRow("toolmakers")]
    [DataRow("mines")]
    public void ARequestThatMakesTheWorkerLeavesTheRanksTheOriginalWrites(string name)
    {
        var scenario = EmulatorFixture.Load(Fixture).Single(candidate => candidate.Name == name);
        // construct:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS#SETTINGS, the pig farm's with a last part castle-off@PASS for the emulator alone
        var parts = scenario.Command.Split('#')[0].Split(':');
        var game = RemovalGame.Started(parts, RemovalGame.MapOf(parts), handsOutGoods: true, settlerDummy: true);
        var at = Number(parts[8]);
        var lines = scenario.Lines.ToDictionary(line => Number(line["pass"]));
        var expected = new SortedDictionary<string, string>(StringComparer.Ordinal);
        for (var pass = 0; pass < Number(parts[9]); pass++)
        {
            if (pass == at)
            {
                foreach (var hut in parts[10].Split(';').Select(click => click["h@".Length..].Split(',')))
                {
                    var type = TestCatalog.BuildingOf(Number(hut[2]));
                    game.PlaceFinishedBuilding(type, Number(hut[0]) - 1, Number(hut[1]) - 1)
                        .Should()
                        .BeTrue(because: $"{name}: the hut at the flag {hut[0]},{hut[1]} has its site");
                }
            }

            game.Tick();
            foreach (var (key, value) in lines.GetValueOrDefault(pass) ?? [])
            {
                expected[key] = value;
            }

            foreach (var (key, value) in expected.Where(pair => pair.Key != "pass"))
            {
                Bytes(game, key).Should().Be(value, because: $"{name}: {key} after pass {pass}");
            }
        }

        lines.Should().NotBeEmpty();
    }

    static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    // f<slot> the four request bytes of a flag, b<slot> the status byte of a building, both numbered one higher than the engine's.
    static string Bytes(Game game, string key)
    {
        var slot = Number(key[1..]) - 1;
        if (key[0] == 'b')
        {
            return BuildingEncoder.Status(game.Buildings[slot]).ToString("X2", CultureInfo.InvariantCulture);
        }

        var first = game.Flags[slot].RequestOf(RequestWord.First);
        var second = game.Flags[slot].RequestOf(RequestWord.Second);

        return Convert.ToHexString([Class(first.Asks), first.Rank, Class(second.Asks), second.Rank]);
    }

    static byte Class(GoodClass? asks) => asks is { } a ? (byte)(1 << a.Class) : (byte)0;
}
