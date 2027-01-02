using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// INV-0001: a person can hand a save on, so it holds no bytes of the install the game ran on. The test reads the program and the .PA archives, which hold
// the rules and the graphics. It does not read the install's other files, such as the sounds and the texts.
[TestClass]
public sealed class SavedBytesTests
{
    // Long enough that a name both hold, such as a word, is no finding.
    const int Length = 24;

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ASaveOfAGameOnTheInstallHoldsNoRunOfBytesOfTheProgramOrTheArchives()
    {
        var install = Directory
            .EnumerateFiles(TestProgram.InstallRoot(), "*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file).ToUpperInvariant() is ".EXE" or ".PA")
            .Select(File.ReadAllBytes)
            .ToArray();
        var tables = ComputerOpponentLayoutTests.HistoryEdition();
        var game = ComputerOpponentLayoutTests.Started(
            tables,
            Layout.ReadFile(Path.Combine(LayoutFiles.Folder(), "computer-opponent.jsonc"))
        );
        while (game.TickCount < 2000)
        {
            game.Tick();
        }

        var folder = Directory.CreateTempSubdirectory("saved-bytes").FullName;
        try
        {
            new SaveSlots(folder).Write(1, Save.Of("1234567812345678", game.State()), tables).Should().BeNull();
            var file = File.ReadAllBytes(Path.Combine(folder, "slot-01.save"));
            var state = DamagedSaveTests.Opened(file, out _);
            byte[][] saved = [file, JsonSerializer.SerializeToUtf8Bytes(state), .. PackedValues(state)];

            install.Should().HaveCountGreaterThan(1);
            saved.Should().HaveCountGreaterThan(2, because: "the nodes and the statistics are packed");
            SharedRun(saved, install).Should().BeNull();
            SharedRun(
                    [
                        [.. saved[1], .. install[0].AsSpan(0x1000, Length)],
                    ],
                    install
                )
                .Should()
                .NotBeNull();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // A run of bytes that stands in both, or null. Runs of few different bytes, such as zeros, are in every file.
    static string? SharedRun(byte[][] saved, byte[][] install)
    {
        var runs = new HashSet<(ulong, ulong, ulong)>();
        foreach (var bytes in saved)
        {
            for (var at = 0; at + Length <= bytes.Length; at++)
            {
                runs.Add(Run(bytes, at));
            }
        }

        foreach (var bytes in install)
        {
            for (var at = 0; at + Length <= bytes.Length; at++)
            {
                if (runs.Contains(Run(bytes, at)) && bytes[at..(at + Length)].Distinct().Count() > 6)
                {
                    return Convert.ToHexString(bytes, at, Length);
                }
            }
        }

        return null;
    }

    static (ulong, ulong, ulong) Run(byte[] bytes, int at) =>
        (BitConverter.ToUInt64(bytes, at), BitConverter.ToUInt64(bytes, at + 8), BitConverter.ToUInt64(bytes, at + 16));

    // The values the state holds as packed bytes, unpacked.
    static IEnumerable<byte[]> PackedValues(JsonNode? node) =>
        node switch
        {
            JsonObject record => record.SelectMany(member => PackedValues(member.Value)),
            JsonArray entries => entries.SelectMany(PackedValues),
            JsonValue value
                when value.GetValueKind() == JsonValueKind.String && value.GetValue<string>().Length > 300 =>
            [
                Convert.FromBase64String(value.GetValue<string>()),
            ],
            _ => [],
        };
}
