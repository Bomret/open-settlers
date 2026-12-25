using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// The launch's opening of the content folder that --content names (ADR 0025, INV-0022): the folder's marker picks the
// one source that reads it, and a folder that is no usable content is refused with the folder and the reason. The asset
// check's and the browser's half of this class is in src/Assets.Tests.
[TestClass]
public sealed class InstallTests
{
    const string Descriptor = "{\"format\": \"open-settlers\", \"version\": 2, \"name\": \"copy\"}";

    static string BasicFolder() => PythonTool.InRepo("content", "basic");

    static string Refusal(string folder)
    {
        var opened = LaunchInstall.TryOpen(folder, out var content, out var problem);

        opened.Should().BeFalse();
        content.Should().BeNull();
        problem.Should().EndWith($"({LaunchInstall.HowToGive})");

        return problem!;
    }

    [TestMethod]
    public void AFolderWithTheProgramOpensAsTheHistoryEdition()
    {
        using var fake = new FakeInstall().Put("snd/01.SND", [0x80, 0x90]);

        var opened = LaunchInstall.TryOpen(fake.Root, out var content, out var problem);

        opened.Should().BeTrue(because: problem);
        // The install is the one at the folder: its assets port lists the file the folder holds.
        var install = ((ContentSet.HistoryEdition)content!).Install;
        var files = new HistoryEditionAssets(install).Kinds().SelectMany(kind => kind.Enumerate()).Select(a => a.File);
        files.ToList().Should().Contain("snd/01.SND");
        content.Folder.Should().Be(Path.GetFullPath(fake.Root));
    }

    [TestMethod]
    public void TheBasicSetOpensInTheContentFormat()
    {
        var opened = LaunchInstall.TryOpen(BasicFolder(), out var content, out var problem);

        opened.Should().BeTrue(because: problem);
        content.Should().BeOfType<ContentSet.ContentFormat>();
        content!.Folder.Should().Be(Path.GetFullPath(BasicFolder()));
    }

    [TestMethod]
    public void ARelativeFolderResolvesAgainstTheWorkingDirectory()
    {
        var relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), BasicFolder());

        LaunchInstall.TryOpen(relative, out var content, out var problem).Should().BeTrue(because: problem);
        content!.Folder.Should().Be(Path.GetFullPath(BasicFolder()));
    }

    [TestMethod]
    public void AMissingFolderIsNoUsableContentNamingTheFolder()
    {
        var missing = Path.Combine(Path.GetTempPath(), "open-settlers-tests-missing-folder");

        Refusal(missing).Should().StartWith($"content folder not found: {missing}");
    }

    // Needs a folder the user cannot list: reports inconclusive on Windows, and where the process can list it anyway (root).
    [TestMethod]
    public void AFolderThatCannotBeListedIsNoUsableContentNamingTheReason()
    {
        if (System.OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("a folder cannot be made unreadable through its file mode on Windows");

            return;
        }

        var folder = Directory.CreateTempSubdirectory("open-settlers-tests-unreadable-").FullName;
        try
        {
            File.SetUnixFileMode(folder, UnixFileMode.None);
            try
            {
                Directory.GetFiles(folder);
                Assert.Inconclusive("the process can list a folder with no permissions (running as root)");
            }
            catch (System.UnauthorizedAccessException) { }

            Refusal(folder).Should().StartWith($"cannot read the content folder {folder}: ");
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.Delete(folder);
        }
    }

    [TestMethod]
    public void AFileIsNoUsableContentNamingThePath()
    {
        using var fake = new FakeInstall();

        Refusal(Path.Combine(fake.Root, "Siedler1.exe"))
            .Should()
            .StartWith($"not a folder: {Path.Combine(fake.Root, "Siedler1.exe")}");
    }

    [TestMethod]
    public void AFolderWithNeitherMarkerIsNoUsableContentNamingBoth()
    {
        using var fake = new FakeInstall(withProgram: false);

        Refusal(fake.Root)
            .Should()
            .StartWith($"{fake.Root} holds neither Siedler1.exe nor content.json, so it is no content set");
    }

    [TestMethod]
    [DataRow(Descriptor)]
    [DataRow("not json")]
    public void AFolderWithBothMarkersIsNoUsableContentWhetherOrNotTheDescriptorParses(string descriptor)
    {
        using var fake = new FakeInstall().Put("content.json", System.Text.Encoding.UTF8.GetBytes(descriptor));

        Refusal(fake.Root)
            .Should()
            .StartWith($"{fake.Root} holds both Siedler1.exe and content.json, so it is no usable content");
    }

    [TestMethod]
    public void ADescriptorOfAnotherVersionIsNoUsableContentNamingBothVersions()
    {
        using var fake = new FakeInstall(withProgram: false).Put(
            "content.json",
            "{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"older\"}"u8.ToArray()
        );

        Refusal(fake.Root).Should().Contain("format version 1, and the engine reads version 2");
    }

    [TestMethod]
    public void TheArgumentsOpenTheFolderTheContentFlagNames()
    {
        using var fake = new FakeInstall();

        LaunchInstall
            .TryOpen(LaunchArgs.Parse(["--map", "--content", fake.Root]), out var content, out var problem)
            .Should()
            .BeTrue(because: problem);
        content.Should().BeOfType<ContentSet.HistoryEdition>();
    }

    [TestMethod]
    public void ALaunchProblemIsReportedAndNoFolderIsOpened()
    {
        var opened = LaunchInstall.TryOpen(LaunchArgs.Parse(["--map", "--content"]), out _, out var problem);

        opened.Should().BeFalse();
        problem.Should().Be($"--content needs a value: {LaunchInstall.HowToGive}");
    }
}
