using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Settlers;

// The settlers' shared ground: who stands on which node, the step onto a node, and the timer that counts the clock down.
// The movement is built from a map, the building table, the tables, and a clock, with no game.
[TestClass]
public sealed class SettlerMovementTests
{
    static ushort _clock;

    static SettlerMovement Movement(Map map) =>
        new(map, [], MadeProgram.MadeTables(), () => _clock, _ => new Residue());

    static Settler SettlerAt(int x, int y) => new(new Woodcutter(), 0, x, y, 0, new WaitsInCastle());

    [TestMethod]
    public void AMoveFreesTheOldNodeAndTakesTheNewOne()
    {
        var map = new Map(MapSize.Offered[0]);
        var movement = Movement(map);
        var settler = SettlerAt(3, 4);
        movement.Occupy(map.Index(3, 4), 7);

        movement.Move(7, settler, 4, 5, map.Index(4, 5));

        (
            ((int?, int?, int, int))(
                (movement.Occupant(map.Index(3, 4)), movement.Occupant(map.Index(4, 5)), settler.X, settler.Y)
            )
        )
            .Should()
            .Be((null, 7, 4, 5));
    }

    [TestMethod]
    public void TheSettlerOfTheSlot0HoldsHisNodeAsAnyOther()
    {
        var map = new Map(MapSize.Offered[0]);
        var movement = Movement(map);

        movement.Move(0, SettlerAt(3, 4), 4, 5, map.Index(4, 5));

        movement.Occupant(map.Index(4, 5)).Should().Be(0);
    }

    // A replayed world without the settler dummy: the original's node word 0 names nobody.
    [TestMethod]
    public void TheSettlerOfTheSlot0LeavesHisNodeFreeWhereTheReplayedWorldHoldsNoDummy()
    {
        var map = new Map(MapSize.Offered[0]);
        var movement = new SettlerMovement(map, [], MadeProgram.MadeTables(), () => _clock, _ => new Residue())
        {
            SlotZeroIsNobody = true,
        };

        movement.Move(0, SettlerAt(3, 4), 4, 5, map.Index(4, 5));
        movement.Occupy(map.Index(6, 6), 1);

        movement.Occupant(map.Index(4, 5)).Should().BeNull();
        movement.Occupant(map.Index(6, 6)).Should().Be(1);
    }

    [TestMethod]
    public void TheNeighbourInADirectionWrapsAtTheEdge()
    {
        var map = new Map(MapSize.Offered[0]);

        var (x, y, index) = Movement(map).Neighbour(SettlerAt(31, 31), 1);

        (((int, int, int))((x, y, index))).Should().Be((0, 0, 0));
    }

    [TestMethod]
    public void TheTimerRunsOutWhenTheElapsedTimeIsMoreThanTheTimeLeft()
    {
        var map = new Map(MapSize.Offered[0]);
        var settler = SettlerAt(0, 0);
        settler.Timer = 10;
        _clock = 11;

        var ran = Movement(map).TimerRan(settler);

        (((bool, ushort, ushort))((ran, settler.Timer, settler.Stamp))).Should().Be((true, (ushort)0xffff, (ushort)11));
    }

    [TestMethod]
    public void TheTimerHasNotRunOutWhileTimeIsLeft()
    {
        var map = new Map(MapSize.Offered[0]);
        var settler = SettlerAt(0, 0);
        settler.Timer = 10;
        _clock = 4;

        var ran = Movement(map).TimerRan(settler);

        (((bool, ushort))((ran, settler.Timer))).Should().Be((false, (ushort)6));
    }
}
