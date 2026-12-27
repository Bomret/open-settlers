using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The replay of a recording of the emulator verb draw (tools/GhidraDump/emulate.py, EmulateDraw.java, ADR 0008) against the History
// Edition's figure tables, shared by the classes of the recordings (SettlerDrawTests, FightDrawTests). The picks of the tables, given the
// settlers' bytes, the clock, and the headers of the figures, must be the sprites the original blitted for each settler: the entry, the
// colour index, and, for the second figure, the shift its figure's header gives, seen as the sprite's position relative to the
// settler's first sprite. The placement of the terms (rows, order, absolute positions) is not checked here: the map view owns it, and
// src/Launch.Tests compares it with the same file through public types.
static class DrawReplay
{
    // The header bytes 0 and 1 of each figure entry that reads: the shift of its second figure (0x4066d2, 0x4066e4).
    static Dictionary<int, (int X, int Y)> Shifts(Install install)
    {
        var archive = ArchiveFile.Read(install.ReadAll(TerrainGraphics.ArchiveFile));
        var shifts = new Dictionary<int, (int X, int Y)>();
        for (
            var entry = SettlerFigureTables.FigureBase;
            entry < SettlerFigureTables.OverlayBase && entry < archive.RowCount;
            entry++
        )
        {
            if (archive[entry].State == EntryState.Absent)
            {
                continue;
            }

            try
            {
                var header = SpriteFile.Read(archive.Data(archive[entry])).Header;
                shifts[entry] = (header.First, header.Second);
            }
            catch (InvalidDataException)
            {
                // An entry that is no sprite shifts nothing.
            }
        }

        return shifts;
    }

    static string Describe(IEnumerable<RecordedSprite> sprites) => string.Join(" ", sprites);

    // A boatman on a node without the lake mark is a waiting carrier in the original and in his boat in the engine.
    static bool BoatDiffers(Job job, byte flags) => job is Boatman && (flags & WaitingNodes.LakeMark) == 0;

    /// <summary>
    /// Replays the scenario <paramref name="name"/> of <paramref name="fixture"/>. <paramref name="sizeAt"/> is the index of the map size
    /// among the colon-separated parts of the scenario's command (draw:WINDOWS:CX,CY:VERB:...). With
    /// <paramref name="onlyRecorded"/> a settler outside the view that the pass holds no record of is left out, for a recording
    /// whose settlers leave the view, where the original draws nothing.
    /// </summary>
    public static void Check(string fixture, string name, int sizeAt, bool onlyRecorded = false)
    {
        var referenceSha256 = RecordedDraws.ReferenceSha256(fixture);
        var scenario = RecordedDraws.Load(fixture).Single(candidate => candidate.Name == name);
        var install = TestProgram.OpenInstall();
        if (
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(install.ReadAll(Install.Program)))
            != referenceSha256.ToUpperInvariant()
        )
        {
            Assert.Inconclusive(
                "The recordings come from the History Edition's Siedler1.exe (ADR 0004); this install holds another build."
            );
        }

        var tables = TestProgram.Tables();
        var archive = ArchiveFile.Read(install.ReadAll(TerrainGraphics.ArchiveFile));
        var sequences = archive.Data(archive[2]).ToArray();
        var figureTables = SettlerFigureTables.From(tables, sequences);
        var steps = new StepOffsets(sequences);
        var source = HistoryEditionSource.Load(install, tables);
        var shifts = Shifts(install);
        var parts = scenario.Command.Split(':');
        MapSize.TryFromValue(int.Parse(parts[sizeAt], CultureInfo.InvariantCulture), out var size, out _);
        var map = new Map(size!);
        var width = map.Size.Width;

        var known = new SortedDictionary<int, byte[]>();
        foreach (var pass in scenario.Passes)
        {
            foreach (var (slot, (bytes, _)) in pass.Changed)
            {
                known[slot] = bytes;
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
                foreach (var (slot, bytes) in state)
                {
                    var settler = RecordedDraws.FromBytes(bytes, width);
                    // The tile pass draws the carriers and boatmen that wait off their node (states 0x42 to 0x45): only a
                    // command with waiting@ runs it, and gives the node's flag byte. They are left out otherwise. So is a
                    // boatman on a node without the lake mark, where the engine differs (stand-in, ADR 0026).
                    if (settler.Job is Carrier or Boatman && settler.Activity is WaitsOffRoad)
                    {
                        if (!pass.Waiting.TryGetValue(slot, out var flags) || BoatDiffers(settler.Job, flags))
                        {
                            continue;
                        }

                        WaitingNodes.Mark(map, settler, flags);
                    }

                    var terms = SettlerTerms.Of(steps, map, [settler], pass.Clock);
                    var picks = SettlerTerms.Picks(figureTables, terms);

                    // The view draws a sprite from the images the source gives: a pick with no image is a failure here, where
                    // the view would draw nothing for it.
                    var unloaded = terms
                        .Where(term => figureTables.Pick(term) is not null && source.Draw(term)?.Image is null)
                        .Select(term => figureTables.Pick(term)!.Value)
                        .ToList();
                    unloaded
                        .Should()
                        .BeEmpty(
                            because: $"{where}: the engine draws sprites the source has no image for: {string.Join(" ", unloaded.Select(pick => $"{pick.Entry}/{pick.Colour}"))}"
                        );

                    var original = pass.Records.SingleOrDefault(record => record.Slot == slot)?.Sprites ?? [];
                    if (
                        onlyRecorded
                        && original.Count == 0
                        && !RecordedDraws.InView(scenario, settler, map.Size, tables.Figures.FrameRows.AsSpan())
                    )
                    {
                        continue;
                    }

                    // A knight that stood in the stub of a fight takes up the step through its door in the other knight's turn, after its own
                    // turn of that pass has passed: the original's view pass draws nothing for it until the next pass (fight-draws.txt). The
                    // engine's passes run each settler's turn once, so it has no such gap; the settler is left out for that one pass.
                    if (
                        original.Count == 0
                        && bytes[10] == 4
                        && pass.Number != scenario.Passes[0].Number
                        && pass.Changed.ContainsKey(slot)
                        && !pass.Held.ContainsKey(slot)
                    )
                    {
                        continue;
                    }

                    var describe =
                        $"{where} settler {slot} (state {bytes[10]:X}, frame {bytes[1]:X}): the original draws "
                        + $"{(original.Count == 0 ? "nothing" : Describe(original))}, the engine picks "
                        + $"{(picks.Count == 0 ? "nothing" : string.Join(" ", picks.Select(pick => $"{pick.Entry}/{pick.Colour}")))}";
                    picks
                        .Select(pick => (pick.Entry, pick.Colour))
                        .ToArray()
                        .Should()
                        .Equal(original.Select(sprite => (sprite.Entry, sprite.Colour)).ToArray(), because: describe);

                    // Each sprite hangs from the first one's position by the offsets of its pick and the shift of its figure.
                    if (picks.Count > 0)
                    {
                        var first = SettlerFigureShift.Of(picks[0], shifts);
                        for (var i = 1; i < picks.Count; i++)
                        {
                            var shift = SettlerFigureShift.Of(picks[i], shifts);
                            ((original[i].X - original[0].X, original[i].Y - original[0].Y))
                                .Should()
                                .Be(
                                    (
                                        picks[i].Dx + shift.X - picks[0].Dx - first.X,
                                        picks[i].Dy + shift.Y - picks[0].Dy - first.Y
                                    ),
                                    because: describe
                                );
                        }
                    }
                }
            }
        }
    }
}
