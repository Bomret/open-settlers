using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using static OpenSettlers.Adapters.Testing.ConverterWorld;

namespace OpenSettlers.Tests.Jobs;

// The converter worker's rules (ADR 0022) on made-up tables (no install), in the world of SawmillTests: a finished `test-converter`
// of a set's own at 14,8 with its flag at 15,9 (slot 4), which a road joins to the castle's flag at 16,6 (slot 0). Its recipe takes a log,
// works a stretch with the node held and one with it free, and makes a stone. The worker is a jobless settler of the castle who takes up
// the converter worker's job. The values the original gives are in the tests of the original's converters (SawmillerTests, MillerTests,
// BakerWalkTests, ButcherTests, and the removal and materials tests), which also run each recipe on the converter worker (ConverterParity).
[TestClass]
public sealed class ConverterWorkerTests
{
    static Request LogRequest(Game game) => game.Flags[ConverterFlag].RequestOf(ConstructionTables.LogClass.Word);

    static Converts Work(Settler worker) => (Converts)worker.Activity;

    [TestMethod]
    public void AConverterOfASetsOwnIsStaffedByAConverterWorkerWhoAsksForTheInputAndWaitsForIt()
    {
        var (game, converter) = ConverterWorld.World();

        var worker = WorkerInside(game);

        Work(worker).Phase.Should().Be(0, because: "no log is on site: he waits");
        converter.WorkerInside.Should().BeTrue();
        LogRequest(game).Asks.Should().Be(ConstructionTables.LogClass, because: "the flag asks for logs");
        ((int)LogRequest(game).Rank)
            .Should()
            .Be(0xff, because: "the first request has the recipe's rank base: the converter holds no log");
        game.Flags[ConverterFlag]
            .RequestOf(RequestWord.First)
            .Asks.Should()
            .BeNull(because: "and for nothing in the other word");
    }

    [TestMethod]
    public void AnInputWithARankSettingStartsFromTheSettingOfTheConvertersOwnPlayer()
    {
        var recipe = ConverterTables.Recipe() with
        {
            Inputs = [new RecipeInput { Good = Good.Log, RankSetting = DistributionSetting.MillGrain }],
        };
        var (game, converter) = ConverterWorld.World(ConverterTables.Tables(recipe));
        WorkerInside(game);
        converter.Player = 1;
        game.SettingsOf(1).TrySet(DistributionSetting.MillGrain, 20).Should().BeTrue();

        ConstructionWorld.Run(game, 60);

        LogRequest(game).Rank.Should().Be((byte)(DistributionSetting.WordOfStep(20) >> 8));
    }

    [TestMethod]
    public void ALogAtTheCastleGoesToTheConverterAndMakesOneStoneThatReachesTheCastle()
    {
        var (game, _) = ConverterWorld.World();
        WorkerInside(game);
        var logs = game.CastleStock.Logs;
        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Count(Good.Stone);
        game.LayGood(CastleFlag, 0, Good.Log);

        ConstructionWorld.Run(game, 12000);

        game.CastleStock.Logs.Should().Be(logs, because: "the log went to the converter, not to the castle's stock");
        game.CastleStock.Planks.Should().Be(planks, because: "the converter makes no plank");
        game.CastleStock.Count(Good.Stone).Should().Be(stones + 1, because: "one log made one stone");
    }

    [TestMethod]
    public void TheWorkerTakesTheLogFromTheFillByteTheGoodCountsInAndRunsTheStretchesOfTheRecipe()
    {
        var (game, converter) = ConverterWorld.World();
        var worker = WorkerInside(game);
        var node = game.Map.Index(worker.X, worker.Y);
        game.LayGood(CastleFlag, 0, Good.Log);

        var tick = 0;
        while (!(worker.Activity is Converts { Phase: 1 }) && tick++ < 12000)
        {
            game.Tick();
        }

        worker.Activity.Should().BeAssignableTo<Converts>(because: "he has started the first stretch");
        converter
            .FillHigh.Should()
            .Be(0, because: "the log was taken out of the high byte, where the log's handover counted it");
        converter.FillLow.Should().Be(0, because: "and nothing came from the low byte");
        worker.Activity.IsDrawn.Should().BeTrue(because: "the first stretch holds the node: he is drawn at his work");
        worker.Frame.Should().Be(ConverterTables.WorkFrame);
        converter.AtWork.Should().BeTrue(because: "the first stretch marks the building as working");
        game.OccupiedMovementSlots.Any(held => held.Index == node).Should().BeTrue(because: "the node is held");

        while (!(worker.Activity is Converts { Phase: 2 }) && tick++ < 12000)
        {
            game.Tick();
        }

        worker.Activity.Should().BeAssignableTo<Converts>(because: "the second stretch follows");
        worker.Activity.IsDrawn.Should().BeFalse(because: "the second stretch lets the node go: he is not drawn");
        game.OccupiedMovementSlots.Any(held => held.Index == node).Should().BeFalse(because: "the node is free");
        converter.AtWork.Should().BeTrue();

        while (worker.Activity is Converts && tick++ < 12000)
        {
            game.Tick();
        }

        var carried = worker.Activity switch
        {
            StepsOutWithGood door => door.Good,
            WaitsOutStep { Then: PutsDownGood onFlag } => onFlag.Good,
            _ => Good.None,
        };
        carried.Should().Be(Good.Stone, because: "he steps out with the recipe's output");
        converter.AtWork.Should().BeFalse(because: "the building is no longer working");
        game.OccupiedMovementSlots.Any(held => held.Index == node).Should().BeFalse(because: "the node is free");
    }

    [TestMethod]
    public void WhereTheConverterHoldsEightLogsTheRequestRanksZeroAndTheNextLogGoesToTheCastle()
    {
        var (game, converter) = ConverterWorld.World();
        WorkerInside(game);
        for (var place = 0; place < 8; place++)
        {
            game.LayGood(1, place, Good.Log);
        }

        ConstructionWorld.Run(game, 80);

        ((converter.FillHigh >> 4) + (converter.FillHigh & 0xf))
            .Should()
            .Be(8, because: "all eight are served to the converter");
        ((int)LogRequest(game).Rank)
            .Should()
            .Be(0, because: "eight logs on the way fill the store: the request ranks 0");
        var logs = game.CastleStock.Logs;
        game.LayGood(ConverterFlag, 5, Good.Log);

        ConstructionWorld.Run(game, 8000);

        game.CastleStock.Logs.Should().Be(logs + 1, because: "the log that no request takes goes to the castle");
    }

    [TestMethod]
    public void TheWorkIsRecordedAsOneEventTypeOfTheEventList()
    {
        var (game, _) = ConverterWorld.World();
        WorkerInside(game);
        game.LayGood(CastleFlag, 0, Good.Log);

        ConstructionWorld.Run(game, 12000);

        EventType.All.Should().Contain(EventType.Converts);
        game.History.Events.All.Any(e => e.Type == EventType.Converts)
            .Should()
            .BeTrue(because: "the worker's turns are recorded");
    }

    [TestMethod]
    public void RecordingTheWorkChangesNoDigest()
    {
        // One game reads the events at every tick, the other reads none until it has ended; the digests agree at every checkpoint.
        var (read, _) = ConverterWorld.World();
        var (unread, _) = ConverterWorld.World();
        WorkerInside(read);
        WorkerInside(unread);
        read.LayGood(CastleFlag, 0, Good.Log);
        unread.LayGood(CastleFlag, 0, Good.Log);
        for (var tick = 0; tick < 6000; tick++)
        {
            read.Tick();
            unread.Tick();
            _ = read.History.Events.All.Count(e => e.Type == EventType.Converts);
            if (tick % 500 == 0)
            {
                read.Digest().Should().Be(unread.Digest(), because: $"the digests after tick {tick}");
            }
        }

        read.History.Events.All.Any(e => e.Type == EventType.Converts)
            .Should()
            .BeTrue(because: "the work was recorded");
    }

    static (Game Game, Building Converter) TwoInputWorld() =>
        ConverterWorld.World(ConverterTables.Tables(ConverterTables.TwoInputRecipe()));

    [TestMethod]
    public void ATwoInputRecipeAsksForBothInputsEachInItsOwnWordAndWaitsForThem()
    {
        var (game, _) = TwoInputWorld();

        var worker = WorkerInside(game);

        Work(worker).Phase.Should().Be(0, because: "neither input is on site: he waits");
        var flag = game.Flags[ConverterFlag];
        flag.RequestOf(ConstructionTables.GrainClass.Word).Asks.Should().Be(ConstructionTables.GrainClass);
        flag.RequestOf(ConstructionTables.LogClass.Word).Asks.Should().Be(ConstructionTables.LogClass);
    }

    [TestMethod]
    public void ATwoInputRecipeTakesOneOfEachInputAndLaysTheOutputOnTheFlag()
    {
        var (game, converter) = TwoInputWorld();
        var worker = WorkerInside(game);
        var stones = game.CastleStock.Count(Good.Stone);
        var logs = game.CastleStock.Logs;
        var grain = game.CastleStock.Count(Good.Grain);
        game.LayGood(CastleFlag, 0, Good.Grain);
        game.LayGood(CastleFlag, 1, Good.Log);

        var tick = 0;
        while (!(worker.Activity is Converts { Phase: 1 }) && tick++ < 12000)
        {
            game.Tick();
        }

        (worker.Activity is Converts { Phase: 1 }).Should().BeTrue(because: "with both on site he starts the work");
        converter.FillLow.Should().Be(0, because: "the grain was taken");
        converter.FillHigh.Should().Be(0, because: "the log was taken");

        ConstructionWorld.Run(game, 12000);

        game.CastleStock.Count(Good.Stone).Should().Be(stones + 1, because: "one of each made one stone");
        game.CastleStock.Logs.Should().Be(logs, because: "the log went to the converter, not to the castle's stock");
        game.CastleStock.Count(Good.Grain)
            .Should()
            .Be(grain, because: "the grain went to the converter, not to the stock");
    }

    [TestMethod]
    public void ABuildingHoldingOnlyOneOfTheTwoInputsKeepsWaitingAndRecordsEachTurn()
    {
        var (game, converter) = TwoInputWorld();
        var worker = WorkerInside(game);
        game.LayGood(CastleFlag, 0, Good.Log);
        var tick = 0;
        while ((converter.FillHigh & 0xf0) == 0 && tick++ < 2000)
        {
            game.Tick();
        }

        (converter.FillHigh & 0xf0).Should().NotBe(0, because: "the log is on site");
        (converter.FillLow & 0xf0).Should().Be(0, because: "the grain is not");
        var flag = game.Flags[ConverterFlag];
        (int, int, bool, Request, Request, string) Snapshot() =>
            (
                converter.FillLow,
                converter.FillHigh,
                converter.AtWork,
                flag.RequestOf(RequestWord.First),
                flag.RequestOf(RequestWord.Second),
                WorkerBytes.Hex(worker, game.Map.Size.Width, new Sawmiller())
            );
        var before = Snapshot();
        var events = game.History.Events.All.Count(e => e.Type == EventType.Converts);

        // A settler turns in its slice, every 16 or 17 passes, and each turn records one event: the events of the window fall at
        // those distances, so none of the turns is left unrecorded and none records twice.
        var recordedAt = new List<int>();
        for (var pass = 0; pass < 200; pass++)
        {
            game.Tick();
            Work(worker).Phase.Should().Be(0, because: "he still waits for the grain");
            var now = game.History.Events.All.Count(e => e.Type == EventType.Converts);
            (now - events).Should().BeLessThanOrEqualTo(1, because: "a pass holds one turn at most");
            if (now > events)
            {
                recordedAt.Add(pass);
            }

            events = now;
        }

        Snapshot().Should().Be(before, because: "no building, flag, or settler value changed");
        recordedAt.Count.Should().BeGreaterThanOrEqualTo(11, because: "the turns of 200 passes are recorded");
        recordedAt
            .Zip(recordedAt.Skip(1), (first, second) => second - first)
            .All(gap => gap is 16 or 17)
            .Should()
            .BeTrue(because: "each waiting turn records its event");
    }

    // Lays a plank on every empty place of the converter's flag and returns how many it laid.
    static int FillFlag(Game game)
    {
        var laid = 0;
        for (var place = 0; place < game.Flags[ConverterFlag].Places.Count; place++)
        {
            if (game.Flags[ConverterFlag].Places[place].IsEmpty)
            {
                game.LayGood(ConverterFlag, place, Good.Plank);
                laid++;
            }
        }

        return laid;
    }

    [TestMethod]
    public void WhereTheFlagIsFullTheOutputWaitsInTheDoorAndIsLaidOnceAPlaceFreesWithoutLosingAGood()
    {
        var (game, _) = ConverterWorld.World();
        var worker = WorkerInside(game);
        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Count(Good.Stone);
        game.LayGood(CastleFlag, 0, Good.Log);
        var laid = 0;
        var tick = 0;
        while (worker.Activity is not StepsOutWithGood && tick++ < 12000)
        {
            laid += FillFlag(game);
            game.Tick();
        }

        worker.Activity.Should().BeAssignableTo<StepsOutWithGood>(because: "the stone is out of the converter");
        worker.Frame.Should().Be(0x52, because: "the flag has no free place: he waits in the door");
        game.Flags[ConverterFlag]
            .Places.All(place => place.Good == Good.Plank)
            .Should()
            .BeTrue(because: "no stone lies on the full flag");

        for (var i = 0; i < 12000 && worker.Activity is StepsOutWithGood; i++)
        {
            game.Tick();
        }

        worker.Activity.Should().NotBeAssignableTo<StepsOutWithGood>(because: "a place freed and he stepped out");
        ConstructionWorld.Run(game, 3000);
        (game.CastleStock.Planks - planks).Should().Be(laid, because: "every good laid on the flag reached the castle");
        game.CastleStock.Count(Good.Stone).Should().Be(stones + 1, because: "and so did the stone");
    }

    [TestMethod]
    public void ABuildingTakenDownWhileTheWorkerWorksSendsHimHomeWithNoFaultAndFreesTheNode()
    {
        var (game, converter) = ConverterWorld.World();
        var worker = WorkerInside(game);
        var node = game.Map.Index(worker.X, worker.Y);
        game.LayGood(CastleFlag, 0, Good.Log);
        for (var tick = 0; tick < 12000 && !(worker.Activity is Converts { Phase: 1 }); tick++)
        {
            game.Tick();
        }

        worker.Activity.Should().BeAssignableTo<Converts>(because: "he works the first stretch");
        ConstructionWorld.Do(game, CommandKind.RemoveBuilding, converter.X, converter.Y);
        ConstructionWorld.Run(game, 6000);

        worker.Activity.Should().NotBeAssignableTo<Converts>(because: "the work ended with the building");
        game.OccupiedMovementSlots.Any(held => held.Index == node).Should().BeFalse(because: "the node is free");
        (converter.IsDemolishing || converter.IsFree).Should().BeTrue(because: "the building is taken down");
    }
}
