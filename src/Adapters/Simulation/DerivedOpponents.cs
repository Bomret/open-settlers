using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain.Computer;

namespace OpenSettlers.Adapters.Simulation;

/// <summary>
/// The computer players the original derives from a free-game seed (<c>FreeGame_RandomizeOpponents</c>, <c>0x4692d4</c>;
/// <c>docs/rules/map-start.md</c>, "The opponents from the seed").
/// </summary>
public static class DerivedOpponents
{
    /// <summary>The seats the original draws settings for, the person's own included.</summary>
    const int Seats = 4;

    /// <summary>The draws of one seat: its character, intelligence, start stock level, and settler rate.</summary>
    const int DrawsPerSeat = 4;

    /// <summary>The number of characters a seat's first draw picks from, 1 to 10.</summary>
    const int Characters = 10;

    /// <summary>
    /// The setups of the filled seats, one to three computer players from player 1 on, each with its own start stock level and settler rate.
    /// The same seed always gives the same setups.
    /// </summary>
    public static IReadOnlyList<PlayerSetup> Of(Seed seed)
    {
        // The draws 17 to 20 are the persons' levels and rates (StartStock). The draw 21 then empties the seats 2 and 3 in one of 8 cases, and
        // only where it does not, the draw 22 empties the seat 3 in one of 4.
        var filled =
            (StartStock.Draw(seed, 21) & 7) == 0 ? 1
            : (StartStock.Draw(seed, 22) & 3) == 0 ? 2
            : 3;

        return [.. Enumerable.Range(1, filled).Select(player => Seat(seed, player))];
    }

    static PlayerSetup Seat(Seed seed, int player)
    {
        // The rounds go from the last seat to the first.
        var first = DrawsPerSeat * (Seats - 1 - player) + 1;

        return new PlayerSetup
        {
            Player = player,
            Computer = new ComputerPlayer
            {
                Character = new Character
                {
                    Value = (byte)((StartStock.Draw(seed, first) * Characters >> 16) + Character.First),
                },
                Intelligence = new Intelligence { Value = (byte)StartStock.Setting(seed, first + 1) },
            },
            StockLevel = (byte)StartStock.Setting(seed, first + 2),
            SettlerRate = (byte)StartStock.Setting(seed, first + 3),
        };
    }
}
