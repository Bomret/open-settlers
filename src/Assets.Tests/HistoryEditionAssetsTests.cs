using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Assets;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

/// <summary>The History Edition assets port over an install in a temporary folder.</summary>
[TestClass]
public sealed class HistoryEditionAssetsTests
{
    static LaunchArgs Check(FakeInstall fake) => LaunchArgs.Parse(["--check", "--content", fake.Root]);

    static CheckReport Run(FakeInstall fake)
    {
        var args = Check(fake);

        return AssetCheck.Run(args, LaunchInstall.Assets(args));
    }

    [TestMethod]
    public void TheKindsHaveUniqueNamesAndStampTheirAssetsWithTheirOwnName()
    {
        // One minimal file per kind: every entry of the three archives is one byte, so each kind's normal listing path
        // runs and not only its missing-file path.
        var archive = ArchiveBytes.Build(4000, Enumerable.Range(1, 3999).ToDictionary(n => n, _ => new byte[] { 0 }));
        byte[] midi =
        [
            .. "MThd"u8.ToArray(),
            0,
            0,
            0,
            6,
            0,
            0,
            0,
            1,
            0,
            96,
            .. "MTrk"u8.ToArray(),
            0,
            0,
            0,
            4,
            0,
            0xFF,
            0x2F,
            0,
        ];
        using var fake = new FakeInstall()
            .Put("loca/SPAD.PA", archive)
            .Put("loca/SPAE.PA", archive)
            .Put("loca/SPAF.PA", archive)
            .Put("snd/01.SND", [1])
            .Put("snd/music_1.midi", midi)
            .Put("loca/eng.txt", "A=\"x\"\r\n"u8.ToArray())
            .Put("loca/ger.txt", "A=\"y\"\r\n"u8.ToArray())
            .Put("loca/fre.txt", "A=\"z\"\r\n"u8.ToArray());

        var kinds = LaunchInstall.Assets(Check(fake)).Kinds();

        AssetCheck.NameClash(kinds).Should().BeNull();
        foreach (var kind in kinds)
        {
            var assets = kind.Enumerate().ToList();

            assets.Should().NotBeEmpty(because: kind.Name);
            assets.All(a => a.Kind == kind.Name).Should().BeTrue(because: kind.Name);
        }
    }

    [TestMethod]
    public void TheKindsAreListedInNameOrder()
    {
        using var fake = new FakeInstall();

        var names = LaunchInstall.Assets(Check(fake)).Kinds().Select(k => k.Name).ToList();

        names.Should().Equal(names.Order(System.StringComparer.Ordinal).ToList());
    }

    [TestMethod]
    public void EveryPresentSoundFileIsReportedWithItsEntryCountAndKind()
    {
        using var fake = new FakeInstall().Put("snd/01.SND", [1, 2]).Put("snd/03.SND", [1]);

        var report = Run(fake);

        report.Lines.ToList().Should().Contain("snd/01.SND: 1 entry (sound)");
        report.Lines.ToList().Should().Contain("snd/03.SND: 1 entry (sound)");
    }

    [TestMethod]
    public void AnEmptySoundFileIsReportedWithItsFileAndTheOtherFilesAreStillRead()
    {
        using var fake = new FakeInstall().Put("snd/01.SND", []).Put("snd/02.SND", [1]);

        var report = Run(fake);

        report.ExitCode.Should().Be(1);
        report.Lines.Any(l => l.StartsWith("FAIL snd/01.SND: ") && l.Contains("empty")).Should().BeTrue();
        report.Lines.ToList().Should().Contain("snd/02.SND: 1 entry (sound)");
    }

    [TestMethod]
    public void AMissingListedFileIsReportedWithItsFileAndTheOtherKindsAreStillRead()
    {
        using var fake = new FakeInstall().Put("loca/eng.txt", "A=\"x\"\r\n"u8.ToArray());

        var report = Run(fake);

        report.ExitCode.Should().Be(1);
        report.Lines.Any(l => l.StartsWith("FAIL snd: no sound file")).Should().BeTrue();
        report.Lines.Any(l => l.StartsWith("FAIL loca/SPAD.PA: the archive loca/SPAD.PA is missing")).Should().BeTrue();
        report.Lines.ToList().Should().Contain("loca/eng.txt: 1 entry (text)");
    }

    [TestMethod]
    public void FilesTheProgramDoesNotReadAppearNowhereInTheReport()
    {
        using var fake = new FakeInstall().Put("snd/01.SND", [1]).Put("snd/100.SND", [1]).Put("loca/OTHER.DAT", [1]);

        var report = Run(fake);

        report.Lines.ToList().Should().Contain("snd/01.SND: 1 entry (sound)");
        report.Lines.Any(l => l.Contains("100.SND") || l.Contains("OTHER.DAT")).Should().BeFalse();
    }

    [TestMethod]
    public void WithoutAContentFolderTheExitCodeIsFourAndTheReportNamesTheContentFlag()
    {
        var args = LaunchArgs.Parse(["--check"]);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        report.ExitCode.Should().Be(4);
        report.Lines.Single().Should().Contain("--content <folder> is missing");
    }

    [TestMethod]
    public void AFolderWithoutTheProgramExitsTwoAndTheBrowserShowsTheSameText()
    {
        using var fake = new FakeInstall(withProgram: false).Put("snd/01.SND", []);

        var report = Run(fake);
        var state = AssetBrowserState.Open(LaunchInstall.Assets(Check(fake)));

        report.ExitCode.Should().Be(2);
        report.Lines.Any(l => l.StartsWith("FAIL")).Should().BeFalse();
        $"ERROR {state.Message}".Should().Be(report.Lines.Single());
        state.Message.Should().Contain("holds neither Siedler1.exe nor content.json");
    }

    [TestMethod]
    public void AMissingFolderExitsTwoEvenWhenAnEntryWouldFail()
    {
        var args = LaunchArgs.Parse(["--check", "--content", "/no/such/folder"]);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        report.ExitCode.Should().Be(2);
        report.Lines.Single().Should().Contain("content folder not found");
    }

    [TestMethod]
    public void ABadLaunchArgumentExitsFourBeforeTheInstallIsOpened()
    {
        var args = LaunchArgs.Parse(["--check", "--content"]);

        var report = AssetCheck.Run(args, LaunchInstall.Assets(args));

        report.ExitCode.Should().Be(4);
        report.Lines.Any(l => l.Contains("--content needs a value")).Should().BeTrue();
    }

    [TestMethod]
    public void AnArchiveKindShowsAMissingArchiveAsTheFailureOfItsSelectedAsset()
    {
        using var fake = new FakeInstall();

        var state = AssetBrowserState.Open(LaunchInstall.Assets(Check(fake)));

        state.Failure.Should().Contain("loca/SPAD.PA");
    }

    [TestMethod]
    public void TheBrowserListsASoundKindsFilesInNumberOrderAndShowsAFailedFileAsItsReason()
    {
        using var fake = new FakeInstall().Put("snd/10.SND", [1]).Put("snd/02.SND", []);
        var state = AssetBrowserState.Open(LaunchInstall.Assets(Check(fake)), selectFirst: false);

        state.SelectKind("sound");

        state.Assets.Select(a => a.Name).ToList().Should().Equal(["02.SND", "10.SND"]);
        state.Failure.Should().Contain("empty");
        state.SelectAsset(1);
        state.Preview.Should().BeAssignableTo<SoundPreview>();
    }
}
