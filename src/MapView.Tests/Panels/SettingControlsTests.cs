using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.Panels;

// The stand-in controls of the distribution settings and the play script's way to send the command (docs/controls.md).
[TestClass]
public sealed class SettingControlsTests
{
    static Game NewGame(ushort plankWord = 0xffdc) =>
        GameFactory.Create(
            MadeProgram.MadeTables(
                distributionDefaults: new System.Collections.Generic.Dictionary<DistributionSetting, ushort>
                {
                    [DistributionSetting.ConstructionPlanks] = plankWord,
                }
            ),
            new Map(MapSize.Offered[0])
        );

    static PlayScript Parse(string text) => PlayScript.Parse(text, "play/t.play");

    [TestMethod]
    public void APressMovesTheStepByOneAndStopsAtTheEnds()
    {
        var game = NewGame();

        new SettingPresses()
            .Press(game, DistributionSetting.ConstructionPlanks, -1)
            .Value.Should()
            .Be(49, because: "down from 50");
        new SettingPresses()
            .Press(game, DistributionSetting.ConstructionPlanks, 1)
            .Value.Should()
            .Be(50, because: "up from 50 stays at 50");
        new SettingPresses()
            .Press(NewGame(0), DistributionSetting.ConstructionPlanks, -1)
            .Value.Should()
            .Be(0, because: "down from 0 stays at 0");
    }

    [TestMethod]
    public void ThePressSendsTheSetSettingCommandAndTheGameAppliesIt()
    {
        var game = NewGame();

        game.Enqueue(new SettingPresses().Press(game, DistributionSetting.ConstructionPlanks, -10));
        game.Tick();

        game.Settings.Step(DistributionSetting.ConstructionPlanks).Should().Be(40);
    }

    [TestMethod]
    public void TwoRaisesOfOneTickBothCount()
    {
        var game = NewGame(13100);
        var presses = new SettingPresses();

        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Tick();

        game.Settings.Step(DistributionSetting.ConstructionPlanks).Should().Be(12, because: "10 and two presses up");
    }

    [TestMethod]
    public void TenPressesAndAnotherOrderAllApplyInTheNextTickInTheOrderGiven()
    {
        var game = NewGame(13100);
        var presses = new SettingPresses();
        Command[] orders =
        [
            .. Enumerable.Range(0, 5).Select(_ => presses.Press(game, DistributionSetting.ConstructionPlanks, 1)),
            .. Enumerable.Range(0, 5).Select(_ => presses.Press(game, DistributionSetting.ConstructionPlanks, -1)),
            presses.Press(game, MilitarySetting.Attackers, 1),
        ];

        foreach (var order in orders)
        {
            game.Enqueue(order);
        }

        game.Tick();

        game.AppliedCommands.Should().Equal(orders);
        orders.Select(order => order.Value).Should().Equal(11, 12, 13, 14, 15, 14, 13, 12, 11, 10, 1);
        game.Settings.Step(DistributionSetting.ConstructionPlanks).Should().Be(10);
    }

    [TestMethod]
    public void ARaiseThenALowerOfOneTickEndsWhereTheLastPressLeftTheStep()
    {
        var game = NewGame(13100);
        var presses = new SettingPresses();

        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, -1));
        game.Tick();
        game.Settings.Step(DistributionSetting.ConstructionPlanks).Should().Be(10, because: "up, then down");

        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, -1));
        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Tick();
        game.Settings.Step(DistributionSetting.ConstructionPlanks).Should().Be(10, because: "down, then up");
    }

    [TestMethod]
    public void APressAfterTheTickRanMovesFromTheAppliedStep()
    {
        var game = NewGame(13100);
        var presses = new SettingPresses();
        game.Enqueue(presses.Set(game, DistributionSetting.ConstructionPlanks, 30));
        game.Tick();

        presses.Press(game, DistributionSetting.ConstructionPlanks, 1).Value.Should().Be(31);
    }

    [TestMethod]
    public void APressInANewGameMovesFromThatGamesStepAtItsOwnTick()
    {
        var first = NewGame(13100);
        var presses = new SettingPresses();
        for (var i = 0; i < 5; i++)
        {
            first.Tick();
        }

        first.Enqueue(presses.Set(first, DistributionSetting.ConstructionPlanks, 30));

        var second = NewGame(13100);
        var press = presses.Press(second, DistributionSetting.ConstructionPlanks, 1);

        press.Value.Should().Be(11, because: "from the new game's step 10");
        press.Tick.Should().Be(second.TickCount, because: "queued for the new game's present tick");
    }

    [TestMethod]
    public void TheReadoutNamesTheSettingAndShowsItsWordAndStep()
    {
        var game = NewGame(13100);

        SettingControls
            .Readout(game.Settings, DistributionSetting.ConstructionPlanks)
            .Should()
            .Be("construction-planks: 13100 (step 10)");
    }

    [TestMethod]
    public void ASetSettingStepNamesTheSettingAndTheStep()
    {
        var script = Parse("set-setting construction-planks 12");

        script.Problems.Should().BeEmpty();
        var step = (SetSettingStep)script.Steps[0];
        (((string, int))((step.Name, step.Step))).Should().Be(("construction-planks", 12));
    }

    [TestMethod]
    public void ASetSwitchStepNamesTheNodeTheSwitchAndTheSetting()
    {
        var script = Parse(
            "set-switch 25 1 goods refuse\nset-switch 3 4 settlers empty-out\nset-switch 0 0 goods accept"
        );

        script.Problems.Should().BeEmpty();
        script
            .Steps.Should()
            .Equal(
                new SetSwitchStep
                {
                    Line = 1,
                    Column = 25,
                    Row = 1,
                    Switch = StorageSwitch.Goods,
                    Mode = SwitchMode.Refuse,
                },
                new SetSwitchStep
                {
                    Line = 2,
                    Column = 3,
                    Row = 4,
                    Switch = StorageSwitch.Settlers,
                    Mode = SwitchMode.EmptyOut,
                },
                new SetSwitchStep
                {
                    Line = 3,
                    Column = 0,
                    Row = 0,
                    Switch = StorageSwitch.Goods,
                    Mode = SwitchMode.Accept,
                }
            );
    }

    [TestMethod]
    [DataRow("set-switch 1 2 goods")]
    [DataRow("set-switch 1 2 goods refuse extra")]
    [DataRow("set-switch a 2 goods refuse")]
    [DataRow("set-switch -1 2 goods refuse")]
    [DataRow("set-switch 1 2 knights refuse")]
    [DataRow("set-switch 1 2 goods bar")]
    public void ASetSwitchStepWithABadArgumentIsAProblem(string line)
    {
        Parse(line).Problems.Should().HaveCount(1);
    }

    [TestMethod]
    public void TheSwitchCommandNamesTheNodeTheSwitchAndTheSettingForPlayerZero()
    {
        var command = SettingControls.To(NewGame(13100), 25, 1, StorageSwitch.Settlers, SwitchMode.Refuse);

        (command.Kind, command.Player, command.X, command.Y, command.Switch, command.Mode)
            .Should()
            .Be((CommandKind.SetSwitch, 0, 25, 1, StorageSwitch.Settlers, SwitchMode.Refuse));
    }

    [TestMethod]
    public void APressSettingStepNamesTheSettingAndTheDirection()
    {
        var script = Parse("press-setting hatchet-weight -\npress-setting coal-mine-food +");

        script.Problems.Should().BeEmpty();
        script
            .Steps[0]
            .Should()
            .Be(
                new PressSettingStep
                {
                    Line = 1,
                    Name = "hatchet-weight",
                    Delta = -1,
                }
            );
        script
            .Steps[1]
            .Should()
            .Be(
                new PressSettingStep
                {
                    Line = 2,
                    Name = "coal-mine-food",
                    Delta = 1,
                }
            );
    }

    [TestMethod]
    [DataRow("press-setting construction-planks")]
    [DataRow("press-setting no-such +")]
    [DataRow("press-setting construction-planks up")]
    public void APressSettingStepWithABadArgumentIsAProblem(string line)
    {
        Parse(line).Problems.Should().HaveCount(1);
    }

    [TestMethod]
    [DataRow("set-setting construction-planks")]
    [DataRow("set-setting no-such 3")]
    [DataRow("set-setting construction-planks 51")]
    [DataRow("set-setting construction-planks -1")]
    [DataRow("set-setting construction-planks many")]
    public void ASetSettingStepWithABadArgumentIsAProblem(string line)
    {
        Parse(line).Problems.Should().HaveCount(1);
    }

    [TestMethod]
    public void TheSettingFieldsAreGameFieldsThatExpectAndTheDumpReadFromTheGame()
    {
        var game = NewGame(13100);
        var state = new PlayState
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1,
            Seed = "s",
            Size = 0,
            Ticks = 0,
            Logs = 0,
            Planks = 0,
            Stones = 0,
            Food = new int[6],
            Knights = 0,
            Swords = 0,
            Shields = 0,
            Game = game,
        };
        var expect = new ExpectStep
        {
            Line = 1,
            Field = "setting:construction-planks",
            Op = "=",
            Value = "13100",
        };

        state.Check(expect).Should().BeNull();
        PlayFields.IsGame("setting:construction-planks").Should().BeTrue();
        PlayFields.IsGame("setting:no-such").Should().BeFalse();
        state.Dump().Should().Contain("setting:construction-planks=13100\n");
    }

    [TestMethod]
    public void AStockFieldIsAGameFieldThatExpectReadsAsTheCastlesCountOfTheNamedGood()
    {
        var game = NewGame(13100);
        game.CastleStock.Add(Good.Iron);
        var state = new PlayState
        {
            CameraX = 0,
            CameraY = 0,
            Zoom = 1,
            Seed = "s",
            Size = 0,
            Ticks = 0,
            Logs = 0,
            Planks = 0,
            Stones = 0,
            Food = new int[6],
            Knights = 0,
            Swords = 0,
            Shields = 0,
            Game = game,
        };
        var count = game.CastleStock.Count(Good.Iron);
        ExpectStep Expect(string field, string value) =>
            new()
            {
                Line = 1,
                Field = field,
                Op = "=",
                Value = value,
            };

        PlayFields.IsGame("stock:iron").Should().BeTrue();
        PlayFields.IsGame("stock:").Should().BeFalse();
        state.Check(Expect("stock:iron", count.ToString())).Should().BeNull();
        state.Check(Expect("stock:iron", (count + 1).ToString())).Should().NotBeNull();
    }

    [TestMethod]
    public void AMilitaryPressMovesTheValueByOneAndStopsAtTheRange()
    {
        var game = NewGame();
        var presses = new SettingPresses();

        presses
            .Press(game, MilitarySetting.CastleDefenders, 1)
            .Value.Should()
            .Be(1, because: "up from 0 is held to the range's 1");
        new SettingPresses().Press(game, MilitarySetting.Attackers, 1).Value.Should().Be(1);
        new SettingPresses()
            .Press(game, MilitarySetting.Attackers, 2)
            .Value.Should()
            .Be(1, because: "held to the range");
        new SettingPresses()
            .Press(game, MilitarySetting.Occupation(3), 1)
            .Value.Should()
            .Be(4, because: "up from 4 stays at 4");
        new SettingPresses()
            .Press(game, MilitarySetting.Kept(0), -1)
            .Value.Should()
            .Be(0, because: "down from 0 stays at 0");
    }

    [TestMethod]
    public void ARefusedMilitaryPressLeavesTheNextPressOfTheTickStartingFromTheValueTheSettingKeeps()
    {
        var game = NewGame();
        var presses = new SettingPresses();
        game.Enqueue(presses.Set(game, MilitarySetting.Kept(1), 2));
        game.Tick();

        // The second line's occupation 2 may not fall below its kept minimum 2: the first press changes nothing, the second raises.
        game.Enqueue(presses.Press(game, MilitarySetting.Occupation(1), -1));
        game.Enqueue(presses.Press(game, MilitarySetting.Occupation(1), 1));
        game.Tick();

        game.Players.Military[0].OccupationOf(1).Should().Be(3, because: "the refused lowering never took");
    }

    [TestMethod]
    public void AKeptPressIsHeldToTheOccupationValueQueuedForTheTickNotToThePresentOne()
    {
        var game = NewGame();
        var presses = new SettingPresses();
        game.Enqueue(presses.Set(game, MilitarySetting.Occupation(2), 3));
        game.Enqueue(presses.Set(game, MilitarySetting.Kept(2), 3));
        game.Tick();

        // "occupation +" then "kept +" in one tick: the kept press stops at the occupation the first press queued, 4, not at the present 3.
        game.Enqueue(presses.Press(game, MilitarySetting.Occupation(2), 1));
        game.Enqueue(presses.Press(game, MilitarySetting.Kept(2), 1));
        game.Tick();

        game.Players.Military[0].KeptOf(2).Should().Be(4, because: "the occupation raised to 4 in the same tick");
    }

    [TestMethod]
    public void ARaiseThenALowerOfOneMilitarySettingInOneTickEndsWhereTheLastPressLeftIt()
    {
        var game = NewGame();
        var presses = new SettingPresses();

        game.Enqueue(presses.Set(game, MilitarySetting.CastleDefenders, 5));
        game.Enqueue(presses.Press(game, MilitarySetting.CastleDefenders, 1));
        game.Enqueue(presses.Press(game, MilitarySetting.CastleDefenders, -1));
        game.Tick();

        game.Players.Military[0].WantedDefenders.Should().Be(5, because: "5, then up, then down");
    }

    [TestMethod]
    public void TheMilitaryReadoutNamesTheSettingAndShowsItsValueTheAttackersAsAWordAndTheDefendersWithTheCountStanding()
    {
        var game = NewGame();
        game.Enqueue(SettingControls.To(game, MilitarySetting.CastleDefenders, 7));
        game.Enqueue(SettingControls.To(game, MilitarySetting.Attackers, 1));
        game.Tick();

        SettingControls.Readout(game, MilitarySetting.CastleDefenders).Should().Be("castle-defenders: 7 (standing 0)");
        SettingControls.Readout(game, MilitarySetting.Attackers).Should().Be("attackers: strong");
        SettingControls.Readout(game, MilitarySetting.Occupation(2)).Should().Be("second-line-occupation: 3");
    }

    [TestMethod]
    public void AMilitarySetSettingStepNamesTheSettingAndTheValueAndAPressSettingStepTheDirection()
    {
        var script = Parse(
            "set-setting castle-defenders 12\npress-setting front-line-kept +\npress-setting attackers -"
        );

        script.Problems.Should().BeEmpty();
        var set = (SetSettingStep)script.Steps[0];
        (((string, int))((set.Name, set.Step))).Should().Be(("castle-defenders", 12));
        script
            .Steps[1]
            .Should()
            .Be(
                new PressSettingStep
                {
                    Line = 2,
                    Name = "front-line-kept",
                    Delta = 1,
                }
            );
        script
            .Steps[2]
            .Should()
            .Be(
                new PressSettingStep
                {
                    Line = 3,
                    Name = "attackers",
                    Delta = -1,
                }
            );
    }

    [TestMethod]
    [DataRow("set-setting castle-defenders 0")]
    [DataRow("set-setting castle-defenders 100")]
    [DataRow("set-setting attackers 2")]
    [DataRow("set-setting front-line-occupation 5")]
    [DataRow("press-setting castle-defenders up")]
    public void AMilitarySettingStepWithAValueOutOfItsRangeIsAProblem(string line)
    {
        Parse(line).Problems.Should().HaveCount(1);
    }

    [TestMethod]
    public void ThePlayStateReadsAMilitarySettingAsAGameField()
    {
        PlayFields.IsGame("setting:castle-defenders").Should().BeTrue();
        PlayFields.MilitarySettingOf("setting:front-line-kept").Should().Be(MilitarySetting.Kept(3));
        PlayFields.MilitarySettingOf("setting:no-such").Should().BeNull();
    }
}
