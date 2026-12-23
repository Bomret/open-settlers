using System;

namespace OpenSettlers.Domain.Computer;

/// <summary>
/// The kind of a computer player, 1 to 11: the player setup (<c>0x42055e</c>) takes it from the player's start byte and marks the player
/// a computer player where it is from 1 to 11. It picks the six words of its row of the <see cref="CharacterTable"/> (<c>0x420ba0</c>).
/// </summary>
public readonly record struct Character
{
    /// <summary>The lowest character.</summary>
    public const int First = 1;

    /// <summary>The highest character.</summary>
    public const int Last = 11;

    readonly int _value;

    /// <summary>The character, 1 to 11.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Where the value is outside 1 to 11.</exception>
    public required int Value
    {
        get => _value;
        init =>
            _value = value is >= First and <= Last
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, $"A character is {First} to {Last}.");
    }
}

/// <summary>
/// How often a computer player's executor runs, 0 to 40: the player setup (<c>0x42055e</c>) turns it into the threshold
/// <see cref="Threshold"/> that the draws of phases 33 to 48 are compared with.
/// </summary>
public readonly record struct Intelligence
{
    /// <summary>The highest intelligence.</summary>
    public const int Highest = 40;

    readonly int _value;

    /// <summary>The intelligence, 0 to 40.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Where the value is outside 0 to 40.</exception>
    public required int Value
    {
        get => _value;
        init =>
            _value = value is >= 0 and <= Highest
                ? value
                : throw new ArgumentOutOfRangeException(nameof(value), value, $"An intelligence is 0 to {Highest}.");
    }

    /// <summary>
    /// The word the player setup stores at <c>+0x1ae</c>: 13535 plus 1300 for each step of intelligence, which is 65535 at the highest. A
    /// draw below it gives the executor its turn.
    /// </summary>
    public int Threshold => 13535 + (1300 * Value);
}

/// <summary>A computer player's character and intelligence, as a layout's castle entry names them.</summary>
public readonly record struct ComputerPlayer
{
    /// <summary>The player's character.</summary>
    public required Character Character { get; init; }

    /// <summary>The player's intelligence.</summary>
    public required Intelligence Intelligence { get; init; }
}
