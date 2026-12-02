using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;
using static OpenSettlers.Adapters.Testing.ConverterWorld;

namespace OpenSettlers.Tests;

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
        var (game, converter) = World();

        var worker = WorkerInside(game);

        Assert.AreEqual(0, Work(worker).Phase, "no log is on site: he waits");
        Assert.IsTrue(converter.WorkerInside);
        Assert.AreEqual(ConstructionTables.LogClass, LogRequest(game).Asks, "the flag asks for logs");
        Assert.AreEqual(
            0xff,
            LogRequest(game).Rank,
            "the first request has the recipe's rank base: the converter holds no log"
        );
        Assert.IsNull(game.Flags[ConverterFlag].RequestOf(RequestWord.First).Asks, "and for nothing in the other word");
    }

    [TestMethod]
    public void ALogAtTheCastleGoesToTheConverterAndMakesOneStoneThatReachesTheCastle()
    {
        var (game, _) = World();
        WorkerInside(game);
        var logs = game.CastleStock.Logs;
        var planks = game.CastleStock.Planks;
        var stones = game.CastleStock.Count(Good.Stone);
        game.LayGood(CastleFlag, 0, Good.Log);

        ConstructionWorld.Run(game, 12000);

        Assert.AreEqual(logs, game.CastleStock.Logs, "the log went to the converter, not to the castle's stock");
        Assert.AreEqual(planks, game.CastleStock.Planks, "the converter makes no plank");
        Assert.AreEqual(stones + 1, game.CastleStock.Count(Good.Stone), "one log made one stone");
    }

    [TestMethod]
    public void TheWorkerTakesTheLogFromTheFillByteTheGoodCountsInAndRunsTheStretchesOfTheRecipe()
    {
        var (game, converter) = World();
        var worker = WorkerInside(game);
        var node = game.Map.Index(worker.X, worker.Y);
        game.LayGood(CastleFlag, 0, Good.Log);

        var tick = 0;
        while (!(worker.Activity is Converts { Phase: 1 }) && tick++ < 12000)
        {
            game.Tick();
        }

        Assert.IsInstanceOfType<Converts>(worker.Activity, "he has started the first stretch");
        Assert.AreEqual(
            0,
            converter.FillHigh,
            "the log was taken out of the high byte, where the log's handover counted it"
        );
        Assert.AreEqual(0, converter.FillLow, "and nothing came from the low byte");
        Assert.IsTrue(worker.Activity.IsDrawn, "the first stretch holds the node: he is drawn at his work");
        Assert.AreEqual(ConverterTables.WorkFrame, worker.Frame);
        Assert.IsTrue(converter.AtWork, "the first stretch marks the building as working");
        Assert.IsTrue(game.OccupiedMovementSlots.Any(held => held.Index == node), "the node is held");

        while (!(worker.Activity is Converts { Phase: 2 }) && tick++ < 12000)
        {
            game.Tick();
        }

        Assert.IsInstanceOfType<Converts>(worker.Activity, "the second stretch follows");
        Assert.IsFalse(worker.Activity.IsDrawn, "the second stretch lets the node go: he is not drawn");
        Assert.IsFalse(game.OccupiedMovementSlots.Any(held => held.Index == node), "the node is free");
        Assert.IsTrue(converter.AtWork);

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
        Assert.AreEqual(Good.Stone, carried, "he steps out with the recipe's output");
        Assert.IsFalse(converter.AtWork, "the building is no longer working");
        Assert.IsFalse(game.OccupiedMovementSlots.Any(held => held.Index == node), "the node is free");
    }

    [TestMethod]
    public void WhereTheConverterHoldsEightLogsTheRequestRanksZeroAndTheNextLogGoesToTheCastle()
    {
        var (game, converter) = World();
        WorkerInside(game);
        for (var place = 0; place < 8; place++)
        {
            game.LayGood(1, place, Good.Log);
        }

        ConstructionWorld.Run(game, 80);

        Assert.AreEqual(
            8,
            (converter.FillHigh >> 4) + (converter.FillHigh & 0xf),
            "all eight are served to the converter"
        );
        Assert.AreEqual(0, LogRequest(game).Rank, "eight logs on the way fill the store: the request ranks 0");
        var logs = game.CastleStock.Logs;
        game.LayGood(ConverterFlag, 5, Good.Log);

        ConstructionWorld.Run(game, 8000);

        Assert.AreEqual(logs + 1, game.CastleStock.Logs, "the log that no request takes goes to the castle");
    }

    [TestMethod]
    public void TheWorkIsRecordedAsOneEventTypeOfTheEventList()
    {
        var (game, _) = World();
        WorkerInside(game);
        game.LayGood(CastleFlag, 0, Good.Log);

        ConstructionWorld.Run(game, 12000);

        Assert.Contains(EventType.Converts, EventType.All);
        Assert.IsTrue(
            game.History.Events.All.Any(e => e.Type == EventType.Converts),
            "the worker's turns are recorded"
        );
    }

    [TestMethod]
    public void RecordingTheWorkChangesNoDigest()
    {
        // One game reads the events at every tick, the other reads none until it has ended; the digests agree at every checkpoint.
        var (read, _) = World();
        var (unread, _) = World();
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
                Assert.AreEqual(unread.Digest(), read.Digest(), $"the digests after tick {tick}");
            }
        }

        Assert.IsTrue(read.History.Events.All.Any(e => e.Type == EventType.Converts), "the work was recorded");
    }

    static (Game Game, Building Converter) TwoInputWorld() =>
        World(ConverterTables.Tables(ConverterTables.TwoInputRecipe()));

    [TestMethod]
    public void ATwoInputRecipeAsksForBothInputsEachInItsOwnWordAndWaitsForThem()
    {
        var (game, _) = TwoInputWorld();

        var worker = WorkerInside(game);

        Assert.AreEqual(0, Work(worker).Phase, "neither input is on site: he waits");
        var flag = game.Flags[ConverterFlag];
        Assert.AreEqual(ConstructionTables.GrainClass, flag.RequestOf(ConstructionTables.GrainClass.Word).Asks);
        Assert.AreEqual(ConstructionTables.LogClass, flag.RequestOf(ConstructionTables.LogClass.Word).Asks);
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

        Assert.IsTrue(worker.Activity is Converts { Phase: 1 }, "with both on site he starts the work");
        Assert.AreEqual(0, converter.FillLow, "the grain was taken");
        Assert.AreEqual(0, converter.FillHigh, "the log was taken");

        ConstructionWorld.Run(game, 12000);

        Assert.AreEqual(stones + 1, game.CastleStock.Count(Good.Stone), "one of each made one stone");
        Assert.AreEqual(logs, game.CastleStock.Logs, "the log went to the converter, not to the castle's stock");
        Assert.AreEqual(grain, game.CastleStock.Count(Good.Grain), "the grain went to the converter, not to the stock");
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

        Assert.AreNotEqual(0, converter.FillHigh & 0xf0, "the log is on site");
        Assert.AreEqual(0, converter.FillLow & 0xf0, "the grain is not");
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
            Assert.AreEqual(0, Work(worker).Phase, "he still waits for the grain");
            var now = game.History.Events.All.Count(e => e.Type == EventType.Converts);
            Assert.IsLessThanOrEqualTo(1, now - events, "a pass holds one turn at most");
            if (now > events)
            {
                recordedAt.Add(pass);
            }

            events = now;
        }

        Assert.AreEqual(before, Snapshot(), "no building, flag, or settler value changed");
        Assert.IsGreaterThanOrEqualTo(11, recordedAt.Count, "the turns of 200 passes are recorded");
        Assert.IsTrue(
            recordedAt.Zip(recordedAt.Skip(1), (first, second) => second - first).All(gap => gap is 16 or 17),
            "each waiting turn records its event"
        );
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
        var (game, _) = World();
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

        Assert.IsInstanceOfType<StepsOutWithGood>(worker.Activity, "the stone is out of the converter");
        Assert.AreEqual(0x52, worker.Frame, "the flag has no free place: he waits in the door");
        Assert.IsTrue(
            game.Flags[ConverterFlag].Places.All(place => place.Good == Good.Plank),
            "no stone lies on the full flag"
        );

        for (var i = 0; i < 12000 && worker.Activity is StepsOutWithGood; i++)
        {
            game.Tick();
        }

        Assert.IsNotInstanceOfType<StepsOutWithGood>(worker.Activity, "a place freed and he stepped out");
        ConstructionWorld.Run(game, 3000);
        Assert.AreEqual(laid, game.CastleStock.Planks - planks, "every good laid on the flag reached the castle");
        Assert.AreEqual(stones + 1, game.CastleStock.Count(Good.Stone), "and so did the stone");
    }

    [TestMethod]
    public void ABuildingTakenDownWhileTheWorkerWorksSendsHimHomeWithNoFaultAndFreesTheNode()
    {
        var (game, converter) = World();
        var worker = WorkerInside(game);
        var node = game.Map.Index(worker.X, worker.Y);
        game.LayGood(CastleFlag, 0, Good.Log);
        for (var tick = 0; tick < 12000 && !(worker.Activity is Converts { Phase: 1 }); tick++)
        {
            game.Tick();
        }

        Assert.IsInstanceOfType<Converts>(worker.Activity, "he works the first stretch");
        ConstructionWorld.Do(game, CommandKind.RemoveBuilding, converter.X, converter.Y);
        ConstructionWorld.Run(game, 6000);

        Assert.IsNotInstanceOfType<Converts>(worker.Activity, "the work ended with the building");
        Assert.IsFalse(game.OccupiedMovementSlots.Any(held => held.Index == node), "the node is free");
        Assert.IsTrue(converter.IsDemolishing || converter.IsFree, "the building is taken down");
    }
}
