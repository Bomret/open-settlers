using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The lines of settler-draws.txt are the output of the emulator verb draw (tools/GhidraDump/emulate.py, EmulateDraw.java,
// ADR 0008): the settler draw path of the original's main loop run after the passes of a game, once for each pass of its
// windows (RecordedDraws reads them). DrawReplay holds the comparison with the History Edition's figure tables: the picks must be
// the sprites the original blitted for each settler.
[TestClass]
public sealed class SettlerDrawTests
{
    const string Fixture = "settler-draws.txt";

    // The build the recordings came from: the sha256 of the first "install=" line of the fixture (every recording must
    // name the same one).
    static readonly string ReferenceSha256 = RecordedDraws.ReferenceSha256(Fixture);

    // The recordings of the boatman (the draw verb with waiting@, which also runs the tile pass's waiting records).
    const string BoatmanFixture = "boatman-draws.txt";

    public static IEnumerable<object[]> BoatmanScenarios =>
        RecordedDraws.Load(BoatmanFixture).Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> Scenarios =>
        RecordedDraws.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    [TestMethod]
    public void EveryRecordingNamesTheReferenceInstallItCameFrom()
    {
        foreach (var scenario in RecordedDraws.Load(Fixture))
        {
            var install = scenario.Header.Single(line => line.StartsWith("install=", StringComparison.Ordinal));
            install.Should().Contain("History Edition", because: scenario.Name);
            install.Should().Contain($"sha256={ReferenceSha256}", because: scenario.Name);
        }
    }

    // draw:WINDOWS:CX,CY:VERB:N:SEED:...; the map size is the part after the verb.
    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    [TestCategory(Needs.Install)]
    public void TheEnginesDrawsAreTheOriginalsPassForPass(string name) => DrawReplay.Check(Fixture, name, 4);

    [TestMethod]
    [DynamicData(nameof(BoatmanScenarios))]
    [TestCategory(Needs.Install)]
    public void TheEnginesDrawsOfABoatmanAreTheOriginalsPassForPass(string name) =>
        DrawReplay.Check(BoatmanFixture, name, 4, onlyRecorded: true);

    // The stand-in the replay leaves out (ADR 0026): at a lake's edge the original draws the waiting boatman as a waiting
    // carrier, in the figure rows 0 and 0x88, and the engine draws the empty boat it draws on a node with the lake mark.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void AtALakesEdgeTheOriginalDrawsAWaitingBoatmanOnFootAndTheEngineInHisBoat()
    {
        // The boatman's slot in the games of these recordings; a carrier waits in them too.
        const int Boatman = 3;
        RecordedPass Waits(string name, bool lakeMark) =>
            RecordedDraws
                .Load(BoatmanFixture)
                .Single(candidate => candidate.Name == name)
                .Passes.First(pass =>
                    pass.Waiting.TryGetValue(Boatman, out var flags)
                    && ((flags & WaitingNodes.LakeMark) != 0) == lakeMark
                );

        var waits = Waits("lake-edge", lakeMark: false);
        var atTheEdge = waits.Records.Single(record => record.Slot == Boatman).Sprites[0];
        var marked = Waits("handing-over", lakeMark: true);
        var inHisBoat = marked.Records.Single(record => record.Slot == Boatman).Sprites[0];

        atTheEdge.Entry.Should().NotBe(inHisBoat.Entry);

        var install = TestProgram.OpenInstall();
        var sequences = ArchiveFile.Read(install.ReadAll(TerrainGraphics.ArchiveFile));
        var tables = SettlerFigureTables.From(TestProgram.Tables(), sequences.Data(sequences[2]).ToArray());
        var term = SettlerTables.WaitingBoatman(waits.Waiting[Boatman]);

        tables.Pick(term)!.Value.Entry.Should().Be(inHisBoat.Entry);
    }
}
