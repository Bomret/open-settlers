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
            SettingControls.Move(game, DistributionSetting.ConstructionPlanks, -1).Value,
            "down from 50"
        );
        Assert.AreEqual(
            50,
            SettingControls.Move(game, DistributionSetting.ConstructionPlanks, 1).Value,
            "up from 50 stays at 50"
        );
        Assert.AreEqual(
            0,
            SettingControls.Move(NewGame(0), DistributionSetting.ConstructionPlanks, -1).Value,
            "down from 0 stays at 0"
        );
    }

    [TestMethod]
    public void ThePressSendsTheSetSettingCommandAndTheGameAppliesIt()
    {
        var game = NewGame();

        game.Enqueue(SettingControls.Move(game, DistributionSetting.ConstructionPlanks, -10));
        game.Tick();

        Assert.AreEqual(40, game.Settings.Step(DistributionSetting.ConstructionPlanks));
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
}
