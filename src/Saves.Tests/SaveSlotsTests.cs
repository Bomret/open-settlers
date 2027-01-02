using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The ten save slots: what a save gives back, and what is refused. Each test has a folder of its own.
[TestClass]
public sealed class SaveSlotsTests : IDisposable
{
    static readonly RuleTables Tables = ConverterTables.Tables();

    readonly string _folder = Directory.CreateTempSubdirectory("save-slots").FullName;

    SaveSlots Slots => new(Path.Combine(_folder, "saves"));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DataRow("a game")]
    [DataRow("")]
    [DataRow("  Größe \"8\" \\ / : * ? < > | \r\n\t\0 \uD83C\uDFF0 \u05D0\u05D1 slot-01.save ../../ \u202E")]
    public void ASaveIsReadBackFromItsSlotWithItsName(string name)
    {
        var save = PlainSaves.Save(Tables, name);

        Slots.Write(7, save, Tables).Should().BeNull();
        Slots.TryRead(7, Tables, out var read, out var problem);

        problem.Should().BeNull();
        read!.Name.Should().Be(name);
        read.WorldNumber.Should().Be(save.WorldNumber);
        GameStates.Difference(save.State, read.State).Should().BeNull();
    }

    // Each byte of a whole save in turn, its version and its name included, and each length up to the whole.
    [TestMethod]
    public void AFileWithAnyByteChangedOrCutAnywhereIsRefusedWithTheMessageThatSaysWhich()
    {
        Slots.Write(3, PlainSaves.Save(Tables), Tables);
        var whole = File.ReadAllBytes(FileOf(3));

        foreach (var at in Enumerable.Range(0, whole.Length))
        {
            byte[] changed = [.. whole];
            changed[at] ^= 0x10;
            Refusal(changed).Should().StartWith("The save in slot 3 is damaged", because: $"the byte {at} changed");
            Refusal(whole[..at]).Should().StartWith("The save in slot 3 is cut short", because: $"{at} bytes are left");
        }

        Refusal([.. whole, 0]).Should().StartWith("The save in slot 3 is damaged");
        Refusal("no save at all"u8.ToArray()).Should().StartWith("The save in slot 3 is damaged");
    }

    [TestMethod]
    public void AFileOfAnotherFormatVersionIsRefusedWithBothVersions()
    {
        Slots.Write(3, PlainSaves.Save(Tables), Tables);
        Envelope.TryUnwrap(File.ReadAllBytes(FileOf(3)), out var content, out _);

        Refusal(Envelope.Wrapped(content, Envelope.Version + 1))
            .Should()
            .Be("The save in slot 3 has the format version 2, and this engine reads version 1.");
        // A content that only the other version can read.
        Refusal(Envelope.Wrapped([1, 2, 3], version: 0))
            .Should()
            .Be("The save in slot 3 has the format version 0, and this engine reads version 1.");
    }

    [TestMethod]
    public void AWriteThatFailsSaysSoAndTheSlotKeepsItsEarlierSave()
    {
        Slots.Write(3, PlainSaves.Save(Tables, "the earlier game"), Tables);
        // A folder in the place of the new file: no system writes a file there.
        var blocked = Directory.CreateDirectory(FileOf(3) + ".new");

        Slots
            .Write(3, PlainSaves.Save(Tables, "the later game"), Tables)
            .Should()
            .StartWith("The game was not saved to slot 3: ");
        Slots.TryRead(3, Tables, out var kept, out _);
        kept!.Name.Should().Be("the earlier game");

        blocked.Delete();
        Slots.Write(3, PlainSaves.Save(Tables, "the later game"), Tables).Should().BeNull();
        Slots.TryRead(3, Tables, out var replaced, out _);
        replaced!.Name.Should().Be("the later game");
        Directory.GetFileSystemEntries(Path.Combine(_folder, "saves")).Should().Equal(FileOf(3));
    }

    // No load would take the save, so the person learns it while the game still runs.
    [TestMethod]
    public void ASaveThatNoLoadTakesIsNotWrittenAndTheSlotKeepsItsEarlierSave()
    {
        Slots.Write(3, PlainSaves.Save(Tables, "the earlier game"), Tables);
        var later = PlainSaves.Save(Tables, "the later game");

        Slots
            .Write(3, later with { State = later.State with { PassScanCursor = -1 } }, Tables)
            .Should()
            .Be(
                "The game was not saved to slot 3: no load would take it, because it is damaged: it holds no state of a game (GameState.PassScanCursor is -1)."
            );

        Slots.TryRead(3, Tables, out var kept, out _);
        kept!.Name.Should().Be("the earlier game");
    }

    [TestMethod]
    public void TheListHoldsTheTenSlotsWithTheirNamesAndTheEmptyAndTheBrokenOnes()
    {
        Slots.List().Should().Equal(Enumerable.Range(1, 10).Select(number => new SaveSlot { Number = number }));
        Slots.List().Should().OnlyContain(slot => slot.IsEmpty);
        Directory.Exists(Path.Combine(_folder, "saves")).Should().BeFalse(because: "a list creates nothing");

        Slots.Write(2, PlainSaves.Save(Tables, "a \u202E name\n"), Tables);
        Slots.Write(10, PlainSaves.Save(Tables), Tables);
        File.WriteAllBytes(FileOf(10), File.ReadAllBytes(FileOf(10))[..^1]);

        var slots = Slots.List();
        slots[1].Should().Be(new SaveSlot { Number = 2, Name = "a \u202E name\n" });
        slots[9].Name.Should().BeNull();
        slots[9].Problem.Should().StartWith("The save in slot 10 is cut short");
        slots.Where(slot => slot.IsEmpty).Select(slot => slot.Number).Should().Equal(1, 3, 4, 5, 6, 7, 8, 9);
    }

    [TestMethod]
    public void AnEmptySlotIsRefusedAsEmptyAndAnotherNumberIsNoSlot()
    {
        Slots.TryRead(4, Tables, out var save, out var problem).Should().BeFalse();

        save.Should().BeNull();
        problem.Should().Be("The save slot 4 is empty.");
        Slots.Invoking(slots => slots.TryRead(0, Tables, out _, out _)).Should().Throw<ArgumentOutOfRangeException>();
        Slots.Invoking(slots => slots.TryRead(11, Tables, out _, out _)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void ASaveGoesToTheFirstEmptySlotAndToNoneWhereAllHoldASave()
    {
        Slots.Write(1, PlainSaves.Save(Tables, "the first"), Tables);
        // A broken save is a person's file too.
        File.WriteAllText(FileOf(3), "broken");

        foreach (var expected in (int[])[2, 4, 5, 6, 7, 8, 9, 10])
        {
            Slots
                .WriteToEmpty(Save.Of("1234567812345678", PlainSaves.State(Tables, 45000)), Tables)
                .Should()
                .Be($"Saved to slot {expected}: 1234567812345678, {GameTime.Of(45000)}.");
        }

        var files = Directory
            .GetFiles(Path.Combine(_folder, "saves"))
            .Order()
            .ToDictionary(file => file, File.ReadAllBytes);
        files.Should().HaveCount(10);

        Slots
            .WriteToEmpty(PlainSaves.Save(Tables, "one too many"), Tables)
            .Should()
            .Be("The game was not saved: none of the 10 save slots is empty.");
        Directory.GetFiles(Path.Combine(_folder, "saves")).Order().Should().Equal(files.Keys);
        files.Should().OnlyContain(file => File.ReadAllBytes(file.Key).SequenceEqual(file.Value));
    }

    [TestMethod]
    public void ASaveToAnEmptySlotThatFailsSaysSo()
    {
        // A file in the place of the folder.
        File.WriteAllText(Path.Combine(_folder, "saves"), "");

        Slots.WriteToEmpty(PlainSaves.Save(Tables), Tables).Should().StartWith("The game was not saved to slot 1: ");
    }

    string FileOf(int slot) => Path.Combine(_folder, "saves", $"slot-{slot:00}.save");

    // What the slot 3 says of a file with these bytes.
    string? Refusal(byte[] bytes)
    {
        File.WriteAllBytes(FileOf(3), bytes);
        Slots.TryRead(3, Tables, out var save, out var problem).Should().BeFalse();
        save.Should().BeNull();

        return problem;
    }
}
