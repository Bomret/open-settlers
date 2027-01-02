using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Settlers;

// The settler supply (docs/rules/new-settlers.md) on made-up tables, with no install: the map of the seed 1234,5678,9ABC with
// its castle at 15,5 and its flag at 16,6, no tree anywhere, and the flags 18,6, 19,4, and 17,3, as SettlerJobTests lays them.
// At rate 40 a period is 1000 clock units, 125 passes; at rate 0 it is 3000, 375 passes.
[TestClass]
public sealed class SettlerSupplyTests
{
    const int RateForty = 40;
    const int PeriodForty = 125;

    static Game Town(bool supply = true, int rate = RateForty, bool castle = true)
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

        var game = GameFactory.Create(MadeProgram.Made(), map, settlerSupply: supply, settlerRate: rate);
        if (castle)
        {
            Do(game, CommandKind.PlaceCastle, 15, 5);
        }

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

    // The passes, counted from the game's first, at whose end the settler table had grown.
    static List<long> Growth(Game game, int passes)
    {
        var grown = new List<long>();
        for (var pass = 0; pass < passes; pass++)
        {
            var before = game.Settlers.Count;
            game.Tick();
            if (game.Settlers.Count > before)
            {
                grown.Add(game.TickCount);
            }
        }

        return grown;
    }

    static void Empty(Game game, Good good)
    {
        while (game.CastleStock.Take(good)) { }
    }

    [TestMethod]
    public void AGameWithoutTheSupplyMakesNoSettler()
    {
        var game = Town(supply: false);
        var count = game.Settlers.Count;

        Growth(game, 10000).Count.Should().Be(0);
        game.Settlers.Count.Should().Be(count);
        game.SupplyState.Should().BeNull();
    }

    [TestMethod]
    public void BeforeTheCastleNoSettlerIsMadeAndTheSupplyStaysAtItsStart()
    {
        var game = Town(castle: false);
        // The timer's state; the cap is worked out at phase 32 for a player in the game whether or not its castle stands.
        string Timer()
        {
            var supply = game.SupplyState!;

            return $"{supply.Countdown} {supply.LastClock} {supply.KnightAccumulator} {supply.KnightsOwed} {supply.Running}";
        }

        var start = Timer();

        Growth(game, 1000).Count.Should().Be(0);
        Timer().Should().Be(start);
        ((int)game.SupplyState!.Countdown).Should().Be(1000);
    }

    [TestMethod]
    public void TheFirstSettlerComesOnePeriodAfterAPlacementAtALaterTick()
    {
        var game = Town(castle: false);
        for (var pass = 0; pass < 2000; pass++)
        {
            game.Tick();
        }

        // The castle is placed in the tick 2000, whose pass moves the clock 8 units past the placement.
        Do(game, CommandKind.PlaceCastle, 15, 5);
        var grown = Growth(game, 3 * PeriodForty);

        // The countdown goes below zero in the pass after the one that moves the clock a full period past the placement.
        grown[0]
            .Should()
            .Be(2001 + PeriodForty, because: "one full period after the placement, no burst for the passes before it");
        grown.Count.Should().Be(3);
        (grown[1] - grown[0]).Should().Be(PeriodForty);
    }

    [TestMethod]
    public void AtRateZeroThePeriodIs375Passes()
    {
        var game = Town(rate: 0);
        var grown = Growth(game, 1200);

        grown.Count.Should().Be(3);
        grown[0].Should().Be(1 + 375);
        (grown[1] - grown[0]).Should().Be(375);
    }

    [TestMethod]
    public void TheTimerKeepsItsPeriodAcrossTheClockWrap()
    {
        var game = Town();
        // The 16-bit clock wraps every 8192 passes.
        var grown = Growth(game, 8192 + 4 * PeriodForty);

        (grown[^1] > 8192).Should().BeTrue();
        grown
            .Zip(grown.Skip(1), (a, b) => (int)(b - a))
            .ToList()
            .Should()
            .Equal(Enumerable.Repeat(PeriodForty, grown.Count - 1).ToList());
    }

    [TestMethod]
    public void ANewSettlerWaitsInTheCastleWithoutAJob()
    {
        var game = Town();
        var count = game.Settlers.Count;
        Growth(game, PeriodForty + 1);

        var settler = game.Settlers[count];
        settler.Job.Should().Be(new Jobless());
        (((int, int))((settler.X, settler.Y))).Should().Be((15, 5), because: "on the castle's node");
        settler.Activity.Should().BeAssignableTo<WaitsInCastle>();
        game.History.SettlerId(count).Should().NotBe(default, because: "the history knows the settler");
    }

    [TestMethod]
    public void AnOwedKnightIsMadeWhereTheStockHoldsASwordAndAShield()
    {
        var game = Town();
        game.CastleStock.Add(Good.Sword);
        game.CastleStock.Add(Good.Shield);
        var swords = game.CastleStock.Count(Good.Sword);
        var shields = game.CastleStock.Count(Good.Shield);
        var count = game.Settlers.Count;

        // From 0x8000, the second try carries: it owes a knight.
        Growth(game, 2 * PeriodForty + 1);

        game.Settlers[count].Job.Should().Be(new Jobless());
        game.Settlers[count + 1].Job.Should().Be(new Knight(0));
        game.CastleStock.Count(Good.Sword).Should().Be(swords - 1);
        game.CastleStock.Count(Good.Shield).Should().Be(shields - 1);
        game.SupplyState!.KnightsOwed.Should().Be(0);
    }

    [TestMethod]
    public void WithoutSwordsOrShieldsTheKnightStaysOwedAndAThirdIsNotCounted()
    {
        var game = Town();
        Empty(game, Good.Sword);
        var count = game.Settlers.Count;

        // The second, the fifth, and the eighth try carry.
        Growth(game, 8 * PeriodForty + 1);

        game.Settlers.Count.Should().Be(count + 8);
        game.Settlers.Skip(count).All(settler => settler.Job == new Jobless()).Should().BeTrue();
        game.SupplyState!.KnightsOwed.Should().Be(2);
    }

    // The castle holds two settlers without a job (its castle command names its settlers), which ConstructionWorld's two roads take;
    // the road from 17,3 asks for a third before the supply's first settler comes, a period after the castle stands.
    [TestMethod]
    public void ARoadThatFoundNoSettlerGetsTheNewOne()
    {
        var game = ConstructionWorld.Create(
            settlerSupply: true,
            settlerRate: RateForty,
            castleSettlers: [new Jobless(), new Jobless(), .. ConstructionWorld.CastleJobsWithout(new Jobless())]
        );
        // The two carriers have left for their roads.
        ConstructionWorld.Run(game, 60);
        ConstructionWorld.OfJob(game, new Carrier()).Length.Should().Be(2);
        ConstructionWorld
            .OfJob(game, new Jobless())
            .Should()
            .BeEmpty(because: "the castle holds no settler without a job");

        var count = game.Settlers.Count;
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 17, 3, [0, 1]);
        ConstructionWorld.Run(game, 40);

        ConstructionWorld.OfJob(game, new Carrier()).Length.Should().Be(2, because: "no carrier for the third road");

        ConstructionWorld.Run(game, PeriodForty + 120);

        var carrier = game.Settlers.Skip(count).Single(settler => settler.Job == new Carrier());
        carrier.Activity.Should().NotBeAssignableTo<WaitsInCastle>(because: "it has left the castle");
    }

    [TestMethod]
    public void SettlersLeaveTheCastleWhileANewOneWaitsInIt()
    {
        var game = ConstructionWorld.Create(settlerSupply: true, settlerRate: RateForty);
        var count = game.Settlers.Count;
        ConstructionWorld.Run(game, PeriodForty + 20);
        game.Settlers[count]
            .Activity.Should()
            .BeAssignableTo<WaitsInCastle>(because: "a new settler waits in the castle");

        ConstructionWorld.Do(game, CommandKind.BuildRoad, 17, 3, [0, 1]);
        ConstructionWorld.Run(game, 120);

        var carriers = ConstructionWorld.OfJob(game, new Carrier());
        carriers.Length.Should().Be(3, because: "the third road has its carrier");
        carriers
            .All(carrier => carrier.Activity is not WaitsInCastle)
            .Should()
            .BeTrue(because: "every carrier has left the castle");
    }

    // Map_SetGeometry (0x42195c): (width / 32) * (height / 32) * 500 for the 32 x 32, 64 x 32, 64 x 64, and 512 x 256 maps.
    [TestMethod]
    [DataRow(1, 500)]
    [DataRow(2, 1000)]
    [DataRow(3, 2000)]
    [DataRow(8, 64000)]
    public void EachMapSizeGivesItsSettlerTableSize(int value, int size)
    {
        MapSize.TryFromValue(value, out var mapSize, out _);

        SettlerTable.SizeOf(mapSize!).Should().Be(size);
    }

    // The original's slot 0 is a dummy that MapGen_InitParams takes from the table's free count, so a game holds one settler less
    // than the table's size; the engine's table has no dummy.
    static void FillTo(Game game, int count)
    {
        var table = (SettlerTable)game.Settlers;
        while (table.Count < count)
        {
            table.Add(new Settler(new Jobless(), 0, 0, 0, 0, new RawState { StateCode = 0 }));
        }
    }

    [TestMethod]
    public void ATableOneShortOfFullTakesOneMoreSettlerAndAFullTableNone()
    {
        var game = Town();
        var held = ((SettlerTable)game.Settlers).Capacity - 1;
        held.Should().Be(499);
        FillTo(game, held - 1);

        var grown = Growth(game, 3 * PeriodForty);

        grown.Count.Should().Be(1, because: "one settler fills the table");
        game.Settlers.Count.Should().Be(held);
        ((int)game.SupplyState!.KnightAccumulator)
            .Should()
            .Be(0x6A60, because: "the periods pass and feed the knight accumulator all the same");
    }

    [TestMethod]
    public void TheCapIsWorkedOutAtPhase32WithoutTheGoodsHandOut()
    {
        var game = Town();
        game.SupplyState!.Cap.Should().Be(0, because: "no cap is worked out before the first phase 32");

        while (game.PassPhase != 32)
        {
            game.Tick();
        }

        game.SupplyState!.Cap.Should().Be(500, because: "one player's cap is the table's size");
        game.SupplyState.MayMake.Should().BeTrue();
    }

    // A finished storehouse with its flag at the node: its first turn gives it its item, which the call returns.
    static StorageItem Storehouse(Game game, int flagX, int flagY)
    {
        Do(game, CommandKind.PlaceFlag, flagX, flagY);
        game.PlaceFinishedBuilding(BuildingType.Storehouse, flagX - 1, flagY - 1).Should().BeTrue();
        var slot = game.Storages.NextSlot;
        for (var pass = 0; pass < 200 && !game.Storages.IsUsed(slot); pass++)
        {
            game.Tick();
        }

        return game.Storages[slot];
    }

    // The settlers the supply made over the passes, in the order it made them: those that were not in the table before, which a freed slot's reuse
    // keeps out of the order of the slots.
    // A settler is taken as the pass that made it ends, before a request sends it out and it comes home to another storage.
    static List<Settler> Made(Game game, int passes)
    {
        var known = new HashSet<Settler>(game.Settlers);
        var made = new List<Settler>();
        for (var pass = 0; pass < passes; pass++)
        {
            game.Tick();
            foreach (var settler in game.Settlers.Where(known.Add))
            {
                made.Add(
                    new Settler(
                        settler.Job,
                        settler.Player,
                        settler.X,
                        settler.Y,
                        settler.Stamp,
                        new WaitsInCastle { Storage = ((WaitsInCastle)settler.Activity).Storage }
                    )
                );
            }
        }

        return made;
    }

    static int[] Homes(IEnumerable<Settler> made) =>
        [.. made.Select(settler => ((WaitsInCastle)settler.Activity).Storage)];

    [TestMethod]
    public void NewSettlersAreSplitOverTheStoragesTheFirstWithNoneWithoutAJobThenTheOneWithTheFewest()
    {
        var game = Town();
        Empty(game, Good.Sword);
        var a = Storehouse(game, 19, 9);
        var b = Storehouse(game, 14, 10);

        var made = Made(game, 4 * PeriodForty);

        Homes(made).Should().Equal([a.Slot, b.Slot, a.Slot, b.Slot]);
        var settler = made[0];
        (((int, int))((settler.X, settler.Y)))
            .Should()
            .Be((18, 8), because: "on the node of the storehouse's building");
        a.JoblessCount.Should().BeGreaterThanOrEqualTo(2);
        b.JoblessCount.Should().BeGreaterThanOrEqualTo(2);
    }

    [TestMethod]
    public void AStorageThatBarsNewSettlersGetsNone()
    {
        var game = Town();
        Empty(game, Good.Sword);
        var a = Storehouse(game, 19, 9);
        var b = Storehouse(game, 14, 10);
        a.SettlersSwitch = SwitchMode.Refuse;

        var made = Made(game, 4 * PeriodForty);

        Homes(made).Should().NotContain(a.Slot).And.Contain(b.Slot);
        a.JoblessCount.Should().Be(0);
    }

    [TestMethod]
    public void AnOwedKnightIsMadeInTheOnlyStorageThatHoldsASwordAndAShieldWhateverTheOthersHold()
    {
        var game = Town();
        Empty(game, Good.Sword);
        Empty(game, Good.Shield);
        var a = Storehouse(game, 19, 9);
        var b = Storehouse(game, 14, 10);
        b.Add(Good.Sword);
        b.Add(Good.Shield);

        var made = Made(game, 2 * PeriodForty);

        Homes(made).Should().Equal(a.Slot, b.Slot);
        made[1].Job.Should().Be(new Knight(0));
        b.Count(Good.Sword).Should().Be(0);
        b.JoblessCount.Should().Be(0, because: "the knight took the job the new settler counted");
    }

    [TestMethod]
    public void AKnightTryThatFindsNoStorageWithBothWeaponsMakesTheSettlerWithoutAJobInTheFewestStorage()
    {
        var game = Town();
        Empty(game, Good.Sword);
        var a = Storehouse(game, 19, 9);

        var made = Made(game, 2 * PeriodForty);

        // The storehouse holds fewer settlers without a job than the castle.
        Homes(made).Should().Equal(a.Slot, a.Slot);
        made[1].Job.Should().Be(new Jobless());
        game.SupplyState!.KnightsOwed.Should().Be(1, because: "the knight stays owed");
    }

    [TestMethod]
    public void APlayerWithNoStorageMakesNoSettlerAndTheGameRunsOn()
    {
        var game = Town();
        foreach (var settler in game.Settlers)
        {
            settler.Activity = new Freed();
        }

        game.Storages.Free(0);
        var count = game.Settlers.Count;

        Growth(game, 3 * PeriodForty).Should().BeEmpty();

        game.Settlers.Count.Should().Be(count);
        game.SupplyState!.Countdown.Should().NotBe(0, because: "the periods pass all the same");
    }

    // The passes at which each of two players gained a settler, with their castles at 10,10 and 10,26 on flat grass and the game's rate 20.
    static (long[] Player0, long[] Player1) GrowthOfTwo(byte? rate0, byte? rate1, int passes)
    {
        var game = GameFactory.Create(
            MadeProgram.MadeTables(),
            Layout.Read(LayoutText.Text(), "t").Layout!.BuildMap(),
            settlerSupply: true,
            settlerRate: 20,
            setup: new GameStart
            {
                Players =
                [
                    new PlayerSetup { Player = 0, SettlerRate = rate0 },
                    new PlayerSetup { Player = 1, SettlerRate = rate1 },
                ],
            }
        );
        for (var player = 0; player < 2; player++)
        {
            game.Enqueue(
                new Command
                {
                    Tick = 0,
                    Player = player,
                    Kind = CommandKind.PlaceCastle,
                    X = 10,
                    Y = 10 + 16 * player,
                }
            );
        }

        game.Tick();
        List<long>[] grown =
        [
            [],
            [],
        ];
        for (var pass = 0; pass < passes; pass++)
        {
            int[] before = [CountOf(game, 0), CountOf(game, 1)];
            game.Tick();
            for (var player = 0; player < 2; player++)
            {
                if (CountOf(game, player) > before[player])
                {
                    grown[player].Add(game.TickCount);
                }
            }
        }

        return ([.. grown[0]], [.. grown[1]]);
    }

    static int CountOf(Game game, int player) => game.Settlers.Count(settler => settler.Player == player);

    // In 800 passes a player gains a settler every 375 passes at rate 0, every 250 at rate 20, and every 125 at rate 40.
    [TestMethod]
    [DataRow((byte)0, (byte)40, 2, 6)]
    [DataRow((byte)40, (byte)0, 6, 2)]
    [DataRow((byte)0, null, 2, 3)]
    [DataRow(null, (byte)40, 3, 6)]
    [DataRow(null, null, 3, 3)]
    public void EachPlayerGainsSettlersAtItsOwnRateAndAtTheGamesRate20WhereItsSetupNamesNone(
        byte? rate0,
        byte? rate1,
        int gained0,
        int gained1
    )
    {
        var (player0, player1) = GrowthOfTwo(rate0, rate1, 800);

        new[] { player0.Length, player1.Length }.Should().Equal(gained0, gained1);
    }

    [TestMethod]
    public void AnotherRateOfOnePlayerLeavesTheOthersSettlersComingAtTheSamePasses()
    {
        var slow = GrowthOfTwo(30, 0, 800);
        var fast = GrowthOfTwo(30, 40, 800);

        fast.Player1.Should().NotEqual(slow.Player1);
        fast.Player0.Should().Equal(slow.Player0);
    }

    [TestMethod]
    public void ARateOfASetupAbove40IsRefused()
    {
        FluentActions
            .Invoking(() => GrowthOfTwo(0, 41, 0))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>()
            .WithMessage("*41*");
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(41)]
    public void ARateOutside0To40IsRefused(int rate)
    {
        FluentActions
            .Invoking(() => Town(rate: rate, castle: false))
            .Should()
            .ThrowExactly<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void WithTheSupplyOffTheRateIsNotRead()
    {
        Town(supply: false, rate: 41, castle: false).SupplyState.Should().BeNull();
    }

    [TestMethod]
    public void TwoGamesThatDifferOnlyInTheSupplysStateGiveDifferentDigests()
    {
        var a = Town(rate: 40);
        var b = Town(rate: 39);

        b.Digest().Should().NotBe(a.Digest());
    }
}
