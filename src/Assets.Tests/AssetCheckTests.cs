using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Assets;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

/// <summary>The asset check on a fake assets port: no install on disk.</summary>
[TestClass]
public sealed class AssetCheckTests
{
    // A content folder that does not exist: the fake port stands in for it, and the launch's own port finds nothing.
    const string NoFolder = "/no/such/folder";

    static readonly LaunchArgs Check = LaunchArgs.Parse(["--check", "--content", NoFolder]);

    static Asset Entry(string kind, string file, string? entry, Func<Preview>? load = null, bool alias = false) =>
        new()
        {
            Kind = kind,
            File = file,
            Entry = entry,
            IsAlias = alias,
            Name = entry ?? file,
            Load = load ?? (() => new NotePreview { Summary = "ok" }),
        };

    static CheckReport Run(params IAssetKind[] kinds) => AssetCheck.Run(Check, new FakeAssets(kinds));

    [TestMethod]
    public void EveryListedFileIsReportedWithItsEntryCountAndKindAndTheExitCodeIsZero()
    {
        var report = Run(
            new ListedKind("sound", Entry("sound", "snd/01.SND", null), Entry("sound", "snd/03.SND", null))
        );

        report.ExitCode.Should().Be(0);
        report
            .Lines.ToList()
            .Should()
            .Equal([
                "snd/01.SND: 1 entry (sound)",
                "snd/03.SND: 1 entry (sound)",
                "2 files read, 2 entries read, 0 failed",
            ]);
    }

    [TestMethod]
    public void AFileWithSeveralEntriesAndKindsListsTheCountAndEachKindOnce()
    {
        var report = Run(
            new ListedKind("palette", Entry("palette", "loca/A.PA", "1")),
            new ListedKind("sprite", Entry("sprite", "loca/A.PA", "2"), Entry("sprite", "loca/A.PA", "3"))
        );

        report.Lines.ToList().Should().Contain("loca/A.PA: 3 entries (palette, sprite)");
    }

    [TestMethod]
    public void AliasesAreCountedApartFromEntries()
    {
        var report = Run(
            new ListedKind("sprite", Entry("sprite", "loca/A.PA", "2"), Entry("sprite", "loca/A.PA", "3", alias: true))
        );

        report.Lines.ToList().Should().Contain("loca/A.PA: 1 entry, 1 alias (sprite)");
        report.Lines[^1].Should().Be("1 files read, 1 entries read, 1 alias, 0 failed");
    }

    [TestMethod]
    public void AFailingFileIsReportedWithItsFileAndTheOtherFilesAreStillRead()
    {
        var bad = Entry("sound", "snd/01.SND", null, () => throw new InvalidDataException("the file is empty"));

        var report = Run(new ListedKind("sound", bad, Entry("sound", "snd/02.SND", null)));

        report.ExitCode.Should().Be(1);
        report.Lines.ToList().Should().Contain("FAIL snd/01.SND: the file is empty");
        report.Lines.ToList().Should().Contain("snd/02.SND: 1 entry (sound)");
    }

    [TestMethod]
    public void AFailureNamesTheFileTheEntryAndTheReason()
    {
        var bad = Entry("sprite", "loca/A.PA", "7", () => throw new InvalidDataException("run past the end"));

        var report = Run(new ListedKind("sprite", bad));

        report.Lines.ToList().Should().Contain("FAIL loca/A.PA entry 7: run past the end");
    }

    [TestMethod]
    public void AFileThatFailsAsAWholeIsReportedOnceHoweverManyKindsListIt()
    {
        var missing = new FileNotFoundException("the archive loca/A.PA is missing");

        var report = Run(
            new ListedKind("palette", Entry("palette", "loca/A.PA", null, () => throw missing)),
            new ListedKind("sprite", Entry("sprite", "loca/A.PA", null, () => throw missing))
        );

        report.ExitCode.Should().Be(1);
        report
            .Lines.ToList()
            .Should()
            .Equal(["FAIL loca/A.PA: the archive loca/A.PA is missing", "0 files read, 0 entries read, 1 failed"]);
    }

    [TestMethod]
    public void AProgrammingErrorWhileLoadingIsNotReportedAsAnUnreadableEntry()
    {
        var bug = Entry("sprite", "loca/A.PA", "7", () => throw new IndexOutOfRangeException("reader bug"));

        FluentActions
            .Invoking(() => Run(new ListedKind("sprite", bug)))
            .Should()
            .ThrowExactly<IndexOutOfRangeException>();
    }

    [TestMethod]
    public void AKindThatCannotListItsAssetsFailsOnceAndTheOtherKindsAreStillRead()
    {
        var broken = new ListedKind("broken") { ListingFails = new IOException("cannot list") };

        var report = Run(broken, new ListedKind("text", Entry("text", "loca/T.TXT", null)));

        report.ExitCode.Should().Be(1);
        report.Lines.ToList().Should().Contain("FAIL broken: cannot list the assets: cannot list");
        report.Lines.ToList().Should().Contain("loca/T.TXT: 1 entry (text)");
    }

    [TestMethod]
    public void AKindThatCrashesWhileListingPropagates()
    {
        var buggy = new ListedKind("buggy") { ListingFails = new IndexOutOfRangeException("bug") };

        FluentActions.Invoking(() => Run(buggy)).Should().ThrowExactly<IndexOutOfRangeException>();
    }

    [TestMethod]
    public void TwoKindsOfOneNameClashAndUniqueNamesDoNot()
    {
        var clash = AssetCheck.NameClash([new ListedKind("text"), new ListedKind("sound"), new ListedKind("text")]);

        clash.Should().Contain("\"text\"");
        AssetCheck.NameClash([new ListedKind("text"), new ListedKind("sound")]).Should().BeNull();
        AssetCheck.NameClash([]).Should().BeNull();
    }

    [TestMethod]
    public void TwoKindsOfTheSameNameStopTheCheckWithExitCodeThree()
    {
        var report = Run(
            new ListedKind("text", Entry("text", "snd/01.SND", "1")),
            new ListedKind("text", Entry("text", "snd/01.SND", "2"))
        );

        report.ExitCode.Should().Be(3);
        report.Lines.Should().HaveCount(1);
        report.Lines[0].Should().StartWith("ERROR ");
        report.Lines[0].Should().Contain("\"text\"");
    }

    [TestMethod]
    public void APortWithNoUsableDataExitsTwoWithItsReasonAndReadsNothing()
    {
        var report = AssetCheck.Run(Check, LaunchInstall.Assets(Check));

        report.ExitCode.Should().Be(2);
        report
            .Lines.ToList()
            .Should()
            .Equal([$"ERROR content folder not found: {Path.GetFullPath(NoFolder)} ({LaunchInstall.HowToGive})"]);
    }

    [TestMethod]
    public void ABadArgumentExitsFourBeforeThePortIsAsked()
    {
        var args = LaunchArgs.Parse(["--check", "--map", "--content", NoFolder]);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        report.ExitCode.Should().Be(4);
        report.Lines.Any(l => l.Contains(LaunchInstall.HowToGive)).Should().BeFalse();
    }

    [TestMethod]
    public void AFlagWithoutItsValueExitsFour()
    {
        var report = AssetCheck.Run(LaunchArgs.Parse(["--check", "--content"]), new FakeAssets());

        report.ExitCode.Should().Be(4);
        report.Lines.Any(l => l.Contains("--content needs a value")).Should().BeTrue();
    }

    [TestMethod]
    public void AContentSetInTheContentFormatExitsFourBeforeThePortIsAsked()
    {
        var basic = PythonTool.InRepo("content", "basic");
        var args = LaunchArgs.Parse(["--check", "--content", basic]);

        // An empty port would pass with exit code 0, so the exit code shows the check refused before it.
        var report = AssetCheck.Run(args, new FakeAssets());

        report.ExitCode.Should().Be(LaunchArgs.BadArgumentExitCode);
        report
            .Lines.ToList()
            .Should()
            .Equal([
                $"ERROR the asset check (--check) reads only an install, and {Path.GetFullPath(basic)} is a content set in the content format",
            ]);
    }
}
