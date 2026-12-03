using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The pass of two walking settlers that meet head-on (RoadStep.Step, 0x43a6c1), reached through commands alone,
// on made-up tables as LayoutSettlersTests has them: every step takes 100 clock units, the flag's object class is 3, and
// the free walk's direction rows hold each heading class's own first direction first. Roads run east from the castle's
// flag at 16,6 to 18,6 and on to 20,6. Taking down the second road sends its carrier home: it walks west along the first
// road. Building the road again at once sends a new carrier east from the castle along the first road. The two meet
// between 18,6 and 19,6: the carrier going west waits on 19,6, and the one going east steps past it.
[TestClass]
public sealed class HeadOnPassTests
{
    const int East = 0;
    const int West = 3;

    // The direction each heading class (0x437072) takes first, as in WoodcuttingTests: a step that cuts the vector.
    static readonly byte[] FirstDirections = [20, 20, 20, 20, 16, 12, 12, 8, 8, 4, 4, 24];

    static readonly RuleTables Tables = MadeTables();

    static RuleTables MadeTables()
    {
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[MapObject.Flag.Code] = 3;
        var rows = new byte[RuleTables.WalkRowCount * RuleTables.WalkRowSize];
        for (var row = 0; row < RuleTables.WalkRowCount; row++)
        {
            var first = row < 12 ? (byte)4 : FirstDirections[row - 12];
            new[] { first }
                .Concat(new byte[] { 4, 8, 12, 16, 20, 24 }.Where(code => code != first))
                .ToArray()
                .CopyTo(rows, row * RuleTables.WalkRowSize);
        }

        return new RuleTables(
            classes,
            MadeProgram.MadeStartStock(),
            [.. Enumerable.Repeat((ushort)100, RuleTables.StepTimeCount)],
            [.. Enumerable.Repeat((ushort)16, RuleTables.ScanWindowCount)],
            walkRows: rows,
            catalog: TestCatalog.WithDoors(),
            noBuildingDoor: 8
        );
    }

    sealed record Meeting
    {
        public required Game Game { get; init; }

        public required ThingEvent Pass { get; init; }

        public required ThingEvent Wait { get; init; }

        public required int Stepper { get; init; }

        public required int Passer { get; init; }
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

    // The roads run from the castle's flag in `direction` (east unless named): two steps to the second flag, two more
    // to the third. The settler coming home heads the opposite way.
    static Meeting Meet(int direction = East)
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
        var game = GameFactory.Create(Tables, map);
        var (dx, dy) = RoadBuilding.Steps[direction];
        Do(game, CommandKind.PlaceCastle, 15, 5);
        Do(game, CommandKind.PlaceFlag, 16 + 2 * dx, 6 + 2 * dy);
        Do(game, CommandKind.PlaceFlag, 16 + 4 * dx, 6 + 4 * dy);
        Do(game, CommandKind.BuildRoad, 16, 6, [direction, direction]);
        Do(game, CommandKind.BuildRoad, 16 + 2 * dx, 6 + 2 * dy, [direction, direction]);
        for (var i = 0; i < 400; i++)
        {
            game.Tick();
        }

        Do(game, CommandKind.RemoveRoad, 16 + 3 * dx, 6 + 3 * dy);
        Do(game, CommandKind.BuildRoad, 16 + 2 * dx, 6 + 2 * dy, [direction, direction]);

        ThingEvent? pass = null;
        for (var i = 0; i < 3000 && pass is null; i++)
        {
            game.Tick();
            pass = game.History.Events.All.FirstOrDefault(e => e.Type == EventType.Stepped && e.Other is not null);
        }

        pass.Should().NotBeNull(because: "the two carriers met head-on and passed within 3000 ticks");
        var passer = pass.Thing.Slot;
        var stepper = game.History.Events.All.First(e => e.Thing.ToString() == pass.Other).Thing.Slot;
        var wait = game
            .History.EventsOf(pass.Thing)
            .Last(e => e.Type == EventType.Stepped && e.Tick < pass.Tick && e.State.Get("heading") < 0);

        return new Meeting
        {
            Game = game,
            Pass = pass,
            Wait = wait,
            Stepper = stepper,
            Passer = passer,
        };
    }

    static int Height(Game game, int x, int y) => game.Map.At(x, y).Height;

    static (int X, int Y) Node(ThingState state) => (state.Get("x")!.Value, state.Get("y")!.Value);

    [TestMethod]
    public void TheTwoSettlersTakeEachOthersNodesWithTheStepsHeadingsShapeAndTime()
    {
        var meeting = Meet();
        var state = meeting.Pass.State;
        var rise = Height(meeting.Game, 19, 6) - Height(meeting.Game, 18, 6);
        var back = 4 + 9 * ((East + 3) % 6) - rise;

        Node(state).Should().Be((18, 6), because: "the passer is on the stepper's node");
        state.Get("heading").Should().Be(East);
        state.Get("frame").Should().Be(back);
        state.Get("timer").Should().Be((int)Tables.StepTime(back));

        // The stepper's turn ends with its `walked` event, after the pass.
        var stepper = meeting
            .Game.History.EventsOf(meeting.Game.History.SettlerId(meeting.Stepper))
            .Last(e => e.Tick == meeting.Pass.Tick);
        Node(stepper.State).Should().Be((19, 6), because: "the stepper is on the passer's node");
        stepper.State.Get("heading").Should().Be((East + 3) % 6);
    }

    [TestMethod]
    public void ThePasserGetsOneSteppedEventWithItsOwnCauseNamingTheStepper()
    {
        var meeting = Meet();
        var stepper = meeting.Game.History.SettlerId(meeting.Stepper);

        var passes = meeting
            .Game.History.Events.All.Where(e => e.Type == EventType.Stepped && e.Other is not null)
            .ToList();

        passes.Count.Should().Be(1);
        passes[0].Thing.Should().Be(meeting.Game.History.SettlerId(meeting.Passer));
        passes[0].Other.Should().Be(stepper.ToString());
        passes[0].Cause.Should().Be(meeting.Wait.Cause, because: "the passer's cause, as on its own wait");
        passes[0]
            .Cause.Should()
            .NotBe(
                meeting.Game.History.EventsOf(stepper).Last(e => e.Tick < meeting.Pass.Tick).Cause,
                because: "not the stepper's cause"
            );
    }

    // The stepper is the rebuilt road's new carrier and 19,6 the middle of that road: its next turn takes up its post
    // there (the wait). The passer walks on west towards the castle.
    [TestMethod]
    public void AfterThePassBothSettlersWalkOnWithNeitherBlocked()
    {
        var meeting = Meet();
        var game = meeting.Game;
        var stepper = game.History.SettlerId(meeting.Stepper);
        var passer = game.Settlers[meeting.Passer];
        bool Posted() =>
            game.History.EventsOf(stepper).Any(e => e.Tick > meeting.Pass.Tick && e.Type == EventType.Wait);

        for (var i = 0; i < 2000 && (!Posted() || (passer.X, passer.Y) == (18, 6)); i++)
        {
            game.Tick();
        }

        Posted().Should().BeTrue(because: "the stepper took up its post on the passer's old node");
        (((int, int))((passer.X, passer.Y)))
            .Should()
            .NotBe((18, 6), because: "the passer walked on from the stepper's old node");
        var blocked = game
            .History.Events.All.Where(e =>
                e.Tick > meeting.Pass.Tick && e.Type == EventType.Stepped && e.State.Get("heading") < 0
            )
            .Where(e => e.Thing.Slot == meeting.Stepper || e.Thing.Slot == meeting.Passer);
        blocked.Any().Should().BeFalse(because: "neither settler was blocked after the pass");
    }

    [TestMethod]
    public void TheSettlerHeadingWestWaitsInsteadOfPassing()
    {
        var meeting = Meet();
        var state = meeting.Wait.State;

        meeting.Wait.Thing.Should().Be(meeting.Pass.Thing);
        meeting.Wait.Other.Should().BeNull();
        Node(state).Should().Be((19, 6));
        state.Get("timer").Should().Be(0x7f);
        state.Get("frame").Should().Be(0x51 + West);
        state.Get("heading").Should().Be(West - 6);
    }

    // The same meeting on a road running south-east (the one coming home heads north-west) or south (it heads north).
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void TheSettlerHeadingNorthWestOrNorthWaitsInsteadOfPassing(int direction)
    {
        var meeting = Meet(direction);
        var (dx, dy) = RoadBuilding.Steps[direction];
        var home = (direction + 3) % 6;
        var state = meeting.Wait.State;

        Node(state).Should().Be((16 + 3 * dx, 6 + 3 * dy), because: "the settler heading home waits mid-road");
        state.Get("heading").Should().Be(home - 6);
        meeting.Pass.State.Get("heading").Should().Be(direction, because: "the waiting settler passes the other way");
        Node(meeting.Pass.State).Should().Be((16 + 2 * dx, 6 + 2 * dy));
    }
}
