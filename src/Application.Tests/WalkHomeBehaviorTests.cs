using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The walk home of a settler whose work was taken away, built from hand-made tables and a fixed random sequence.
[TestClass]
public sealed class WalkHomeBehaviorTests
{
    static WalkHomeBehavior Behaviour(BehaviourBench bench, System.Func<int, int, int>? route = null) =>
        new(
            bench.Movement,
            bench.Storages,
            bench.Flags,
            bench.Roads,
            bench.History,
            bench.Draws,
            route ?? ((_, _) => -1)
        );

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
        bench.Flags.Add(9, 9);
        var behaviour = Behaviour(bench);

        ((behaviour.StorageFlag(0, 0), behaviour.StorageFlag(0, 1))).Should().Be((0, -1));
    }

    // A road leads from the flag to player 0's castle flag, yet a player with no castle has no storage: its walk home finds none, and
    // player 0's castle is no fallback (stand-in, docs/rules/settlers.md, "Walking home").
    [TestMethod]
    public void APlayerWithNoCastleFindsNoStorageEvenWhereARoadLeadsToPlayerZerosCastle()
    {
        var bench = new BehaviourBench();
        bench.Flags.Add(4, 4);
        bench.Flags.Add(9, 9);
        var behaviour = Behaviour(bench, (_, _) => 1);

        ((behaviour.StorageFlag(0, 1), behaviour.StorageFlag(1, 1))).Should().Be((0, -1));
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
        var settler = Walker(6, 6, new Door { TimeLeft = 0, EnteringStorage = true });
        var slot = bench.Place(settler);
        var node = bench.Map.Index(6, 6);

        Behaviour(bench).EnterStorage(slot, node, settler);

        ((bench.Movement.Occupant(node), settler.Activity.GetType())).Should().Be((0, typeof(WaitsInCastle)));
    }
}
