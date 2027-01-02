using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace OpenSettlers.Domain.World;

/// <summary>
/// One of the map sizes the original offers (<c>docs/rules/map-form.md</c>). The size value is the one
/// <c>Game_SetStartParams</c> (<c>0x468717</c>) hands on; <c>StartScreen_StartGame</c> (<c>0x4685bc</c>) turns it
/// into the map's width and height. The start screen's size buttons (<c>0x4696a1</c>, <c>0x4696cb</c>) take it from 1 up
/// to the memory class, which is 8.
/// </summary>
public sealed record MapSize
{
    // The original starts at 32 by 32 and doubles the width and the height in turn, the width first: one doubling for
    // each step of the value above 1 (0x4685da to 0x468603).
    /// <summary>The sizes the original offers, smallest first. Only these exist.</summary>
    public static IReadOnlyList<MapSize> Offered { get; } =
    [
        new(1, 32, 32),
        new(2, 64, 32),
        new(3, 64, 64),
        new(4, 128, 64),
        new(5, 128, 128),
        new(6, 256, 128),
        new(7, 256, 256),
        new(8, 512, 256),
    ];

    MapSize(int value, int width, int height)
    {
        Value = value;
        Width = width;
        Height = height;
    }

    /// <summary>The size value: 1 for 32 by 32 tiles, up to 8 for 512 by 256.</summary>
    public int Value { get; }

    /// <summary>The number of tile columns; a power of two.</summary>
    public int Width { get; }

    /// <summary>The number of tile rows; a power of two.</summary>
    public int Height { get; }

    /// <summary>
    /// Finds the offered size with this value. Returns false with the reason when the original offers no such
    /// size.
    /// </summary>
    public static bool TryFromValue(
        int value,
        [NotNullWhen(true)] out MapSize? size,
        [NotNullWhen(false)] out string? problem
    )
    {
        size = Offered.FirstOrDefault(offered => offered.Value == value);
        problem = size is null
            ? $"the map size {value} is not one of the sizes the original offers: {Offered[0].Value} to {Offered[^1].Value}"
            : null;

        return size is not null;
    }
}
