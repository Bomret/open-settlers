using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

// The step-offset table of entry 2 of the graphics archive (docs/rules/settlers.md, "Drawing the walk"): the placement of a
// walking settler reads the dx and dy of each step and nothing else of the entry. The entry of GraphicEntries.Sequences:
// the frame 7 holds the triples (3, 1, 2), (4, -1, 0), (5, 0, 0); the frame 8 holds (0x81, 0, 0).
[TestClass]
public sealed class StepOffsetsTests
{
    [TestMethod]
    public void TheTimeLeftShiftedRightByThreePicksTheStepOfTheFramesSequence()
    {
        var steps = new StepOffsets(GraphicEntries.Sequences());

        steps.At(7, 0).Should().Be(new StepOffset { Dx = 1, Dy = 2 });
        steps.At(7, 7).Should().Be(new StepOffset { Dx = 1, Dy = 2 });
        steps.At(7, 8).Should().Be(new StepOffset { Dx = -1, Dy = 0 });
        steps.At(7, 16).Should().Be(new StepOffset { Dx = 0, Dy = 0 });
    }

    [TestMethod]
    public void ADxAndDyAreSignedBytes()
    {
        var steps = new StepOffsets(GraphicEntries.Sequences());

        steps.At(7, 8)!.Value.Dx.Should().Be(-1);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(9)]
    [DataRow(200)]
    public void AFrameWithNoSequenceHasNoStep(int frame)
    {
        new StepOffsets(GraphicEntries.Sequences()).At(frame, 0).Should().BeNull();
    }

    [TestMethod]
    public void ATimeLeftPastTheEndOfTheEntryHasNoStep()
    {
        new StepOffsets(GraphicEntries.Sequences()).At(8, 8000).Should().BeNull();
    }

    [TestMethod]
    public void AnEntryTooShortForItsTableHasNoStep()
    {
        new StepOffsets([]).At(7, 0).Should().BeNull();
    }

    const string Archive = "loca/SPAD.PA";

    static Install Open(FakeInstall fake)
    {
        Install.TryOpen(fake.Root, out var install, out _).Should().BeTrue();

        return install!;
    }

    [TestMethod]
    public void LoadingReadsEntryTwoOfTheArchive()
    {
        using var fake = new FakeInstall().Put(
            Archive,
            ArchiveBytes.Build(3, new Dictionary<int, byte[]> { [2] = GraphicEntries.Sequences() })
        );

        var steps = StepOffsets.Load(Open(fake));

        steps.At(7, 8).Should().Be(new StepOffset { Dx = -1, Dy = 0 });
    }

    [TestMethod]
    public void AnArchiveWithoutEntryTwoIsRefusedByEntryAndReason()
    {
        using var fake = new FakeInstall().Put(Archive, ArchiveBytes.Build(3));

        var failure = FluentActions
            .Invoking(() => StepOffsets.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("the walk sequences (entry 2) of loca/SPAD.PA is unreadable");
        failure.Message.Should().Contain("the archive has no such entry");
    }

    [TestMethod]
    public void AnArchiveTooShortToHoldEntryTwoIsRefusedByEntry()
    {
        using var fake = new FakeInstall().Put(Archive, ArchiveBytes.Build(2));

        var failure = FluentActions
            .Invoking(() => StepOffsets.Load(Open(fake)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("the walk sequences (entry 2)");
    }

    [TestMethod]
    public void AnEntryThatReachesPastTheArchiveIsRefusedByEntry()
    {
        var bytes = ArchiveBytes.Build(3, new Dictionary<int, byte[]> { [2] = [1, 2, 3, 4] });
        ArchiveBytes.Put(bytes, 2 * 8, 4000);

        var failure = FluentActions
            .Invoking(() => StepOffsets.From(ArchiveFile.Read(bytes)))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("the walk sequences (entry 2) of loca/SPAD.PA is unreadable");
    }
}
