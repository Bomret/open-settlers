using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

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

        Assert.AreEqual(
            49,
            new SettingPresses().Press(game, DistributionSetting.ConstructionPlanks, -1).Value,
            "down from 50"
        );
        Assert.AreEqual(
            50,
            new SettingPresses().Press(game, DistributionSetting.ConstructionPlanks, 1).Value,
            "up from 50 stays at 50"
        );
        Assert.AreEqual(
            0,
            new SettingPresses().Press(NewGame(0), DistributionSetting.ConstructionPlanks, -1).Value,
            "down from 0 stays at 0"
        );
    }

    [TestMethod]
    public void ThePressSendsTheSetSettingCommandAndTheGameAppliesIt()
    {
        var game = NewGame();

        game.Enqueue(new SettingPresses().Press(game, DistributionSetting.ConstructionPlanks, -10));
        game.Tick();

        Assert.AreEqual(40, game.Settings.Step(DistributionSetting.ConstructionPlanks));
    }

    [TestMethod]
    public void TwoRaisesOfOneTickBothCount()
    {
        var game = NewGame(13100);
        var presses = new SettingPresses();

        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Tick();
        game.Tick();

        Assert.AreEqual(12, game.Settings.Step(DistributionSetting.ConstructionPlanks), "10 and two presses up");
    }

    [TestMethod]
    public void ARaiseThenALowerOfOneTickEndsWhereTheLastPressLeftTheStep()
    {
        var game = NewGame(13100);
        var presses = new SettingPresses();

        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, -1));
        game.Tick();
        game.Tick();
        Assert.AreEqual(10, game.Settings.Step(DistributionSetting.ConstructionPlanks), "up, then down");

        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, -1));
        game.Enqueue(presses.Press(game, DistributionSetting.ConstructionPlanks, 1));
        game.Tick();
        game.Tick();
        Assert.AreEqual(10, game.Settings.Step(DistributionSetting.ConstructionPlanks), "down, then up");
    }

    [TestMethod]
    public void APressAfterTheTickRanMovesFromTheAppliedStep()
    {
        var game = NewGame(13100);
        var presses = new SettingPresses();
        game.Enqueue(presses.Set(game, DistributionSetting.ConstructionPlanks, 30));
        game.Tick();

        Assert.AreEqual(31, presses.Press(game, DistributionSetting.ConstructionPlanks, 1).Value);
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

        Assert.AreEqual(11, press.Value, "from the new game's step 10");
        Assert.AreEqual(second.TickCount, press.Tick, "queued for the new game's present tick");
    }

    [TestMethod]
    public void TheReadoutNamesTheSettingAndShowsItsWordAndStep()
    {
        var game = NewGame(13100);

        Assert.AreEqual(
            "construction-planks: 13100 (step 10)",
            SettingControls.Readout(game.Settings, DistributionSetting.ConstructionPlanks)
        );
    }

    [TestMethod]
    public void ASetSettingStepNamesTheSettingAndTheStep()
    {
        var script = Parse("set-setting construction-planks 12");

        Assert.IsEmpty(script.Problems);
        var step = (SetSettingStep)script.Steps[0];
        Assert.AreEqual(("construction-planks", 12), (step.Name, step.Step));
    }

    [TestMethod]
    public void APressSettingStepNamesTheSettingAndTheDirection()
    {
        var script = Parse("press-setting hatchet-weight -\npress-setting coal-mine-food +");

        Assert.IsEmpty(script.Problems);
        Assert.AreEqual(
            new PressSettingStep
            {
                Line = 1,
                Name = "hatchet-weight",
                Delta = -1,
            },
            script.Steps[0]
        );
        Assert.AreEqual(
            new PressSettingStep
            {
                Line = 2,
                Name = "coal-mine-food",
                Delta = 1,
            },
            script.Steps[1]
        );
    }

    [TestMethod]
    [DataRow("press-setting construction-planks")]
    [DataRow("press-setting no-such +")]
    [DataRow("press-setting construction-planks up")]
    public void APressSettingStepWithABadArgumentIsAProblem(string line)
    {
        Assert.HasCount(1, Parse(line).Problems);
    }

    [TestMethod]
    [DataRow("set-setting construction-planks")]
    [DataRow("set-setting no-such 3")]
    [DataRow("set-setting construction-planks 51")]
    [DataRow("set-setting construction-planks -1")]
    [DataRow("set-setting construction-planks many")]
    public void ASetSettingStepWithABadArgumentIsAProblem(string line)
    {
        Assert.HasCount(1, Parse(line).Problems);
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

        Assert.IsNull(state.Check(expect));
        Assert.IsTrue(PlayFields.IsGame("setting:construction-planks"));
        Assert.IsFalse(PlayFields.IsGame("setting:no-such"));
        StringAssert.Contains(state.Dump(), "setting:construction-planks=13100\n");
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

        Assert.IsTrue(PlayFields.IsGame("stock:iron"));
        Assert.IsFalse(PlayFields.IsGame("stock:"));
        Assert.IsNull(state.Check(Expect("stock:iron", count.ToString())));
        Assert.IsNotNull(state.Check(Expect("stock:iron", (count + 1).ToString())));
    }
}
