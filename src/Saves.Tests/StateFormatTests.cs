using System.IO;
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
}
