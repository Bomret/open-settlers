using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// computer-review-storehouse.txt holds the output of the emulator verb storereview (tools/GhidraDump/emulate.py, ADR 0008): the building review 0x46aaca on
// a world with a storehouse, whose item holds the stock, switch byte, and settlers the scenario gives, and the buildings round it. The storage searches
// 0x45d3ea and 0x45d09b are recorded and skipped there with the answer the scenario gives (their own recordings are storage-searches.txt and
// settler-searches.txt); here the real searches run over a flag table and roads staged from the scenario's FOUND signs: a second storage's flag joined
// by a road (with a carrier where the flag search finds it, and a flag that takes settlers where the pick finds it). The review must leave the recorded
// switches, flag bits, word +0x1b2, and budget, and call the searches the recorded way (calls=: which search, with which flag).
[TestClass]
public sealed class StorehouseReviewTests
{
    const string Recording = "computer-review-storehouse.txt";

    public static IEnumerable<object[]> Cases =>
        EmulatorFixture.Load(Recording).Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // The stable type of the original's type number the recordings write.
    static BuildingType TypeOf(int number) =>
        number switch
        {
            10 => BuildingType.Storehouse,
            11 => BuildingType.GuardHut,
            12 => BuildingType.Farm,
            21 => BuildingType.Watchtower,
            22 => BuildingType.LargeCastle,
            24 => BuildingType.Castle,
            _ => new BuildingType { Name = $"type-{number}" },
        };

    internal static ContentCatalog Catalog() =>
        new(
            Enumerable
                .Range(1, 26)
                .Select(code => new GoodEntry
                {
                    Name = $"good-{code}",
                    Counter = FillCounter.Low,
                    HandoverCounter = FillCounter.Low,
                    CountsAgainstResource1 = false,
                    TransportRank = code,
                    PushOutResidue = 0,
                }),
            RingSearchesTests
                .Catalog()
                .Buildings.Select(entry =>
                    entry.Name == BuildingType.Storehouse.Name ? entry with { IsStorage = true } : entry
                ),
            []
        );

    // A handler over empty tables for a test of the review that stands no storage item: a storehouse with its worker inside costs the exit's price only.
    internal static StorehouseReview Handler(PlayerBlocks players, IReadOnlyList<Building> buildings, Map map) =>
        new(
            players,
            buildings,
            map,
            new StorageTable(Catalog()),
            [],
            _ => -1,
            _ => -1,
            Catalog(),
            RingSearchesTests.Fixture
        );

    static Building BuildingOf(string item)
    {
        var bytes = Convert.FromHexString(item);
        var position = bytes[0] | (bytes[1] << 8);
        var type = (bytes[4] >> 2) & 0x1f;
        var building = new Building(
            TypeOf(type),
            (position >> 2) & 31,
            position >> 8,
            bytes[6],
            constructing: (bytes[4] & 0x80) != 0
        )
        {
            Player = bytes[4] & 3,
            IsDemolishing = (bytes[5] & 0x20) != 0,
            WorkerInside = (bytes[5] & 0x40) != 0,
            Occupied = (bytes[5] & 0x10) != 0,
            EnemyDistance = bytes[5] & 3,
        };
        // The occupied bit is one bit of the byte: a castle's is AtWork (StorehouseReview.PostOf).
        building.AtWork = building.Occupied && building.Type == BuildingType.Castle;
        building.Occupied &= building.Type != BuildingType.Castle;

        return building;
    }

    // The two bits the original's byte 1 holds for a switch: accepting clears both, refusing sets the low one, emptying out sets both.
    static int Bits(SwitchMode mode) =>
        mode switch
        {
            SwitchMode.Accept => 0,
            SwitchMode.Refuse => 1,
            _ => 3,
        };

    // What the staged world is made of beside the scenario: null keeps what the recording says.
    sealed record Staging
    {
        public bool? GoodsFound { get; init; }

        public bool? PickFound { get; init; }

        public bool OwnFlagMarked { get; init; }

        public int? Jobless { get; init; }

        public Action<Building>? Post { get; init; }
    }

    sealed record Outcome
    {
        public required int Left { get; init; }

        public required PlayerBlocks Players { get; init; }

        public required StorageItem Item { get; init; }

        public required FlagTable Flags { get; init; }

        public required List<string> Calls { get; init; }

        public required Dictionary<string, string> Expected { get; init; }
    }

    // Replays the scenario on a world whose searches are the real ones: the storehouse's flag is slot 1 and the second storage's slot 2, joined by a road
    // east that holds a carrier where the flag search finds it. The second storage's flag takes settlers where the pick finds it. With recordCalls the
    // handler is built from the real searches wrapped to log their calls; without it, through the public constructor.
    static Outcome Replay(string name, bool recordCalls, Staging? staging = null)
    {
        staging ??= new Staging { };
        var scenario = EmulatorFixture.Load(Recording).Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var catalog = Catalog();
        var players = ComputerExecutorTests.Blocks([(1, 0)]);
        var table = new BuildingTable();
        var slots = arguments[2]
            .Split(';')
            .Select(item => (Slot: Hex(item.Split('=')[0]), Item: item.Split('=')[1]))
            .ToList();
        for (var slot = 0; slot <= slots.Max(item => item.Slot); slot++)
        {
            table.Add(BuildingOf(slots.Single(item => item.Slot == slot).Item));
        }

        foreach (var building in table.Where(building => building.Type != BuildingType.Storehouse))
        {
            staging.Post?.Invoke(building);
        }

        var bench = new BehaviourBench();
        var map = new Map(MapSize.Offered[0]);
        if (arguments[3] != "-")
        {
            foreach (var node in arguments[3].Split(';'))
            {
                var p = node.Split(',').Select(Hex).ToArray();
                ref var at = ref map.At(p[0], p[1]);
                at.Object = new MapObject { Code = (byte)(p[5] & 0x7f) };
                at.LinkTo(p[6]);
            }
        }

        // The storehouse's item and its flag (the recording's flag slot 1), as the verb stands them.
        var store = arguments[5].Split('/');
        var storages = new StorageTable(catalog);
        var item = storages.Allocate(1);
        var flags = bench.Flags;
        flags.Add(0, 0);
        flags.Add(2, 0);
        flags.Add(4, 0);
        var storehouse = table.First(building => building.Type == BuildingType.Storehouse);
        item.Anchor(table.SlotOf(storehouse), 1);
        item.Place(
            store[0]
                .Split('+', StringSplitOptions.RemoveEmptyEntries)
                .Select(stock => stock.Split('='))
                // The item's words from +0x3a on are no stock (the outstanding slots, the engine holds none): they weigh nothing, as the recording shows.
                .Where(pair => Hex(pair[0]) <= 0x38)
                .ToDictionary(pair => new Good { Name = $"good-{(Hex(pair[0]) - 6) / 2 + 1}" }, pair => Hex(pair[1]))
        );

        var byteOne = Hex(store[1]);
        item.GoodsSwitch = (byteOne & 3) switch
        {
            0 => SwitchMode.Accept,
            1 => SwitchMode.Refuse,
            _ => SwitchMode.EmptyOut,
        };
        item.SettlersSwitch = ((byteOne >> 2) & 3) switch
        {
            0 => SwitchMode.Accept,
            1 => SwitchMode.Refuse,
            _ => SwitchMode.EmptyOut,
        };
        item.JoblessCount = (ushort)(staging.Jobless ?? Hex(store[2]));
        var flagBytes = store[3].Split(',').Select(Hex).ToArray();
        flags[1].AcceptsSettlers = staging.OwnFlagMarked || (flagBytes[0] & 0x80) != 0;
        flags[1].AcceptsGoods = staging.OwnFlagMarked || (flagBytes[1] & 0x80) != 0;

        var goodsFound = staging.GoodsFound ?? store[4][0] == '+';
        var pickFound = staging.PickFound ?? store[4][1] == '+';
        if (goodsFound || pickFound)
        {
            var second = storages.Allocate(1);
            second.Anchor(90, 2);
            flags[2].AcceptsGoods = true;
            flags[2].AcceptsSettlers = pickFound;
            bench.Join(1, 0, 2, 3, carrier: goodsFound);
        }

        var fields = players.FieldsOf(1)!;
        players.Countdowns(1).Second = Hex(store[5]);

        var calls = new List<string>();
        var goods = new GoodsTransport(bench.Movement, flags, bench.Roads, bench.History);
        var handler = recordCalls
            ? new StorehouseReview(
                players,
                table,
                map,
                storages,
                flags,
                flag =>
                {
                    calls.Add($"fs{flag}");
                    return goods.FlagStorageSearch(flag);
                },
                flag =>
                {
                    calls.Add($"sp{flag}");
                    return new StorageSearch(flags, bench.Roads, storages).Pick(flag);
                },
                catalog,
                RingSearchesTests.Fixture
            )
            : new StorehouseReview(
                players,
                table,
                map,
                storages,
                flags,
                goods,
                bench.Roads,
                catalog,
                RingSearchesTests.Fixture
            );
        var sink = new CommandSink(players, () => 0, (_, _) => false);
        var review = new BuildingReview(players, table, map, () => sink, handler);

        fields.ReviewCursor = (ushort)Hex(arguments[1]);
        var left = review.Run(1);

        return new Outcome
        {
            Left = left,
            Players = players,
            Item = item,
            Flags = flags,
            Calls = calls,
            Expected = scenario.Lines.Single(),
        };
    }

    static void ShouldLeaveTheRecordedState(Outcome outcome)
    {
        var expected = outcome.Expected;
        ((ushort)outcome.Left)
            .ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["left"], because: "the budget left");
        outcome
            .Players.FieldsOf(1)!
            .ReviewCursor.ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["cursor"], because: "the cursor");
        var expectedByte = Hex(expected["b1"]);
        Bits(outcome.Item.GoodsSwitch)
            .Should()
            .Be(expectedByte & 3, because: "bits 0 and 1 of the item's byte 1: the goods switch");
        Bits(outcome.Item.SettlersSwitch)
            .Should()
            .Be((expectedByte >> 2) & 3, because: "bits 2 and 3 of the item's byte 1: the settlers switch");
        outcome
            .Flags[1]
            .AcceptsSettlers.Should()
            .Be((Hex(expected["f42"]) & 0x80) != 0, because: "bit 7 of the flag's byte +0x42");
        outcome
            .Flags[1]
            .AcceptsGoods.Should()
            .Be((Hex(expected["f44"]) & 0x80) != 0, because: "bit 7 of the flag's byte +0x44");
        outcome
            .Players.Countdowns(1)
            .Second.ToString("x", CultureInfo.InvariantCulture)
            .Should()
            .Be(expected["c"], because: "the word +0x1b2");
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheReviewThroughThePublicConstructorLeavesTheRecordedSwitchesAndBudgetOfAStorehouse(string name) =>
        ShouldLeaveTheRecordedState(Replay(name, recordCalls: false));

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void TheReviewCallsTheSearchesWithTheFlagAndInTheOrderTheRecordingHolds(string name)
    {
        var outcome = Replay(name, recordCalls: true);

        ShouldLeaveTheRecordedState(outcome);
        (outcome.Calls.Count == 0 ? "-" : string.Join(",", outcome.Calls))
            .Should()
            .Be(
                outcome.Expected["calls"],
                because: "fs is the flag search, sp the pick, each with the flag slot it is given"
            );
    }

    // The scenario whose storehouse sits above the goods threshold and, with 200 settlers without a job, above the settlers threshold of row 0.
    const string BothOver = "row0-empty-at-t0";

    static (SwitchMode Goods, SwitchMode Settlers, bool AcceptsGoods, bool AcceptsSettlers, int Second) Judged(
        Staging staging
    )
    {
        var outcome = Replay(BothOver, recordCalls: false, staging with { Jobless = 200 });

        return (
            outcome.Item.GoodsSwitch,
            outcome.Item.SettlersSwitch,
            outcome.Flags[1].AcceptsGoods,
            outcome.Flags[1].AcceptsSettlers,
            outcome.Players.Countdowns(1).Second
        );
    }

    [TestMethod]
    public void AStorehouseWithAnotherStorageToSendToEmptiesBothSwitchesOutAndAddsBothSumsToTheCountdown()
    {
        Judged(new Staging { GoodsFound = true, PickFound = true })
            .Should()
            .Be((SwitchMode.EmptyOut, SwitchMode.EmptyOut, false, false, 0x2328 + 0xbb8));
    }

    [TestMethod]
    public void AStorehouseWithNoOtherStorageToSendToAcceptsBothAndMarksItsFlag()
    {
        Judged(new Staging { GoodsFound = false, PickFound = false })
            .Should()
            .Be((SwitchMode.Accept, SwitchMode.Accept, true, true, 0));
    }

    [TestMethod]
    public void TheGoodsSearchAloneEmptiesTheGoodsOutAndTheSettlersPickAloneEmptiesTheSettlersOut()
    {
        Judged(new Staging { GoodsFound = true, PickFound = false })
            .Should()
            .Be((SwitchMode.EmptyOut, SwitchMode.Accept, false, true, 0x2328));
        Judged(new Staging { GoodsFound = false, PickFound = true })
            .Should()
            .Be((SwitchMode.Accept, SwitchMode.EmptyOut, true, false, 0xbb8));
    }

    // The goods search answers none at once on a start flag that is marked, so a storehouse that accepts keeps accepting its goods; the pick answers the
    // flag itself where it takes settlers, so the settlers part still empties out.
    [TestMethod]
    public void AStorehouseWhoseOwnFlagIsMarkedKeepsAcceptingGoodsAndItsPickFindsItself()
    {
        Judged(
                new Staging
                {
                    GoodsFound = true,
                    PickFound = true,
                    OwnFlagMarked = true,
                }
            )
            .Should()
            .Be((SwitchMode.Accept, SwitchMode.EmptyOut, true, false, 0xbb8));
    }

    // The attack target check (0x47509c) and this post check (0x46b349) read the same bit; a hut is occupied by Occupied, a castle by AtWork.
    [TestMethod]
    public void APostIsOccupiedWhereEitherPropertyOfTheOccupiedBitIsSetAndNotWhereNeitherIs()
    {
        var results = new List<SwitchMode>();
        foreach (var (occupied, atWork) in new[] { (true, false), (false, true), (false, false) })
        {
            var outcome = Replay(
                BothOver,
                recordCalls: false,
                new Staging
                {
                    GoodsFound = true,
                    Post = building =>
                    {
                        building.Occupied = occupied;
                        building.AtWork = atWork;
                    },
                }
            );
            results.Add(outcome.Item.GoodsSwitch);
        }

        results.Should().Equal(SwitchMode.EmptyOut, SwitchMode.EmptyOut, SwitchMode.Accept);
    }
}
