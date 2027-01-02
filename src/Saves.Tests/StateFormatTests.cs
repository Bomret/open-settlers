using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The form of a game state in a save (ADR 0030): it holds everything the state holds.
[TestClass]
public sealed class StateFormatTests
{
    [TestMethod]
    public void AStateReadBackIsTheStateWrittenInEveryFieldOfEveryRecord()
    {
        var tables = ConverterTables.Tables();
        var state = new StateSamples(tables).State();
        using var file = new MemoryStream();

        StateFormat.Write(file, state, tables.Catalog);
        file.Position = 0;
        var read = StateFormat.Read(file, tables.Catalog);

        GameStates.Difference(state, read).Should().BeNull(because: "a field the save leaves out is lost at the load");
    }

    // The JSON reader of .NET 11 loses a required member where a part of a stream ends right behind the null in the record before it. The spaces move the
    // settlers over every place of such an end.
    [TestMethod]
    public void AStateIsReadBackWhereverItsRecordsLieInTheFile()
    {
        var tables = ConverterTables.Tables();
        var carrier = new SettlerState
        {
            Job = new Carrier(),
            Player = 0,
            Frame = 0,
            Timer = 0,
            X = 0,
            Y = 0,
            Stamp = 0,
            Activity = new WalksRoad
            {
                Load = new Load { Good = Good.Plank, Destination = null },
                Heading = new Heading { Value = 1 },
            },
        };
        var state = PlainSaves.State(tables) with { Settlers = [.. Enumerable.Repeat(carrier, 400)] };
        using var file = new MemoryStream();
        StateFormat.Write(file, state, tables.Catalog);
        var whole = file.ToArray();
        var settlers = whole.AsSpan().IndexOf("\"Settlers\":"u8);

        for (var spaces = 0; spaces < 300; spaces++)
        {
            byte[] moved = [.. whole[..settlers], .. Enumerable.Repeat((byte)' ', spaces), .. whole[settlers..]];
            StateFormat
                .Read(new MemoryStream(moved), tables.Catalog)
                .Settlers.Should()
                .HaveCount(400, because: $"the settlers stand behind {spaces} spaces");
        }
    }
}
