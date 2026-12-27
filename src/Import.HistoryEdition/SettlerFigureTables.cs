using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// What the figure tables pick for one term of a settler: the sprite entry, the palette index its fill takes (-1 for a
/// sprite drawn as it is), the entry of the figure whose header shifts it (-1 for none; only the second figure is shifted),
/// and the offset the node's road directions move a waiting carrier by (0 for any other).
/// </summary>
readonly record struct SettlerPick
{
    /// <summary>The sprite entry.</summary>
    public required int Entry { get; init; }

    /// <summary>The palette index the sprite's fill takes; -1 for a sprite drawn as it is.</summary>
    public required int Colour { get; init; }

    /// <summary>The entry of the figure whose header shifts the sprite; -1 for none.</summary>
    public required int ShiftedBy { get; init; }

    /// <summary>The horizontal offset the node's road directions move a waiting carrier by; 0 for any other settler.</summary>
    public required int Dx { get; init; }

    /// <summary>The vertical offset the node's road directions move a waiting carrier by; 0 for any other settler.</summary>
    public required int Dy { get; init; }
}

/// <summary>
/// Which sprites a settler is drawn with, by the exe's figure tables (<c>docs/rules/settlers.md</c>, "Drawing the walk"): the
/// History Edition source holds them (ADR 0014). The settler's frame and its time left pick a triple of the sequences of entry 2
/// of the graphics archive; its figure byte is the first of the triple. The job's handler (<c>0x43f744</c> plus 8 for each job)
/// adds a constant to the figure byte to make the figure word; the high byte of the word picks a pair of words of the figure
/// bases and the low byte a pair of the figure offsets, which give the entries: the figure, its overlay in the player's
/// colour, and a second figure (<c>0x44fff3</c>). The figure 1850 + i takes its overlay from 2500 + i, filled with the
/// player's colour. <b>Confirmed</b> by the draw runs of <c>src/Import.HistoryEdition.Tests/settler-draws.txt</c> (the emulator verb
/// <c>draw</c> runs <c>0x42f4f1</c>, <c>0x43f537</c>, <c>0x44ffe7</c>, and <c>0x406610</c>), which the engine matches pass for pass
/// for the carrier (with each good), the woodcutter, and the fisher, and by those of <c>boatman-draws.txt</c> for the
/// boatman (with each good). <b>Inferred:</b> every state the recordings hold no settler of.
/// </summary>
sealed class SettlerFigureTables
{
    // The sprite entry of the figures, of their colour overlays, and of the second figures (0x406610): the figure 1850 + i
    // has the overlay 2500 + i.

    /// <summary>The sprite entry of the first figure.</summary>
    public const int FigureBase = 1850;

    /// <summary>The sprite entry of the first colour overlay; the figures lie below it.</summary>
    public const int OverlayBase = 2500;

    const int SecondBase = 3150;

    // The palette index of the first player's colour, and the step between players (0x406610).
    const int ColourBase = 0x40;
    const int ColourStep = 4;

    // The node's lake mark picks the fixed figure word, and its road directions the offsets (0x44d77e).
    const int FixedFigureWord = 0x203;

    // The tables of the exe, for the dying figure's add (the knight that lost a fight is drawn by a handler of its own, 0x4405aa).
    readonly RuleTables _tables;
    readonly FigureTables _figures;
    readonly byte[] _data;

    // By the job's type: the five knights' levels share one look, which reads the level from the settler's job.
    readonly Dictionary<System.Type, HistoryEditionLook> _looks;

    // The looks the History Edition source holds read the job data of the tables (the registry is generated from the look modules).
    // The figure tables are the tables' own, so a test that draws with part of them gives the rule tables those parts.
    internal SettlerFigureTables(RuleTables tables, byte[] sequences)
    {
        // The handler table at 0x43f744 holds 8 bytes for each job; the engine holds the looks of the jobs it draws.
        _looks = HistoryEditionLookRegistry.Build(tables).ToDictionary(look => look.Job.GetType());
        _tables = tables;
        _figures = tables.Figures;
        _data = sequences;
    }

    /// <summary>The figure tables of the exe's <paramref name="tables"/> over the walk <paramref name="sequences"/>.</summary>
    public static SettlerFigureTables From(RuleTables tables, byte[] sequences) => new(tables, sequences);

    /// <summary>Whether the tables hold the figure handler of <paramref name="job"/>: a job without one has no drawn figure.</summary>
    internal bool HasHandler(Job job) => job.Equals(Dying.Figure) || _looks.ContainsKey(job.GetType());

    /// <summary>The palette index of a player's colour.</summary>
    public static int ColourOf(int player) => ColourBase + ColourStep * ExchangedPlayer(player);

    // The draw takes the settler's player bits (byte 0 of its item, the first word of its record: 0x43f537, 0x43f8ae) and turns a 1 into 2
    // and a 2 into 1 before it takes the colour (0x44fff3): the second player draws in the third colour and the third in the second.
    static int ExchangedPlayer(int player) =>
        player switch
        {
            1 => 2,
            2 => 1,
            _ => player,
        };

    /// <summary>
    /// The sprite the tables pick for a term, or null where there is none: the job has no drawn figure, the term's step
    /// is outside the sequences or the word outside the tables, or the term has no second figure.
    /// </summary>
    public SettlerPick? Pick(SettlerDraw draw)
    {
        int word;
        var dx = 0;
        var dy = 0;
        if (draw.Activity is WaitsOffRoad)
        {
            if (draw.Job is not (Carrier or Boatman) || draw.Node is not { } node)
            {
                return null;
            }

            // The figure word is 0x203 where bit 6 of the node's flag byte is set; else the word of the table at 0x44d89d at
            // the phase of the node plus the clock, shifted right 3.
            // The fixed word is the empty boat's row. **Stand-in** (ADR 0026): a boatman waits in his boat on every node;
            // where the node lacks the mark, as at a lake's edge, the original draws him as a waiting carrier.
            if (draw.Job is Boatman || node.LakeMark)
            {
                word = FixedFigureWord;
            }
            else
            {
                // **Stand-in:** the original picks the phase by bits 2 to 5 of the address of the node's record, so by the
                // node's column only where the map buffer starts on a multiple of 64; the engine takes the column.
                var phase = _figures.IdlePhases[node.Column & (_figures.IdlePhases.Length - 1)];
                word = (ushort)
                    _figures.IdleFigures[((ushort)(phase + draw.Step) >> 3) & (_figures.IdleFigures.Length - 1)];
                // The offsets table has an entry for each set of road directions (its six bits as a number).
                var direction = node.Roads.Bits;
                dx = _figures.IdleOffsets[2 * direction];
                dy = _figures.IdleOffsets[2 * direction + 1];
            }
        }
        else
        {
            if (StepOffsets.TripleAt(_data, draw.Frame, draw.Step) is not { } at)
            {
                return null;
            }

            var figure = _data[at];
            if (draw.Job.Equals(Dying.Figure))
            {
                // The dying figure's handler adds one constant to every figure byte (0x440606); the knights' tables hold it.
                word = figure + _tables.Get<FightFigureAdds>(new Knight()).Dying;
            }
            else if (_looks.TryGetValue(draw.Job.GetType(), out var look))
            {
                word = figure + look.Add(draw, figure);
            }
            else
            {
                return null;
            }
        }

        return PickOf(word, draw.Part, ColourOf(draw.Player), dx, dy);
    }

    // The part of a figure word: the figure, its colour overlay filled with the colour, or the second figure where the base has
    // one, with the figure entry whose header shifts it (-1 for none: only the second figure is shifted). The high byte of the
    // word picks the pair of bases, the low byte the pair of offsets (0x44fff3). None where either lies outside the tables.
    SettlerPick? PickOf(int word, SettlerPart part, int colour, int dx, int dy)
    {
        var row = (word >> 8) & 0xff;
        var figure = word & 0xff;
        var bases = _figures.Bases;
        var offsets = _figures.Offsets;
        if (2 * row + 1 >= bases.Length || 2 * figure + 1 >= offsets.Length)
        {
            return null;
        }

        var first = bases[2 * row] + offsets[2 * figure];

        switch (part)
        {
            case SettlerPart.Figure:
                return new SettlerPick
                {
                    Entry = FigureBase + first,
                    Colour = -1,
                    ShiftedBy = -1,
                    Dx = dx,
                    Dy = dy,
                };
            case SettlerPart.Overlay:
                return new SettlerPick
                {
                    Entry = OverlayBase + first,
                    Colour = colour,
                    ShiftedBy = -1,
                    Dx = dx,
                    Dy = dy,
                };
            default:
                return bases[2 * row + 1] >= 0
                    ? new SettlerPick
                    {
                        Entry = SecondBase + bases[2 * row + 1] + offsets[2 * figure + 1],
                        Colour = -1,
                        ShiftedBy = FigureBase + first,
                        Dx = dx,
                        Dy = dy,
                    }
                    : null;
        }
    }
}
