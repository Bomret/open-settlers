using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

// The end-to-end check of the settlers' draws against settler-draws.txt (the output of the emulator verb draw, ADR 0008;
// RecordedDraws reads it; the file lives in src/Import.HistoryEdition.Tests, which checks the picks of each term against it):
// the map view's SettlerFigures over the install's StepOffsets and figure tables makes the terms of the recorded settlers, and the
// History Edition source answers each term with an image or none. Through public types only, the terms the source draws must be
// the sprites the original drew, in the order it drew them: one run of terms for each of its records, the part of each sprite (the
// overlay is the one with a palette index), and the position of the figure and of the overlay. The entry numbers and the second
// figure's shift are the picks' (INV-0010 keeps them out of the terms), checked in src/Import.HistoryEdition.Tests.
[TestClass]
public sealed class SettlerDrawTests
{
    const string Fixture = "settler-draws.txt";

    // 0x44ffe7 moves a record's position by 0x10 and 8 before the blit.
    const int OffsetX = 0x10;
    const int OffsetY = 8;

    // The recordings of knights in a fight (the emulator verb draw with the verb fight); its command names the map size one part later.
    const string FightFixture = "fight-draws.txt";

    // The recordings of the boatman (the draw verb with waiting@, which also runs the tile pass's waiting records).
    const string BoatmanFixture = "boatman-draws.txt";

    public static IEnumerable<object[]> BoatmanScenarios =>
        RecordedDraws.Load(BoatmanFixture).Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> Scenarios =>
        RecordedDraws.Load(Fixture).Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> FightScenarios =>
        RecordedDraws.Load(FightFixture).Select(scenario => new object[] { scenario.Name });

    static string Describe(IEnumerable<RecordedSprite> sprites) => string.Join(" ", sprites);

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    [TestCategory(Needs.Install)]
    public void TheEnginesDrawsAreTheOriginalsPassForPass(string name) => Replay(Fixture, name, 4);

    [TestMethod]
    [DynamicData(nameof(FightScenarios))]
    [TestCategory(Needs.Install)]
    public void TheEnginesDrawsOfAFightAreTheOriginalsPassForPass(string name) => Replay(FightFixture, name, 5);

    [TestMethod]
    [DynamicData(nameof(BoatmanScenarios))]
    [TestCategory(Needs.Install)]
    public void TheEnginesDrawsOfABoatmanAreTheOriginalsPassForPass(string name) =>
        Replay(BoatmanFixture, name, 4, onlyRecorded: true);

    // draw:WINDOWS:CX,CY:VERB:...: the map size stands at the part sizeAt, the seed after it.
    // With onlyRecorded a settler outside the view that the pass holds no record of is left out: the boatman's recordings follow
    // him and others past the view's edge, where the original draws nothing.
    static void Replay(string fixture, string name, int sizeAt, bool onlyRecorded = false)
    {
        var referenceSha256 = RecordedDraws.ReferenceSha256(fixture);
        var scenario = RecordedDraws.Load(fixture).Single(candidate => candidate.Name == name);
        var install = TestProgram.OpenInstall();
        var program = Directory
            .EnumerateFiles(Environment.GetEnvironmentVariable("SIEDLER_DIR")!)
            .First(file => string.Equals(Path.GetFileName(file), Install.Program, StringComparison.OrdinalIgnoreCase));
        if (
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(program)))
            != referenceSha256.ToUpperInvariant()
        )
        {
            Assert.Inconclusive(
                "The recordings come from the History Edition's Siedler1.exe (ADR 0004); this install holds another build."
            );
        }

        var tables = TestProgram.Tables();
        var figures = new SettlerFigures(StepOffsets.Load(install), tables.Figures);
        var source = HistoryEditionSource.Load(install, tables);
        var parts = scenario.Command.Split(':');
        MapSize.TryFromValue(int.Parse(parts[sizeAt], CultureInfo.InvariantCulture), out var size, out _);
        var seed = parts[sizeAt + 1].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var map = MapGenerator.Generate(
            tables,
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var width = map.Size.Width;

        var known = new SortedDictionary<int, byte[]>();
        foreach (var pass in scenario.Passes)
        {
            foreach (var (slot, (bytes, height)) in pass.Changed)
            {
                known[slot] = bytes;
                var settler = RecordedDraws.FromBytes(bytes, width);
                // The fixture holds the original's height byte: the height in its low 5 bits.
                map.At(settler.X, settler.Y).Height = height & Node.MaxHeight;
            }

            // The settlers as the original's view pass left them, which it drew.
            Check($"{name}: pass {pass.Number}", known);

            // The settlers as they stood before that pass gave them a turn, where the turn only ran the timer down by the
            // clock units since the stamp and set the stamp to the clock: the engine, whose settlers are not given a turn
            // for the view, takes the time left from the clock.
            var before = new SortedDictionary<int, byte[]>(known);
            foreach (var (slot, (timer, stamp)) in pass.Held)
            {
                var ranDown = (ushort)(timer - ClockUnits.Since(pass.Clock, stamp));
                if (
                    BitConverter.ToUInt16(known[slot], 2) == ranDown
                    && BitConverter.ToUInt16(known[slot], 8) == pass.Clock
                )
                {
                    var bytes = (byte[])known[slot].Clone();
                    BitConverter.GetBytes(timer).CopyTo(bytes, 2);
                    BitConverter.GetBytes(stamp).CopyTo(bytes, 8);
                    before[slot] = bytes;
                }
            }

            Check($"{name}: pass {pass.Number}, before the view's turn", before);

            void Check(string where, SortedDictionary<int, byte[]> state)
            {
                // A knight that stood in the stub of a fight takes up the step through its door in the other knight's turn, after its own
                // turn of that pass has passed: the original's view pass draws nothing for it until the next pass (fight-draws.txt). The
                // engine's passes run each settler's turn once, so it has no such gap; the settler is left out for that one pass.
                var settlers = state
                    .Where(pair =>
                        !(
                            pair.Value[10] == 4
                            && pass.Number != scenario.Passes[0].Number
                            && pass.Changed.ContainsKey(pair.Key)
                            && !pass.Held.ContainsKey(pair.Key)
                            && pass.Records.All(record => record.Slot != pair.Key)
                        )
                    )
                    .ToDictionary(pair => pair.Key, pair => RecordedDraws.FromBytes(pair.Value, width));
                // The tile pass draws the carriers and boatmen that wait off their node (states 0x42 to 0x45): only a command
                // with waiting@ runs it, and gives the node's flag byte. They are left out otherwise. So is a boatman on a node
                // without the lake mark, where the engine differs (stand-in, ADR 0026), with its record.
                var drawing = new List<Settler>();
                var differing = new HashSet<int>();
                foreach (var slot in state.Keys)
                {
                    if (
                        !settlers.TryGetValue(slot, out var settler)
                        || (
                            onlyRecorded
                            && pass.Records.All(record => record.Slot != slot)
                            && !RecordedDraws.InView(scenario, settler, map.Size, tables.Figures.FrameRows.AsSpan())
                        )
                    )
                    {
                        continue;
                    }

                    if (settler.Job is Carrier or Boatman && settler.Activity is WaitsOffRoad)
                    {
                        if (!pass.Waiting.TryGetValue(slot, out var flags))
                        {
                            continue;
                        }

                        if (settler.Job is Boatman && (flags & WaitingNodes.LakeMark) == 0)
                        {
                            differing.Add(slot);
                            continue;
                        }

                        WaitingNodes.Mark(map, settler, flags);
                    }

                    drawing.Add(settler);
                }

                var records = pass.Records.Where(record => !differing.Contains(record.Slot)).ToList();

                // Each settler is three terms; the ones the source draws an image for, in the order of the terms, are one run
                // for each settler the source draws at all.
                var runs = figures
                    .Draws(map, drawing, pass.Clock)
                    .Chunk(3)
                    .Select(chunk => chunk.Where(term => source.Draw(term)?.Image is not null).ToArray())
                    .Where(run => run.Length > 0)
                    .ToList();

                runs.Should()
                    .HaveCount(
                        records.Count,
                        because: $"{where}: the engine draws {runs.Count} settlers, the original {records.Count} "
                            + $"(settlers {string.Join(",", state.Keys)})"
                    );
                for (var i = 0; i < runs.Count; i++)
                {
                    var record = records[i];
                    var run = runs[i];
                    var bytes = state[record.Slot];
                    var described =
                        $"{where} settler {record.Slot} (state {bytes[10]:X}, frame {bytes[1]:X}): "
                        + $"the original draws {Describe(record.Sprites)}";

                    run.All(term => term.Frame == bytes[1] && term.Job == Job.Of((bytes[0] >> 2) & 0x1f))
                        .Should()
                        .BeTrue(because: $"{described}, the engine's terms are another settler's");
                    // The overlay is the sprite with a palette index; the figure comes first and the second figure last.
                    var expected = record
                        .Sprites.Select(
                            (sprite, index) =>
                                sprite.Colour >= 0 ? SettlerPart.Overlay
                                : index == 0 ? SettlerPart.Figure
                                : SettlerPart.SecondFigure
                        )
                        .ToArray();
                    run.Select(term => term.Part).ToArray().Should().Equal(expected, because: described);
                    // A waiting carrier's image carries the offsets of its node's road directions, which its term does not.
                    var (dx, dy) = run[0].Node is { LakeMark: false } node
                        ? (
                            tables.Figures.IdleOffsets[2 * node.Roads.Bits],
                            tables.Figures.IdleOffsets[2 * node.Roads.Bits + 1]
                        )
                        : ((sbyte)0, (sbyte)0);
                    for (var j = 0; j < run.Length; j++)
                    {
                        if (run[j].Part != SettlerPart.SecondFigure)
                        {
                            ((run[j].X + OffsetX + dx, run[j].Y + OffsetY + dy))
                                .Should()
                                .Be(
                                    (record.Sprites[j].X, record.Sprites[j].Y),
                                    because: $"{described}, the position of the {run[j].Part}"
                                );
                        }
                    }
                }
            }
        }
    }
}
