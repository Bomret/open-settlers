using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Formats;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ArchiveFileTests
{
    // The smallest table that holds every alias slot the program fills.
    const int Rows = 3768;

    static Archive Read(int rows, IReadOnlyDictionary<int, byte[]>? payloads = null) =>
        ArchiveFile.Read(ArchiveBytes.Build(rows, payloads));

    [TestMethod]
    public void EntriesAreNumberedFromOneAsTheProgramNumbersTheTableRows()
    {
        var archive = Read(4, new Dictionary<int, byte[]> { [3] = new byte[768] });

        archive.Entries.Select(e => e.Number).ToList().Should().Equal([1, 2, 3]);
        archive.RowCount.Should().Be(4);
        archive[3].Size.Should().Be(768u);
        archive[3].Offset.Should().Be(4u * 8);
    }

    [TestMethod]
    public void AnEntryWithOffsetZeroIsAbsent()
    {
        var archive = Read(4, new Dictionary<int, byte[]> { [2] = [1] });

        archive[1].State.Should().Be(EntryState.Absent);
        archive[2].State.Should().Be(EntryState.Present);
    }

    [TestMethod]
    public void AnEntryDataIsTheBytesAtItsLocation()
    {
        var archive = Read(4, new Dictionary<int, byte[]> { [1] = [7, 8], [3] = [9] });

        archive.Data(archive[1]).ToArray().Should().Equal([7, 8]);
        archive.Data(archive[3]).ToArray().Should().Equal([9]);
    }

    [TestMethod]
    public void AnEmptySlotInACopyRangeShowsAsTheEntryItRepeats()
    {
        var archive = Read(Rows, new Dictionary<int, byte[]> { [1352] = [5, 6] });

        var alias = archive[1363];
        alias.State.Should().Be(EntryState.Alias);
        alias.AliasOf.Should().Be(1352);
        alias.Offset.Should().Be(archive[1352].Offset);
        alias.Size.Should().Be(archive[1352].Size);
        archive.Data(alias).ToArray().Should().Equal([5, 6]);
    }

    [TestMethod]
    [DataRow(1352, 1363, 1368)]
    [DataRow(1602, 1613, 1618)]
    [DataRow(3450, 3451, 3455)]
    [DataRow(3456, 3457, 3461)]
    [DataRow(3732, 3733, 3737)]
    public void EveryDestinationOfACopyRangeRepeatsItsSource(int source, int first, int last)
    {
        var archive = Read(Rows, new Dictionary<int, byte[]> { [source] = [1] });

        for (var slot = first; slot <= last; slot++)
        {
            archive[slot].AliasOf.Should().Be(source, because: $"slot {slot}");
        }
    }

    [TestMethod]
    public void TheThreeSlotsAfterEntry3762RepeatEntries3762To3764OneForOne()
    {
        var archive = Read(
            Rows,
            new Dictionary<int, byte[]>
            {
                [3762] = [1],
                [3763] = [2, 2],
                [3764] = [3, 3, 3],
            }
        );

        archive[3765].AliasOf.Should().Be(3762);
        archive[3766].AliasOf.Should().Be(3763);
        archive[3767].AliasOf.Should().Be(3764);
    }

    [TestMethod]
    public void AnEmptySlotOutsideEveryCopyRangeStaysAbsent()
    {
        var archive = Read(Rows, new Dictionary<int, byte[]> { [1352] = [1], [3762] = [1] });

        archive[1369].State.Should().Be(EntryState.Absent);
        archive[3738].State.Should().Be(EntryState.Absent);
    }

    [TestMethod]
    public void ACopyOfAnAbsentSourceLeavesTheSlotAbsent()
    {
        var archive = Read(Rows);

        archive[1363].State.Should().Be(EntryState.Absent);
        archive[1363].AliasOf.Should().BeNull();
    }

    [TestMethod]
    public void ACopyOverwritesAPresentSlotAsTheProgramDoes()
    {
        var archive = Read(Rows, new Dictionary<int, byte[]> { [1352] = [1], [1363] = [2, 2] });

        archive[1363].State.Should().Be(EntryState.Alias);
        archive[1363].Offset.Should().Be(archive[1352].Offset);
    }

    [TestMethod]
    public void NoCopyChainsBecauseNoSourceIsADestination()
    {
        var archive = Read(
            Rows,
            new Dictionary<int, byte[]>
            {
                [1352] = [1],
                [1363] = [2],
                [3450] = [3],
                [3451] = [4],
            }
        );

        archive
            .Entries.Where(e => e.State == EntryState.Alias)
            .All(e => archive[e.AliasOf!.Value].State == EntryState.Present)
            .Should()
            .BeTrue();
    }

    [TestMethod]
    public void ATableShorterThanTheCopyRangesFillsOnlyTheSlotsItHolds()
    {
        var archive = Read(1400, new Dictionary<int, byte[]> { [1352] = [1] });

        archive[1368].AliasOf.Should().Be(1352);
        archive.Entries.Last().Number.Should().Be(1399);
    }

    [TestMethod]
    public void AFileShorterThanItsHeaderIsCorruptAndTheMessageNamesTheOffset()
    {
        var failure = FluentActions
            .Invoking(() => ArchiveFile.Read([1, 2, 3]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("header");
        failure.Message.Should().Contain("offset 8");
    }

    [TestMethod]
    public void AFileShorterThanItsTableIsCorruptAndTheMessageNamesTheOffset()
    {
        var bytes = ArchiveBytes.Build(10);

        var failure = FluentActions
            .Invoking(() => ArchiveFile.Read(bytes[..40]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("table");
        failure.Message.Should().Contain("offset 80");
    }

    [TestMethod]
    public void AHeaderSizeThatDiffersFromTheFileLengthIsCorrupt()
    {
        var bytes = ArchiveBytes.Build(4, new Dictionary<int, byte[]> { [1] = [1, 2, 3] });
        ArchiveBytes.Put(bytes, 0, (uint)bytes.Length + 5);

        var failure = FluentActions
            .Invoking(() => ArchiveFile.Read(bytes))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain($"{bytes.Length + 5}");
        failure.Message.Should().Contain($"{bytes.Length}");
        failure.Message.Should().Contain("offset 0");
    }

    [TestMethod]
    public void RowZeroIsTheHeaderAndNoEntry()
    {
        var archive = Read(4);

        FluentActions.Invoking(() => archive[0]).Should().ThrowExactly<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => archive[4]).Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void AnEntryPastTheEndOfTheFileFailsOnItsOwnAndNamesTheEntryAndTheOffset()
    {
        var bytes = ArchiveBytes.Build(4, new Dictionary<int, byte[]> { [1] = [1], [2] = [2, 2] });
        ArchiveBytes.Put(bytes, 2 * 8, 500);
        var archive = ArchiveFile.Read(bytes);

        var failure = FluentActions
            .Invoking(() => archive.Data(archive[2]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        failure.Message.Should().Contain("entry 2");
        failure.Message.Should().Contain($"offset {archive[2].Offset}");
        archive.Data(archive[1]).ToArray().Should().Equal([1]);
    }

    // Source: graphics-archives.md, "The header and the table": the row count includes the header's own row, so a
    // table of 0 rows is the 8-byte header alone and a table of 1 row is the header row, with no entry.
    [TestMethod]
    public void ATableOfZeroRowsHoldsNoEntry()
    {
        var bytes = new byte[8];
        ArchiveBytes.Put(bytes, 0, 8);

        var archive = ArchiveFile.Read(bytes);

        archive.RowCount.Should().Be(0);
        archive.Entries.Count.Should().Be(0);
        FluentActions.Invoking(() => archive[1]).Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void ATableOfOneRowHoldsNoEntry()
    {
        var archive = Read(1);

        archive.RowCount.Should().Be(1);
        archive.Entries.Count.Should().Be(0);
        FluentActions.Invoking(() => archive[1]).Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    // Source: graphics-archives.md, "Corrupt archives" (an entry beyond the end of the file is reported on its
    // own with its number) and "Archive_FillAliases" (an alias repeats the size and offset of its source row 1352).
    [TestMethod]
    public void AnAliasWhoseSourceRunsPastTheEndOfTheFileFailsOnItsOwnAndNamesTheAlias()
    {
        var bytes = ArchiveBytes.Build(1364);
        ArchiveBytes.Put(bytes, 1352 * 8, 100);
        ArchiveBytes.Put(bytes, 1352 * 8 + 4, (uint)bytes.Length - 10);
        var archive = ArchiveFile.Read(bytes);

        var failure = FluentActions
            .Invoking(() => archive.Data(archive[1363]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        archive[1363].State.Should().Be(EntryState.Alias);
        failure.Message.Should().Contain("entry 1363");
    }

    [TestMethod]
    public void AnAbsentEntryHasNoDataToRead()
    {
        var archive = Read(4);

        FluentActions.Invoking(() => archive.Data(archive[1])).Should().ThrowExactly<InvalidOperationException>();
    }
}
