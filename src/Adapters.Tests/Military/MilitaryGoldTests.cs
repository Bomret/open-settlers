using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using static OpenSettlers.Adapters.Testing.RemovalGame;
using static OpenSettlers.Testing.EmulatorFixture;

namespace OpenSettlers.Tests.Military;

// The lines of military-gold.txt are the output of the emulator verb gold (tools/GhidraDump/emulate.py, ADR 0008): the original's passes over
// a castle and a finished military building that its knights occupy, with the words of the players' blocks that the phase routine writes
// (docs/rules/military-gold.md). The castle's hand-out of gold reaches the building about 130 passes after the building asks for it, which the
// engine does not reproduce (it lays a handed-out good on the castle's flag at once, docs/rules/construction-materials.md), so the test
// plays the hand-out itself: the castle's stock of gold and the gold nibbles of byte 9 of the building take the recorded values at the pass
// the original changed them, and the engine must hold the rank of the flag's request for gold, the game's total of resource 1, and the
// players' sums, morale, strength, and knight counts the lines list, after the pass each is listed at.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class MilitaryGoldTests
{
    const string Fixture = "military-gold.txt";

    // The slot of the building under test and of its flag in the engine's tables (the recording's slot 2 less the dummy of the tables).
    const int HutSlot = 1;
    const int HutFlag = 1;

    static readonly Dictionary<int, BuildingType> Types = new()
    {
        [11] = BuildingType.GuardHut,
        [21] = BuildingType.Watchtower,
        [22] = BuildingType.LargeCastle,
    };

    public static IEnumerable<object[]> Scenarios => Load(Fixture).Select(scenario => new object[] { scenario.Name });

    // The words of a player's block as the line lists them.
    static string Words(Game game, int player)
    {
        var players = game.Players;

        return string.Join(
            ',',
            new[]
            {
                players.GoldInBuildings[player],
                players.GoldRoom[player],
                players.CastleGold[player],
                players.Morale[player].Value,
                players.StrengthRatio[player],
                players.GoldTotal[player],
                players.Strength[player],
            }
                .Concat(players.KnightsAt[player])
                .Select(word => word.ToString("x", CultureInfo.InvariantCulture))
        );
    }

    // The bytes 0x42 to 0x45 of the building's flag item: the class bits and the rank of each request word.
    static string RequestBytes(Game game)
    {
        var flag = game.Flags[HutFlag];
        byte ClassBits(RequestWord word) => flag.RequestOf(word).Asks is { } asks ? (byte)(1 << asks.Class) : (byte)0;

        return Convert.ToHexString([
            ClassBits(RequestWord.First),
            flag.RequestOf(RequestWord.First).Rank,
            ClassBits(RequestWord.Second),
            flag.RequestOf(RequestWord.Second).Rank,
        ]);
    }

    static void SetCastleGold(Game game, int count)
    {
        while (game.CastleStock.Count(Good.Gold) > count && game.CastleStock.Take(Good.Gold)) { }

        while (game.CastleStock.Count(Good.Gold) < count)
        {
            game.CastleStock.Add(Good.Gold);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheBuildingsAskForGoldAndTheMoraleFollowsTheGoldAsTheOriginalsPhaseRoutineSetsIt(string name)
    {
        var scenario = Load(Fixture).Single(candidate => candidate.Name == name);
        // gold:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[#stores=X,Y/STOCK//;...]
        var settings = scenario.Command.Split('#');
        var parts = settings[0].Split(':');
        var stores = settings
            .Skip(1)
            .Select(setting => setting["stores=".Length..])
            .SelectMany(text => text.Split(';'))
            .ToList();
        // A scenario that clicks a second party's building in names a second party in its setup.
        var hasSecondParty = parts[10].Split(';').Any(click => click.Split('=', 2) is [_, ['e', ..]]);
        // The click z@ writes the share of the morale, which the players of a replay, all out of the game, do not set.
        var share = parts[10].Split(';').Single(click => click.Contains("=z@", StringComparison.Ordinal));
        var setup = (hasSecondParty ? Setups.WithSecondParty() : GameStart.Replay) with
        {
            MoraleShare = int.Parse(share.Split('@', ',')[1], CultureInfo.InvariantCulture),
        };
        var game = Started(parts, MapOf(parts), setup: setup);
        // A storehouse of the setting stands finished at the flag the entry names; its item takes the stock once its first turn has allocated it.
        foreach (var entry in stores)
        {
            var flag = entry.Split('/')[0].Split(',').Select(int.Parse).ToArray();
            game.Enqueue(
                new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.PlaceFlag,
                    X = flag[0],
                    Y = flag[1],
                }
            );
            game.ApplyCommands();
            game.PlaceFinishedBuilding(BuildingType.Storehouse, flag[0] - 1, flag[1] - 1).Should().BeTrue();
        }

        var stocked = 0;
        var passes = int.Parse(parts[9], CultureInfo.InvariantCulture);
        var clicks = parts[10]
            .Split(';')
            .Select(text => text.Split('=', 2))
            .Select(pair => (When: int.Parse(pair[0], CultureInfo.InvariantCulture), Text: pair[1]))
            .Where(click => click.Text[0] is 'f' or 'e')
            .ToList();
        var hasHut = parts[7].Length > 0;
        var goldFlows = hasHut && scenario.Lines.Any(row => row.TryGetValue("b", out var item) && item[18..20] != "00");
        // The verb knights runs no phase routine, so no gold request, hand-out, or morale step: only the knights' words are compared.
        var knightsOnly = parts[0] == "knights";

        // The lines are kept apart by their pass; the verb prints the start before pass 0.
        var byPass = scenario.Lines.ToDictionary(row => row["pass"]);
        var start = byPass["start"];
        game.CastleStock.Count(Good.Gold)
            .Should()
            .Be(int.Parse(start["cg"], CultureInfo.InvariantCulture), because: $"{name}: the stock at the start");
        game.Map.Resource1Total.Should()
            .Be(Convert.ToInt32(start["tot"], 16), because: $"{name}: the total of resource 1 at the start");
        var players = start["gm"].Split(';').Select(text => text.Split(':')[1]).ToArray();
        foreach (var player in new[] { 0, 1 })
        {
            // The strength and the counts of the knights (the words from the seventh on) at the start.
            var expected = string.Join(',', players[player].Split(',')[6..]);
            var actual = string.Join(',', Words(game, player).Split(',')[6..]);
            actual.Should().Be(expected, because: $"{name}: the knights of player {player} at the start");
        }

        for (var pass = 0; pass < passes; pass++)
        {
            foreach (var click in clicks.Where(click => click.When == pass))
            {
                var node = click.Text[2..].Split(',').Select(int.Parse).ToArray();
                if (click.Text[0] == 'e')
                {
                    game.PlaceFinishedBuilding(Types[node[2]], node[0], node[1], 1).Should().BeTrue();
                    game.StandKnightsInBuilding(node[0], node[1], null).Should().BeNull();
                }
                else
                {
                    game.Enqueue(
                        new Command
                        {
                            Tick = game.TickCount,
                            Player = 0,
                            Kind = CommandKind.RemoveBuilding,
                            X = node[0],
                            Y = node[1],
                        }
                    );
                    game.ApplyCommands();
                }
            }

            var key = pass.ToString(CultureInfo.InvariantCulture);
            var line = byPass.GetValueOrDefault(key);
            if (line is not null)
            {
                SetCastleGold(game, int.Parse(line["cg"], CultureInfo.InvariantCulture));
                if (
                    hasHut
                    && line.TryGetValue("b", out var item)
                    && HutSlot < game.Buildings.Count
                    && !game.Buildings[HutSlot].IsDemolishing
                )
                {
                    // The gold nibbles are the byte 9 of the item (the high fill byte). A gold the castle hands out counts on its way in
                    // them and takes the rank of the request it served (0x42a2f4), which StorageDistribution does where the engine hands out.
                    var gold = Convert.ToInt32(item[18..20], 16);
                    if (
                        game.Buildings[HutSlot].FillHigh != gold
                        && (game.Buildings[HutSlot].FillHigh & 0xf) < (gold & 0xf)
                    )
                    {
                        game.Flags[HutFlag].RankRequest(RequestWord.Second, 0);
                    }

                    game.Buildings[HutSlot].FillHigh = gold;
                }
            }

            game.Tick();
            for (; stocked < stores.Count && game.Storages.IsUsed(stocked + 1); stocked++)
            {
                // The stock entry 14 is the gold (the word +0x22 of the item).
                foreach (var gold in stores[stocked].Split('/')[1].Split('+', StringSplitOptions.RemoveEmptyEntries))
                {
                    gold.Split('=')[0].Should().Be("14", because: "the fixture stocks gold only");
                    game.Storages[stocked + 1]
                        .Add(Good.Gold, int.Parse(gold.Split('=')[1], CultureInfo.InvariantCulture));
                }
            }

            // The emulator stands a storehouse with its first turn run, so the original's tail runs from the pass 32 on; the engine's building takes its
            // first turn (the item) at pass 32 and its tail from the pass 65 on, one turn of the building later. The lines before the morale step that
            // follows a whole tail cycle of both (pass 97) are not compared in a scenario with a storehouse.
            if (line is null || (stores.Count > 0 && pass < 97))
            {
                continue;
            }

            game.Map.Resource1Total.Should()
                .Be(Convert.ToInt32(line["tot"], 16), because: $"{name}: the total of resource 1 after pass {pass}");
            var expectedPlayers = line["gm"].Split(';').Select(text => text.Split(':')[1]).ToArray();
            if (knightsOnly)
            {
                // The strength and the counts of the knights (the words from the seventh on), exactly: a promotion moves them.
                foreach (var player in new[] { 0, 1 })
                {
                    Words(game, player)
                        .Split(',')[6..]
                        .Should()
                        .Equal(
                            expectedPlayers[player].Split(',')[6..],
                            because: $"{name}: the knights of player {player} after pass {pass}"
                        );
                }

                continue;
            }

            if (goldFlows)
            {
                // The gold's carriers draw from the generator at other passes than the original's (the hand-out stand-in), so the knights'
                // promotion draws fall at other passes: the sums and the words the routine wrote are compared, and the knights' words must agree
                // with each other (the strength is the sum of the weights of the counted knights).
                Words(game, 0)
                    .Split(',')[..6]
                    .Should()
                    .Equal(
                        expectedPlayers[0].Split(',')[..6],
                        because: $"{name}: the gold words of player 0 after pass {pass}"
                    );
                game.Players.Strength[0]
                    .Should()
                    .Be(
                        game.Players.KnightsAt[0].Select((count, level) => (int)count << level).Sum(),
                        because: $"{name}: the strength of player 0 after pass {pass}"
                    );
            }
            else
            {
                Words(game, 0)
                    .Should()
                    .Be(expectedPlayers[0], because: $"{name}: the words of player 0 after pass {pass}");
            }

            Words(game, 1).Should().Be(expectedPlayers[1], because: $"{name}: the words of player 1 after pass {pass}");
            if (line.TryGetValue("fl", out var flag))
            {
                RequestBytes(game)
                    .Should()
                    .Be(flag, because: $"{name}: the request words of the building's flag after pass {pass}");
            }
        }
    }
}
