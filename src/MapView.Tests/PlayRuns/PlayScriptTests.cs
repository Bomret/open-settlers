using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests.PlayRuns;

[TestClass]
public sealed class PlayScriptTests
{
    static PlayScript Parse(string text) => PlayScript.Parse(text, "play/t.play");

    [TestMethod]
    public void CommentsAndBlankLinesAreSkippedAndStepsKeepTheirLine()
    {
        var script = Parse("# a comment\n\n  wait 1.5  \n\t# another\nwait 2");

        script.Problems.Should().BeEmpty();
        script.Steps.Should().HaveCount(2);
        script.Steps[0].Should().Be(new WaitStep { Line = 3, Seconds = 1.5 });
        script.Steps[1].Line.Should().Be(5);
    }

    [TestMethod]
    public void TheStemIsTheFileNameWithoutItsExtension()
    {
        Parse("").Stem.Should().Be("t");
    }

    [TestMethod]
    public void AnUnknownStepIsAProblemNamingScriptAndLine()
    {
        var script = Parse("wait 1\n\nfly 3");

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().Be("play/t.play line 3: unknown step 'fly'");
        script.Steps.Should().HaveCount(1);
    }

    [TestMethod]
    [DataRow("wait", "takes 1 argument")]
    [DataRow("wait soon", "not a number of seconds")]
    [DataRow("wait -1", "not a number of seconds")]
    [DataRow("wait NaN", "not a number of seconds")]
    [DataRow("wait 1 2", "takes 1 argument")]
    public void ABadWaitIsAProblemNamingItsLine(string line, string reason)
    {
        var script = Parse("# first\n" + line);

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("play/t.play line 2: ");
        script.Problems[0].Should().Contain(reason);
    }

    [TestMethod]
    public void EveryBadLineIsReported()
    {
        var script = Parse("nope\nwait x\nwait 1");

        script.Problems.Should().HaveCount(2);
        script.Steps.Should().HaveCount(1);
    }

    [TestMethod]
    public void TheInputStepsReadTheirArguments()
    {
        var script = Parse(
            "press Shift+Equal\nhold Right 0.5\nscroll up\nscroll down 3\nscroll up 2 100 50\n"
                + "drag 1 2 30 40\npinch 1.5\nswipe -2 3.5\nshot a\ndump b"
        );

        script.Problems.Should().BeEmpty();
        script.Steps[0].Should().Be(new PressStep { Line = 1, Key = "Shift+Equal" });
        script
            .Steps[1]
            .Should()
            .Be(
                new HoldStep
                {
                    Line = 2,
                    Key = "Right",
                    Seconds = 0.5,
                }
            );
        script
            .Steps[2]
            .Should()
            .Be(
                new ScrollStep
                {
                    Line = 3,
                    Up = true,
                    Count = 1,
                }
            );
        script
            .Steps[3]
            .Should()
            .Be(
                new ScrollStep
                {
                    Line = 4,
                    Up = false,
                    Count = 3,
                }
            );
        script
            .Steps[4]
            .Should()
            .Be(
                new ScrollStep
                {
                    Line = 5,
                    Up = true,
                    Count = 2,
                    At = (100, 50),
                }
            );
        script
            .Steps[5]
            .Should()
            .Be(
                new DragStep
                {
                    Line = 6,
                    FromX = 1,
                    FromY = 2,
                    ToX = 30,
                    ToY = 40,
                }
            );
        script.Steps[6].Should().Be(new PinchStep { Line = 7, Factor = 1.5f });
        script
            .Steps[7]
            .Should()
            .Be(
                new SwipeStep
                {
                    Line = 8,
                    Dx = -2,
                    Dy = 3.5f,
                }
            );
        script.Steps[8].Should().Be(new ShotStep { Line = 9, Name = "a" });
        script.Steps[9].Should().Be(new DumpStep { Line = 10, Name = "b" });
    }

    [TestMethod]
    [DataRow("press", "takes 1 argument")]
    [DataRow("press Control+A", "modifier")]
    [DataRow("press +", "key")]
    [DataRow("hold Left", "takes 2 arguments")]
    [DataRow("hold Left x", "not a number of seconds")]
    [DataRow("scroll sideways", "up or down")]
    [DataRow("scroll up 0", "whole number")]
    [DataRow("scroll up 1 5", "takes 1 to 4")]
    [DataRow("scroll up 1 a b", "not a number")]
    [DataRow("drag 1 2 3", "takes 4 arguments")]
    [DataRow("drag 1 2 3 x", "not a number")]
    [DataRow("pinch 0", "positive")]
    [DataRow("pinch big", "positive")]
    [DataRow("swipe 1", "takes 2 arguments")]
    [DataRow("shot", "takes 1, 3, 4, or 5 arguments")]
    [DataRow("shot a 1", "takes 1, 3, 4, or 5 arguments")]
    [DataRow("shot a 1 2 3 4 5", "takes 1, 3, 4, or 5 arguments")]
    [DataRow("shot a -1 2", "not a whole number of zero or more")]
    [DataRow("shot a 1 2 x", "not a whole number of zero or more")]
    [DataRow("shot a 1 2 1 0", "not a whole number of 1 or more")]
    [DataRow("shot a 1 2 1 1.5", "not a whole number of 1 or more")]
    [DataRow("shot a/b 1 2", "no file name")]
    [DataRow("dump a 1 2", "takes 1 argument")]
    [DataRow("shot a/b", "no file name")]
    [DataRow("dump ..", "no file name")]
    [DataRow("shot ../x", "no file name")]
    [DataRow("dump ../x", "no file name")]
    [DataRow("list", "takes 1 argument")]
    [DataRow("list a b", "takes 1 argument")]
    [DataRow("list ..", "no file name")]
    [DataRow("list a/b", "no file name")]
    [DataRow("list a\\b", "no file name")]
    public void ABadInputStepIsAProblemNamingItsLine(string line, string reason)
    {
        var script = Parse("wait 1\n" + line);

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("play/t.play line 2: ");
        script.Problems[0].Should().Contain(reason);
    }

    [TestMethod]
    [DataRow("mark 5", "'5' is a number, a mark's label is not")]
    [DataRow("name a/b 18 6 flag", "'a/b' is no alias, use letters, digits, '-', and '_'")]
    public void ABadMarkOrNameIsAProblemNamingItsLineAndReason(string line, string reason)
    {
        var script = Parse("wait 1\n" + line);

        string.Join("\n", script.Problems).Should().Be("play/t.play line 2: " + reason);
    }

    [TestMethod]
    public void AListStepReadsItsName()
    {
        var script = Parse("wait 1\nlist start");

        script.Problems.Should().BeEmpty();
        script.Steps[1].Should().Be(new ListStep { Line = 2, Name = "start" });
    }

    [TestMethod]
    public void AShotStepAtATileReadsItsRadiusAndScaleWithTheirDefaults()
    {
        var script = Parse("shot a 3 4\nshot b 3 4 0\nshot c 3 4 2 3");

        script.Problems.Should().BeEmpty();
        script
            .Steps[0]
            .Should()
            .Be(
                new ShotStep
                {
                    Line = 1,
                    Name = "a",
                    Tile = new ShotTile
                    {
                        Column = 3,
                        Row = 4,
                        Radius = 1,
                        Scale = 1,
                    },
                }
            );
        script
            .Steps[1]
            .Should()
            .Be(
                new ShotStep
                {
                    Line = 2,
                    Name = "b",
                    Tile = new ShotTile
                    {
                        Column = 3,
                        Row = 4,
                        Radius = 0,
                        Scale = 1,
                    },
                }
            );
        script
            .Steps[2]
            .Should()
            .Be(
                new ShotStep
                {
                    Line = 3,
                    Name = "c",
                    Tile = new ShotTile
                    {
                        Column = 3,
                        Row = 4,
                        Radius = 2,
                        Scale = 3,
                    },
                }
            );
    }

    [TestMethod]
    public void AnExpectStepReadsItsFieldOperatorAndValue()
    {
        var script = Parse("expect camera-x >= 10\nexpect zoom = 1.25\nexpect seed = 1234 5678 1234 5678");

        script.Problems.Should().BeEmpty();
        script
            .Steps[0]
            .Should()
            .Be(
                new ExpectStep
                {
                    Line = 1,
                    Field = "camera-x",
                    Op = ">=",
                    Value = "10",
                }
            );
        ((ExpectStep)script.Steps[1]).Value.Should().Be("1.25");
        ((ExpectStep)script.Steps[2]).Value.Should().Be("1234 5678 1234 5678");
    }

    [TestMethod]
    public void TheClickStepsReadTheirTileAndName()
    {
        var script = Parse("click-tile 3 17\nbutton Road");

        script.Problems.Should().BeEmpty();
        script
            .Steps[0]
            .Should()
            .Be(
                new ClickTileStep
                {
                    Line = 1,
                    Column = 3,
                    Row = 17,
                }
            );
        script.Steps[1].Should().Be(new ButtonStep { Line = 2, Name = "Road" });
    }

    [TestMethod]
    public void AButtonNameIsTheRestOfTheLineOneSpaceBetweenItsWords()
    {
        var script = Parse("button Build   help");

        script.Problems.Should().BeEmpty();
        script.Steps[0].Should().Be(new ButtonStep { Line = 1, Name = "Build help" });
    }

    [TestMethod]
    public void ASeedStepEntersTheSeedText()
    {
        var script = Parse("seed 1234567812345678");

        script.Problems.Should().BeEmpty();
        script.Steps[0].Should().Be(new SeedStep { Line = 1, Text = "1234567812345678" });
    }

    [TestMethod]
    [DataRow("click-tile 3", "takes 2 arguments")]
    [DataRow("click-tile 3 4 5", "takes 2 arguments")]
    [DataRow("click-tile x 4", "not a whole number of zero or more")]
    [DataRow("click-tile 3 -1", "not a whole number of zero or more")]
    [DataRow("click-tile 3.5 4", "not a whole number of zero or more")]
    [DataRow("button", "takes a name")]
    [DataRow("seed", "takes 1 argument")]
    [DataRow("seed 1 2", "takes 1 argument")]
    public void ABadClickStepIsAProblemNamingItsLine(string line, string reason)
    {
        var script = Parse("wait 1\n" + line);

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("play/t.play line 2: ");
        script.Problems[0].Should().Contain(reason);
    }

    [TestMethod]
    public void AButtonStepFindsAShownLabelExactly()
    {
        var step = new ButtonStep { Line = 4, Name = "Road" };

        step.Missing(["Flag", "Road"]).Should().BeNull();
        step.Missing(["Flag", "road"]).Should().Contain("shown: Flag, road");
    }

    [TestMethod]
    public void AButtonStepWithNoButtonShownSaysSo()
    {
        var step = new ButtonStep { Line = 4, Name = "Road" };

        step.Missing([]).Should().Contain("no button is shown");
    }

    [TestMethod]
    public void AnExpectStepReadsTheGameFields()
    {
        var script = Parse("expect ticks >= 10\nexpect logs = 0\nexpect flag-goods:27,5 >= 2");

        script.Problems.Should().BeEmpty();
        ((ExpectStep)script.Steps[0]).Field.Should().Be("ticks");
        ((ExpectStep)script.Steps[1]).Field.Should().Be("logs");
        ((ExpectStep)script.Steps[2]).Field.Should().Be("flag-goods:27,5");
    }

    [TestMethod]
    public void An_expect_on_the_digest_takes_its_hex_digits_as_text()
    {
        var script = Parse("expect digest = da62d96f83fc3cae");

        script.Problems.Should().HaveCount(0);
        script
            .Steps[0]
            .Should()
            .Be(
                new ExpectStep
                {
                    Line = 1,
                    Field = "digest",
                    Op = "=",
                    Value = "da62d96f83fc3cae",
                }
            );
    }

    [TestMethod]
    [DataRow("expect zoom", "takes a field, an operator, and a value")]
    [DataRow("expect height = 3", "unknown field 'height'")]
    [DataRow("expect flag-goods:27 = 3", "unknown field 'flag-goods:27'")]
    [DataRow("expect flag-goods:a,5 = 3", "unknown field 'flag-goods:a,5'")]
    [DataRow("expect zoom == 3", "unknown operator '=='")]
    [DataRow("expect zoom = big", "not a number")]
    [DataRow("expect zoom = 1 2", "not a number")]
    [DataRow("expect seed < 3", "takes only '='")]
    [DataRow("expect winner > 0", "'winner' takes only '=', not '>'")]
    [DataRow("expect digest < 3", "takes only '='")]
    public void ABadExpectIsAProblemNamingItsLine(string line, string reason)
    {
        var script = Parse("wait 1\n" + line);

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("play/t.play line 2: ");
        script.Problems[0].Should().Contain(reason);
    }

    [TestMethod]
    public void EveryCheckedInScriptReadsWithoutProblems()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "OpenSettlers.csproj")))
        {
            folder = folder.Parent;
        }

        var scripts = Directory.GetFiles(Path.Combine(folder!.FullName, "play"), "*.play");

        scripts.Should().NotBeEmpty();
        foreach (var path in scripts)
        {
            var script = PlayScript.Read(path);

            script.Problems.Should().BeEmpty(because: string.Join("; ", script.Problems));
            script.Steps.Should().NotBeEmpty();
        }
    }

    [TestMethod]
    public void AMissingFileIsOneProblem()
    {
        var script = PlayScript.Read("/no/such/dir/x.play");

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().Contain("/no/such/dir/x.play");
    }

    [TestMethod]
    public void AnEmptyPathIsOneProblemAndNoSteps()
    {
        var script = PlayScript.Read("");

        script.Problems.ToArray().Should().Equal(["'': script: the path is empty"]);
        script.Steps.Should().BeEmpty();
    }

    [TestMethod]
    public void APathWithANulIsOneProblemNamingThePath()
    {
        // The file system refuses a path with a NUL character (an ArgumentException), not an IOException.
        var script = PlayScript.Read("a\0b");

        script.Problems.Should().HaveCount(1);
        script.Problems[0].Should().StartWith("a\0b: script: cannot be read: ");
        script.Steps.Should().BeEmpty();
    }

    [TestMethod]
    public void ADirectoryPathIsOneProblemAndNoSteps()
    {
        // A directory cannot be read as a file whoever runs the test, root included.
        var folder = System.IO.Directory.CreateTempSubdirectory("play-script").FullName;
        try
        {
            var script = PlayScript.Read(folder);

            script.Problems.Should().HaveCount(1);
            script.Problems[0].Should().StartWith(folder + ": ");
            script.Steps.Should().BeEmpty();
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }
}
