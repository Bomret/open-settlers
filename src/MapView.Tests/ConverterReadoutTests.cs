using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The readout of an added converter's worker (ADR 0022, INV-0006): the worker's job and state are no number of the original, so the readout
// shows them by name alone, `converter-worker converts`, and the exporters hold the shared state word and the job's word in the whole.
[TestClass]
public sealed class ConverterReadoutTests
{
    // A game of the made-up converter, run until its worker has taken a log and works a stretch.
    static (Game Game, Settler Worker) Working()
    {
        var (game, _) = ConverterWorld.World();
        var worker = ConverterWorld.WorkerInside(game);
        game.LayGood(ConverterWorld.CastleFlag, 0, Good.Log);
        for (var tick = 0; tick < 12000 && worker.Activity is not Converts { Phase: > 0 }; tick++)
        {
            game.Tick();
        }

        Assert.IsTrue(worker.Activity is Converts { Phase: > 0 }, "the worker took the log and works");

        return (game, worker);
    }

    [TestMethod]
    public void TheReadoutNamesTheWorkerAndItsStateAndShowsNoRawNumberOfEither()
    {
        var (game, worker) = Working();

        var thing = Thing.Of(worker, game.Tables.Catalog);

        Assert.AreEqual("converter-worker converts", thing.Name);
        Assert.IsFalse(thing.Values.Any(value => value.Field is "job" or "state"), "no raw job and no raw state");
    }

    [TestMethod]
    public void TheReadoutNamesTheConverterBuildingAndShowsNoRawTypeOfIt()
    {
        var (game, converter) = ConverterWorld.World();

        var thing = Thing.Of(converter, game.Tables.Catalog);

        Assert.AreEqual(ConverterTables.Played.Name, thing.Name);
        Assert.IsFalse(thing.Values.Any(value => value.Field is "type"), "no raw type code");
    }

    [TestMethod]
    public void TheSharedStateWordHasNoLowByteAndTheNameTableNamesItConverts()
    {
        var word = SettlerEncoder.ConvertsState;

        Assert.IsGreaterThan(0xff, word);
        Assert.AreEqual(0, word & 0xff, "the low byte is clear");
        Assert.IsTrue(NameTable.IsName("converts"), "the name table knows the word's name");
        Assert.AreEqual(SettlerEncoder.ConvertsName, NameTable.StateName(word));
    }

    [TestMethod]
    public void TheEventSnapshotAndTheDigestOfAGameWithAWorkingConverterWorkerHoldTheSharedStateAndTheJobWord()
    {
        var (game, worker) = Working();
        var slot = game.Settlers.ToList().IndexOf(worker);

        var events = game
            .History.EventsOf(game.History.SettlerId(slot))
            .Where(e => e.Type == EventType.Converts)
            .ToList();

        Assert.IsNotEmpty(events, "the worker's work recorded events of the one type converts");
        Assert.AreEqual(SettlerEncoder.ConvertsState, events[^1].State.Get("state"));
        Assert.AreEqual(JobWords.Of(game.Tables.Catalog, worker.Job), events[^1].State.Get("job"));
        Assert.AreNotEqual(0UL, game.Digest());
    }

    [TestMethod]
    public void AFastForwardWaitsForTheConverterWorkerInTheSharedStateByItsName()
    {
        var (game, _) = ConverterWorld.World();
        var step = (FastForwardStep)
            PlayScript.Parse("fast-forward converter-worker state converts max 1500", "play/t.play").Steps.Single();

        var problem = step.Run(game, _ => throw new AssertFailedException("a job step builds no play state"));

        Assert.IsNull(problem);
        Assert.IsTrue(
            game.Settlers.Any(s => s is { Job: ConverterWorker, Activity: Converts }),
            "the worker is in the shared state"
        );
    }

    [TestMethod]
    public void AFastForwardOnStateZeroDoesNotMatchTheConverterWorkerInTheSharedState()
    {
        var (game, _) = Working();
        var step = (FastForwardStep)
            PlayScript.Parse("fast-forward converter-worker state 0 max 3", "play/t.play").Steps.Single();

        var problem = step.Run(game, _ => throw new AssertFailedException("a job step builds no play state"));

        Assert.IsNotNull(problem, "the shared word is no state 0");
    }
}
