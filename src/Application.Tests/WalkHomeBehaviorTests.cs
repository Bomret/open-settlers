using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The walk home of a settler whose work was taken away, built from hand-made tables and a fixed random sequence.
[TestClass]
public sealed class WalkHomeBehaviorTests
{
    static WalkHomeBehavior Behaviour(BehaviourBench bench) =>
        new(bench.Movement, bench.Storages, bench.Flags, bench.Roads, bench.History, bench.Draws);

    static Settler Walker(int x, int y, Activity activity) => new(new Woodcutter(), 0, x, y, 0, activity);

    [TestMethod]
    public void ASettlerClaimsItsNodeWhenNoOtherSettlerStandsThere()
    {
        var bench = new BehaviourBench();
        var settler = Walker(6, 6, new ClaimsHomeNode());
        var slot = bench.Settlers.Add(settler);
        var behaviour = Behaviour(bench);

        behaviour.Claim(slot, settler);

        ((bench.Movement.Occupant(bench.Map.Index(6, 6)), behaviour.IsWalking(slot), settler.Activity.GetType()))
            .Should()
            .Be((slot, true, typeof(SearchesHome)));
    }

    [TestMethod]
    public void ASettlerWaitsWhereAnotherSettlerStandsOnItsNode()
    {
        var bench = new BehaviourBench();
        bench.Place(Walker(6, 6, new RawState { StateCode = 0 }));
        var settler = Walker(6, 6, new ClaimsHomeNode());
        var slot = bench.Settlers.Add(settler);
        var behaviour = Behaviour(bench);

        behaviour.Claim(slot, settler);

        ((behaviour.IsWalking(slot), settler.Activity.GetType())).Should().Be((false, typeof(ClaimsHomeNode)));
    }

    [TestMethod]
    public void WithNoFlagNearASearchDrawsARandomNodeOfItsOwnPlayerAndWalksToIt()
    {
        // The draw 0x0a0b is the offsets 3 and 2 (its low byte and its high byte, masked with 15, less 8).
        var bench = new BehaviourBench(0x0a0b);
        bench.RaiseAndOwn();
        var settler = Walker(10, 10, new SearchesHome());
        var slot = bench.Place(settler);
        bench.Clock = 8;

        Behaviour(bench).Search(slot, settler);

        ((settler.Activity with { Residue = default }, bench.Draws.Taken))
            .Should()
            .Be(
                (
                    new WalksFree
                    {
                        Trip = new Trip { Remaining = new Vector(3, 2), Purpose = new Home() },
                    },
                    1
                )
            );
    }

    [TestMethod]
    public void NoStorageIsReachedFromAFlagNoRoadLeadsTo()
    {
        var bench = new BehaviourBench();
        bench.Buildings.Add(new Building(BuildingType.Castle, 3, 3, 0));
        bench.Flags.Add(4, 4);
        bench.Flags[0].IsStorage = true;
        bench.Flags.Add(9, 9);
        var behaviour = Behaviour(bench);

        ((behaviour.StorageFlag(0), behaviour.StorageFlag(1))).Should().Be((0, -1));
    }

    // A player with no storage has no flag a pick can reach: its walk home finds none and the settler keeps searching for a flag (the recording
    // home-no-storage-left shows the program's settler do the same, docs/rules/settlers.md, "Walking home").
    [TestMethod]
    public void AFlagNoStorageIsReachedFromFindsNoStorage()
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(9, 9);
        bench.Join(0, 0, 1, 3);
        bench.Flags[0].IsStorage = false;

        Behaviour(bench).StorageFlag(1).Should().Be(-1);
    }

    // Two storages: the walk home picks the nearer by roads, the first the search takes off its queue where two are as near, and the next
    // one where the nearer is gone (its item is freed).
    [TestMethod]
    public void TheWalkHomePicksTheNearestStorageFlagAndTheNextWhereItIsGone()
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(6, 4);
        bench.Flags.Add(8, 4);
        bench.Flags.Add(10, 4);
        bench.Join(0, 0, 1, 3);
        bench.Join(1, 0, 2, 3);
        bench.Join(2, 0, 3, 3);
        bench.Flags[0].IsStorage = true;
        bench.Flags[3].IsStorage = true;
        bench.Storages.Allocate(0).Anchor(1, 3);
        bench.Flags[3].IsStorage = true;
        var behaviour = Behaviour(bench);

        ((behaviour.StorageFlag(1), behaviour.StorageFlag(2), behaviour.StorageFlag(3), behaviour.StorageFlag(0)))
            .Should()
            .Be((0, 3, 3, 0));
        bench.Storages.Free(1);
        behaviour.StorageFlag(2).Should().Be(0, because: "the storage of the flag 3 is gone");
    }

    // The settlers switch of a storage takes its flag out of the pick (bit 7 of +0x42, 0x45d09b): the same walk picks the nearer storage while it accepts
    // and the next one while it refuses.
    [TestMethod]
    [DataRow(true, 3)]
    [DataRow(false, 0)]
    public void TheWalkHomePicksANearerStorageOnlyWhileItsSettlersSwitchAccepts(bool accepts, int picked)
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(6, 4);
        bench.Flags.Add(8, 4);
        bench.Flags.Add(10, 4);
        bench.Join(0, 0, 1, 3);
        bench.Join(1, 0, 2, 3);
        bench.Join(2, 0, 3, 3);
        bench.Flags[0].IsStorage = true;
        bench.Storages.Allocate(0).Anchor(1, 3);
        bench.Flags[3].IsStorage = true;
        bench.Flags[3].AcceptsSettlers = accepts;

        Behaviour(bench).StorageFlag(2).Should().Be(picked);
    }

    [TestMethod]
    public void ASettlerThatArrivesOffAFlagSearchesAgain()
    {
        var bench = new BehaviourBench();
        var settler = Walker(
            6,
            6,
            new WalksFree
            {
                Trip = new Trip { Remaining = new Vector(0, 0), Purpose = new Home() },
            }
        );
        var slot = bench.Place(settler);

        Behaviour(bench).ArriveHome(slot, settler);

        settler.Activity.GetType().Should().Be(typeof(SearchesHome));
    }

    [TestMethod]
    public void ASettlerThatEntersTheStorageFreesItsNodeAndWaitsThere()
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(8, 8);
        var second = bench.Storages.Allocate(0);
        var node = bench.Map.Index(6, 6);
        bench.Map.At(node).LinkTo(bench.Buildings.Add(new Building(BuildingType.Storehouse, 6, 6, 1)));
        second.Anchor(bench.Map.At(node).LinkedSlot, bench.Flags.Add(10, 10));
        var settler = Walker(6, 6, new Door { TimeLeft = 0, EnteringStorage = true });
        var slot = bench.Place(settler);

        Behaviour(bench).EnterStorage(slot, node, settler);

        ((bench.Movement.Occupant(node), settler.Activity))
            .Should()
            .Be(
                (0, new WaitsInCastle { Storage = second.Slot }),
                because: "it waits in the item of the storage it entered, not the player's first"
            );
    }

    [TestMethod]
    public void ASettlerWithoutAJobThatEntersAStorageIsCountedInItsItem()
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(8, 8);
        var item = bench.Storages.Allocate(0);
        var flag = bench.Flags.Add(10, 10);
        item.Anchor(0, flag);
        var node = bench.Map.Index(6, 6);
        bench.Map.At(node).LinkTo(bench.Buildings.Add(new Building(BuildingType.Castle, 6, 6, flag)));
        var settler = new Settler(new Jobless(), 0, 6, 6, 0, new Door { TimeLeft = 0, EnteringStorage = true });
        var slot = bench.Place(settler);

        Behaviour(bench).EnterStorage(slot, node, settler);

        ((item.JoblessCount, ((WaitsInCastle)settler.Activity).Storage)).Should().Be((1, item.Slot));
    }
}
