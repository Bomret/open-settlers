using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

[TestClass]
public sealed class ThingCheckTests
{
    const double Frame = 1.0 / 30;

    static readonly Thing Tree = new()
    {
        Kind = "object",
        X = 12,
        Y = 4,
        Values = [("code", "0x0a")],
        Name = "tree",
    };
    static readonly Thing Rock = new()
    {
        Kind = "object",
        X = 13,
        Y = 4,
        Values = [("code", "0x31")],
        Name = null,
    };

    PlayState _state = new()
    {
        CameraX = 0,
        CameraY = 0,
        Zoom = 1f,
        Seed = "1",
        Size = 1,
        Things = [Tree, Rock],
    };

    static PlayScript Parse(string text) => PlayScript.Parse(text, "play/t.play");

    IReadOnlyList<string> Problems(string script)
    {
        var run = new PlayRun(Parse(script), () => _state, "unused", _ => null);
        for (var i = 0; i < 5; i++)
        {
            run.Advance(Frame);
        }

        return run.Problems;
    }

    [TestMethod]
    public void TheChecksReadTheirArguments()
    {
        var script = Parse("expect-at 12 4 tree\nexpect-count carrier >= 0\nexpect-count object:0x0a = 1");

        script.Problems.Should().BeEmpty();
        script.Steps[0].Should().BeAssignableTo<ExpectAtStep>();
        script.Steps[1].Should().BeAssignableTo<ExpectCountStep>();
        script.Steps[2].Line.Should().Be(3);
    }

    [TestMethod]
    [DataRow("expect-at a 4 tree", "'a' is not a whole number")]
    [DataRow("expect-at 12 -1 tree", "'-1' is not a whole number")]
    [DataRow("expect-at 12 4.5 tree", "'4.5' is not a whole number")]
    [DataRow("expect-at 12 4", "'expect-at' takes 3 arguments, found 2")]
    [DataRow("expect-at 12 4 tree tree", "'expect-at' takes 3 arguments, found 4")]
    [DataRow("expect-at 12 4 object:0x", "'object:0x' is a malformed raw code")]
    [DataRow("expect-at 12 4 object:zz", "'object:zz' is a malformed raw code")]
    [DataRow("expect-at 12 4 object:0xg1", "'object:0xg1' is a malformed raw code")]
    [DataRow("expect-at 12 4 object:0x100", "'object:0x100' is over 0xff")]
    [DataRow("expect-count tree >= -1", "'-1' is not a whole number")]
    [DataRow("expect-count tree >= many", "'many' is not a whole number")]
    [DataRow("expect-count tree == 1", "unknown operator '=='")]
    [DataRow("expect-count tree >=", "'expect-count' takes 3 arguments, found 2")]
    public void ABadCheckIsOneProblemNamingItsLine(string line, string reason)
    {
        var script = Parse("wait 1\n" + line);

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("play/t.play line 2: ");
        script.Problems[0].Should().Contain(reason);
        script.Steps.Should().HaveCount(1);
    }

    [TestMethod]
    public void ANameFromAnyTableIsKnown()
    {
        var script = Parse("expect-count carrier = 0\nexpect-count woodcutter = 0\nexpect-count tree = 1");

        script.Problems.Should().BeEmpty();
    }

    [TestMethod]
    public void AnExpectAtPassesOnAMatchingNode()
    {
        Problems("expect-at 12 4 tree").Should().BeEmpty();
    }

    [TestMethod]
    public void AnExpectAtOnARawCodeMatchesTheCode()
    {
        Problems("expect-at 12 4 object:0x0a\nexpect-at 13 4 object:0x31").Should().BeEmpty();
    }

    [TestMethod]
    public void AnExpectAtOnAnEmptyNodeFailsSayingWhatTheNodeHolds()
    {
        var problems = Problems("expect-at 5 5 tree");

        problems[0].Should().Be("play/t.play line 1: expect-at 5 5 tree failed: the node holds nothing");
    }

    [TestMethod]
    public void AnExpectAtOnTheWrongThingNamesWhatTheNodeHolds()
    {
        var problems = Problems("expect-at 12 4 object:0x31");

        problems[0]
            .Should()
            .Be("play/t.play line 1: expect-at 12 4 object:0x31 failed: the node holds object 12,4 code=0x0a tree");
    }

    [TestMethod]
    public void ANameSharedBySeveralCodesMatchesAnyOfThem()
    {
        _state = _state with
        {
            Things =
            [
                new Thing
                {
                    Kind = "object",
                    X = 1,
                    Y = 1,
                    Values = [("code", "0x17")],
                    Name = "tree",
                },
            ],
        };

        Problems("expect-at 1 1 tree").Should().BeEmpty();
    }

    [TestMethod]
    public void AnExpectAtOutsideTheMapIsAProblem()
    {
        var problems = Problems("expect-at 32 4 tree");

        problems[0].Should().Contain("line 1: ");
        problems[0].Should().Contain("outside the 32 by 32 map");
    }

    [TestMethod]
    public void AnExpectAtOnTheLastNodeOfTheMapIsInside()
    {
        var problems = Problems("expect-at 31 31 tree");

        problems[0].Should().Contain("the node holds nothing");
    }

    [TestMethod]
    public void AnExpectCountCountsTheMatchingThings()
    {
        Problems("expect-count tree = 1\nexpect-count object = 2\nexpect-count stone = 0").Should().BeEmpty();
        Problems("expect-count tree >= 1\nexpect-count tree > 0\nexpect-count tree < 2").Should().BeEmpty();
        Problems("expect-count tree <= 1\nexpect-count object:0x31 = 1").Should().BeEmpty();
    }

    [TestMethod]
    public void AFailedExpectCountStatesTheExpectationAndTheCount()
    {
        var problems = Problems("expect-count tree >= 30");

        problems[0].Should().Be("play/t.play line 1: expect-count tree >= 30 failed: actual 1");
    }

    [TestMethod]
    public void AnExpectCountOnAKindTheMapViewCannotListFails()
    {
        var problems = Problems("expect-count settler = 0");

        problems[0].Should().Contain("line 1: ");
        problems[0].Should().Contain("the map view cannot list settler");
    }

    [TestMethod]
    [DataRow("building")]
    [DataRow("flag")]
    [DataRow("road")]
    public void AnExpectAtOnAKindTheMapViewCannotListFails(string kind)
    {
        var problems = Problems($"expect-at 12 4 {kind}");

        problems[0].Should().Contain($"the map view cannot list {kind}");
    }

    [TestMethod]
    [DataRow("carrier")]
    [DataRow("builder")]
    [DataRow("walks")]
    [DataRow("castle")]
    public void AJobStateOrBuildingTypeNameTheMapViewCannotListFails(string name)
    {
        Problems($"expect-count {name} = 0")[0].Should().Contain($"the map view cannot list {name}");
        Problems($"expect-at 12 4 {name}")[0].Should().Contain($"the map view cannot list {name}");
    }

    [TestMethod]
    public void AMapViewCheckOfANameNoTableHoldsNamesItAsUnknown()
    {
        Problems("expect-count oak = 1")[0].Should().Contain("unknown name or building type 'oak'");
    }

    [TestMethod]
    public void ARawCodeValueWithoutThePrefixMatchesNothingAndDoesNotThrow()
    {
        _state = _state with
        {
            Things =
            [
                new Thing
                {
                    Kind = "object",
                    X = 1,
                    Y = 1,
                    Values = [("code", "a")],
                    Name = null,
                },
            ],
        };

        Problems("expect-at 1 1 object:0x0a")[0].Should().Contain("the node holds object 1,1 code=a");
    }

    [TestMethod]
    public void AKindTheGameViewListsIsCounted()
    {
        var settler = new Thing
        {
            Kind = "settler",
            X = 3,
            Y = 3,
            Values = [],
            Name = null,
        };
        _state = _state with { Ticks = 0, Things = [Tree, settler] };

        Problems("expect-count settler = 1\nexpect-at 3 3 settler").Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("flag")]
    [DataRow("building")]
    public void InTheMapViewTheKindShadowsTheObjectNameAndTheRawCodeReachesTheObject(string word)
    {
        _state = _state with
        {
            Things =
            [
                new Thing
                {
                    Kind = "object",
                    X = 5,
                    Y = 5,
                    Values = [("code", "0x01")],
                    Name = word,
                },
            ],
        };

        Problems($"expect-count {word} = 1")[0].Should().Contain($"the map view cannot list {word}");
        Problems("expect-at 5 5 object:0x01").Should().BeEmpty();
    }
}
