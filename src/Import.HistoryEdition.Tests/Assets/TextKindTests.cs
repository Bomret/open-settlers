using System;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Assets;

[TestClass]
public sealed class TextKindTests
{
    static Install Open(FakeInstall fake)
    {
        Install.TryOpen(fake.Root, out var install, out _);

        return install!;
    }

    static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    static FakeInstall Install3(string eng, string ger, string fre) =>
        new FakeInstall()
            .Put("loca/eng.txt", Bytes(eng))
            .Put("loca/ger.txt", Bytes(ger))
            .Put("loca/fre.txt", Bytes(fre));

    [TestMethod]
    public void TheThreeLanguageFilesListInTheProgramsOrderWhetherPresentOrNot()
    {
        using var fake = new FakeInstall();

        var assets = new TextKind().Enumerate(Open(fake)).ToList();

        assets.Select(a => a.File).ToList().Should().Equal(["loca/eng.txt", "loca/ger.txt", "loca/fre.txt"]);
        assets.All(a => a.Kind == "text").Should().BeTrue();
    }

    [TestMethod]
    public void AMissingFileFailsOnLoadAndTheOthersStillLoad()
    {
        using var fake = new FakeInstall()
            .Put("loca/eng.txt", Bytes("ALPHA=\"one\"\r\n"))
            .Put("loca/fre.txt", Bytes("ALPHA=\"un\"\r\n"));

        var assets = new TextKind().Enumerate(Open(fake)).ToList();

        FluentActions.Invoking(() => assets[1].Load()).Should().ThrowExactly<FileNotFoundException>();
        var table = (TextPreview)assets[0].Load();
        table.Languages.ToArray().Should().Equal(["eng", "ger", "fre"]);
        table.Rows.Single().Values.ToArray().Should().Equal(["one", null, "un"]);
    }

    [TestMethod]
    public void AMissingFileFailsWithItsInstallRelativePathAsTheOtherKindsDo()
    {
        using var fake = new FakeInstall().Put("loca/eng.txt", Bytes("ALPHA=\"one\"\r\n"));

        var failure = FluentActions
            .Invoking(() => new TextKind().Enumerate(Open(fake)).ToList()[1].Load())
            .Should()
            .ThrowExactly<FileNotFoundException>()
            .Which;

        failure.Message.Should().Be("the file loca/ger.txt is missing: the install must hold it");
    }

    static bool CanStillRead(string path)
    {
        try
        {
            File.ReadAllBytes(path);

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    [TestMethod]
    [UnsupportedOSPlatform("windows")]
    public void AnUnreadableFileFailsOnLoadAndTheOthersStillLoad()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("File modes do not deny reading on Windows.");
        }

        using var fake = Install3("ALPHA=\"one\"\r\n", "ALPHA=\"eins\"\r\n", "ALPHA=\"un\"\r\n");
        var ger = Path.Combine(fake.Root, "loca/ger.txt");
        File.SetUnixFileMode(ger, UnixFileMode.None);
        try
        {
            if (CanStillRead(ger))
            {
                Assert.Inconclusive("The process reads files whatever their mode (root).");
            }

            var assets = new TextKind().Enumerate(Open(fake)).ToList();

            FluentActions.Invoking(() => assets[1].Load()).Should().ThrowExactly<UnauthorizedAccessException>();
            var table = (TextPreview)assets[0].Load();
            table.Rows.Single().Values.ToArray().Should().Equal(["one", null, "un"]);
        }
        finally
        {
            File.SetUnixFileMode(ger, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [TestMethod]
    public void ThePreviewIsOneTableOfEveryKeyWithAValuePerLanguage()
    {
        using var fake = Install3(
            "ALPHA=\"one\"\r\nBETA=\"two\"\r\n",
            "ALPHA=\"eins\"\r\nBETA=\"zwei\"\r\n",
            "ALPHA=\"un\"\r\nBETA=\"deux\"\r\n"
        );

        var asset = new TextKind().Enumerate(Open(fake)).Last();

        var table = (TextPreview)asset.Load();
        table.Rows.Select(r => r.Key).ToArray().Should().Equal(["ALPHA", "BETA"]);
        table.Rows[1].Values.ToArray().Should().Equal(["two", "zwei", "deux"]);
    }

    [TestMethod]
    public void AKeyOneLanguageLacksShowsAnEmptyCellAndKeysKeepFirstAppearanceOrder()
    {
        using var fake = Install3(
            "ALPHA=\"one\"\r\n",
            "ALPHA=\"eins\"\r\nGAMMA=\"drei\"\r\n",
            "BETA=\"deux\"\r\nALPHA=\"un\"\r\n"
        );

        var table = (TextPreview)new TextKind().Enumerate(Open(fake)).First().Load();

        table.Rows.Select(r => r.Key).ToArray().Should().Equal(["ALPHA", "GAMMA", "BETA"]);
        table.Rows[0].Values.ToArray().Should().Equal(["one", "eins", "un"]);
        table.Rows[1].Values.ToArray().Should().Equal([null, "drei", null]);
        table.Rows[2].Values.ToArray().Should().Equal([null, null, "deux"]);
    }

    [TestMethod]
    public void SpacesInsideAValueSurviveToTheTable()
    {
        using var fake = Install3("ALPHA=\"  one  \"\r\n", "ALPHA=\"   \"\r\n", "ALPHA=\"\"\r\n");

        var table = (TextPreview)new TextKind().Enumerate(Open(fake)).First().Load();

        table.Rows.Single().Values.ToArray().Should().Equal(["  one  ", "   ", ""]);
    }

    [TestMethod]
    public void ARejectedLineFailsOnlyItsOwnFileWithFileLineAndReasonAndTheTableStillShowsTheOthers()
    {
        using var fake = Install3(
            "ALPHA=\"one\"\r\nBETA=\"two\"\r\n",
            "ALPHA=\"eins\"\r\nno equals sign\r\nBETA=\"zwei\"\r\n",
            "ALPHA=\"un\"\r\n"
        );

        var assets = new TextKind().Enumerate(Open(fake)).ToList();

        var failure = FluentActions
            .Invoking(() => assets[1].Load())
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        failure.Message.Should().Contain("line 2");
        failure.Message.Should().Contain("'='");
        var table = (TextPreview)assets[0].Load();
        table.Rows[1].Values.ToArray().Should().Equal(["two", "zwei", null]);
        assets[2].Load().Should().BeAssignableTo<TextPreview>();
    }

    [TestMethod]
    public void TheTextKindRegistersItselfThroughDiscover()
    {
        AssetKind.Discover().Any(k => k is TextKind).Should().BeTrue();
    }
}
