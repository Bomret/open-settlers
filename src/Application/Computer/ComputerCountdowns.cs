namespace OpenSettlers.Application.Computer;

/// <summary>
/// The countdowns of a player's block that the settler pass runs down each pass (<c>Player_MakeSettlers</c>, <c>0x428a75</c>,
/// <c>docs/rules/computer-player.md</c>). The executor's settings task starts them (<c>0x46d0b6</c> in <c>0x46cf43</c>, <c>docs/rules/computer-executor.md</c>,
/// "The surge", <see cref="SettingsTask"/>); until it runs for a player they stay 0 and the bits clear.
/// </summary>
public sealed class ComputerCountdowns
{
    /// <summary>The word <c>+0x1b0</c>, which counts down to 0 for a computer player.</summary>
    public int First { get; set; }

    /// <summary>The word <c>+0x1b2</c>, which counts down to 0 for a computer player.</summary>
    public int Second { get; set; }

    /// <summary>The word <c>+0x170</c>, which counts down while <see cref="SurgeRuns"/> and wraps below 0.</summary>
    public int Surge { get; set; }

    /// <summary>Byte 2 bit 2 of the player's block: the word <see cref="Surge"/> counts down.</summary>
    public bool SurgeRuns { get; set; }

    /// <summary>Byte 2 bit 4: the first stretch of the countdown, which ends where the word reaches <c>0x3ff</c>.</summary>
    public bool SurgeEarly { get; set; }

    /// <summary>Byte 2 bit 5: the second stretch, which ends where the word reaches 0.</summary>
    public bool SurgeLate { get; set; }

    // The word's value where the first stretch ends (0x428b6e).
    const int FirstStretchEnd = 0x3ff;

    /// <summary>The whole state as values.</summary>
    internal CountdownState State() =>
        new()
        {
            First = First,
            Second = Second,
            Surge = Surge,
            SurgeRuns = SurgeRuns,
            SurgeEarly = SurgeEarly,
            SurgeLate = SurgeLate,
        };

    /// <summary>Takes back the state <see cref="State"/> gave.</summary>
    internal void Restore(CountdownState state)
    {
        First = state.First;
        Second = state.Second;
        Surge = state.Surge;
        SurgeRuns = state.SurgeRuns;
        SurgeEarly = state.SurgeEarly;
        SurgeLate = state.SurgeLate;
    }

    /// <summary>Counts the two words down by one, each to 0 and no further.</summary>
    internal void StepWords()
    {
        if (Second != 0)
        {
            Second--;
        }

        if (First != 0)
        {
            First--;
        }
    }

    /// <summary>
    /// Where the surge runs, takes one off its word (a 16-bit word, so 0 wraps to <c>0xffff</c>); at 0 the surge and its late stretch end, and at
    /// <c>0x3ff</c> the early stretch becomes the late one.
    /// </summary>
    internal void StepSurge()
    {
        if (!SurgeRuns)
        {
            return;
        }

        Surge = (Surge - 1) & 0xffff;
        if (Surge == 0)
        {
            SurgeLate = false;
            SurgeRuns = false;
        }
        else if (Surge == FirstStretchEnd)
        {
            SurgeEarly = false;
            SurgeLate = true;
        }
    }
}
