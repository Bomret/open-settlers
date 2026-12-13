using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The content descriptor (ContentDescriptor): the content.json that marks a folder as a content set in the content format
// (ADR 0025, INV-0022). It opens the checked-in basic set, and refuses a folder or a descriptor it cannot read with a
// problem that names the folder or the file and the fault.
[TestClass]
public sealed class ContentDescriptorTests
{
    static string BasicFolder() => PythonTool.InRepo("content", "basic");

    [TestMethod]
    public void TheBasicSetOpensWithItsNameAndVersion()
    {
        var opened = ContentDescriptor.TryOpen(BasicFolder(), out var descriptor, out var problem);

        opened.Should().BeTrue(because: problem);
        descriptor!.Name.Should().Be("basic");
        descriptor.Version.Should().Be(1);
    }

    [TestMethod]
    public void AMissingFolderIsRefusedNamingTheFolder()
    {
        using var folder = new TempFolder();
        var missing = Path.Combine(folder.Root, "gone");

        Refusal(missing).Should().Be($"content folder not found: {missing}");
    }

    [TestMethod]
    public void APathThatNamesAFileIsRefusedNamingThePath()
    {
        using var folder = new TempFolder();
        var file = folder.Put("plain.txt", "x");

        Refusal(file).Should().Be($"not a folder: {file}");
    }

    [TestMethod]
    public void AFolderWithNoDescriptorIsRefusedNamingTheFolder()
    {
        using var folder = new TempFolder();

        Refusal(folder.Root).Should().Be($"no content.json in {folder.Root}, so it is not a set in the content format");
    }

    [TestMethod]
    [DataRow("{", "not valid JSON")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"x\" // set\n}", "not valid JSON")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"x\",}", "not valid JSON")]
    [DataRow("[1]", "the root is not an object")]
    [DataRow("{\"version\": 1, \"name\": \"x\"}", "format: missing")]
    [DataRow("{\"format\": \"open-settlers\", \"name\": \"x\"}", "version: missing")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": 1}", "name: missing")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": \"1\", \"name\": \"x\"}", "version: not an integer")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": 1.5, \"name\": \"x\"}", "version: not an integer")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": 3000000000, \"name\": \"x\"}", "version: not an integer")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"\"}", "name: empty")]
    [DataRow("{\"format\": \"open-settlers\", \"version\": 1, \"name\": 7}", "name: not a string")]
    [DataRow("{\"format\": 1, \"version\": 1, \"name\": \"x\"}", "format: not a string")]
    [DataRow(
        "{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"x\", \"name\": \"y\"}",
        "name: duplicate key"
    )]
    [DataRow(
        "{\"format\": \"other\", \"version\": 1, \"name\": \"x\"}",
        "format: \"other\" is not the content format open-settlers"
    )]
    public void ADescriptorItCannotReadIsRefusedNamingTheFileAndTheFault(string text, string fault)
    {
        using var folder = new TempFolder();
        var file = folder.Put(ContentDescriptor.File, text);

        Refusal(folder.Root).Should().StartWith($"{file}: {fault}");
    }

    [TestMethod]
    public void AnUnknownVersionIsRefusedNamingTheVersionFoundAndTheVersionsRead()
    {
        using var folder = new TempFolder();
        var file = folder.Put(
            ContentDescriptor.File,
            "{\"format\": \"open-settlers\", \"version\": 2, \"name\": \"x\"}"
        );

        Refusal(folder.Root)
            .Should()
            .Be($"{file}: version: the content set has format version 2, and the engine reads version 1");
    }

    [TestMethod]
    public void AnUnknownFieldIsIgnored()
    {
        using var folder = new TempFolder();
        folder.Put(
            ContentDescriptor.File,
            "{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"mine\", \"author\": \"me\"}"
        );

        ContentDescriptor.TryOpen(folder.Root, out var descriptor, out var problem).Should().BeTrue(because: problem);
        descriptor!.Name.Should().Be("mine");
    }

    [TestMethod]
    public void ADescriptorInAnotherLetterCaseOpensOnACaseSensitiveFolder()
    {
        using var volume = new CaseSensitiveVolume();
        using var folder = volume
            .NewFolder()
            .Put("Content.JSON", "{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"cased\"}"u8.ToArray());

        ContentDescriptor.TryOpen(folder.Root, out var descriptor, out var problem).Should().BeTrue(because: problem);
        descriptor!.Name.Should().Be("cased");
    }

    [TestMethod]
    public void TheExactSpellingWinsOverAnotherCase()
    {
        using var volume = new CaseSensitiveVolume();
        using var folder = volume
            .NewFolder()
            .Put("CONTENT.json", "{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"upper\"}"u8.ToArray())
            .Put("content.json", "{\"format\": \"open-settlers\", \"version\": 1, \"name\": \"exact\"}"u8.ToArray());

        ContentDescriptor.TryOpen(folder.Root, out var descriptor, out var problem).Should().BeTrue(because: problem);
        descriptor!.Name.Should().Be("exact");
    }

    [TestMethod]
    public void ADescriptorIsPresentWhetherOrNotItParses()
    {
        using var broken = new TempFolder();
        broken.Put(ContentDescriptor.File, "not json");
        using var none = new TempFolder();
        var file = none.Put("plain.txt", "x");

        ContentDescriptor.IsPresent(broken.Root).Should().BeTrue();
        ContentDescriptor.IsPresent(none.Root).Should().BeFalse();
        ContentDescriptor.IsPresent(Path.Combine(none.Root, "gone")).Should().BeFalse();
        ContentDescriptor.IsPresent(file).Should().BeFalse();
    }

    [TestMethod]
    public void ADescriptorInAnotherLetterCaseIsPresent()
    {
        using var volume = new CaseSensitiveVolume();
        using var folder = volume.NewFolder().Put("Content.JSON", "{}"u8.ToArray());

        ContentDescriptor.IsPresent(folder.Root).Should().BeTrue();
    }

    static string Refusal(string folder)
    {
        var opened = ContentDescriptor.TryOpen(folder, out var descriptor, out var problem);

        opened.Should().BeFalse();
        descriptor.Should().BeNull();

        return problem!;
    }

    // A fresh folder in the temp folder, deleted on dispose.
    sealed class TempFolder : IDisposable
    {
        public TempFolder() => Directory.CreateDirectory(Root);

        public string Root { get; } =
            Path.Combine(Path.GetTempPath(), "open-settlers-descriptor-" + Guid.NewGuid().ToString("N"));

        public string Put(string name, string text)
        {
            var path = Path.Combine(Root, name);
            File.WriteAllText(path, text);

            return path;
        }

        public void Dispose() => Directory.Delete(Root, true);
    }
}
