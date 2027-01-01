using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenSettlers.Application.Military;
using OpenSettlers.Domain.Computer;

namespace OpenSettlers.Launch;

/// <summary>
/// The computer players of a game without a layout, as the value of <see cref="LaunchArgs.OpponentsFlag"/> names them:
/// <c>&lt;character&gt;:&lt;intelligence&gt;:&lt;stock&gt;:&lt;rate&gt;</c> for each, separated by commas.
/// </summary>
public static class Opponents
{
    /// <summary>
    /// Reads the value into the setups of the players 1, 2, and 3 in turn. Each setup names its own start stock level and settler rate, because the
    /// game's own are those of player 0.
    /// </summary>
    public static IReadOnlyList<PlayerSetup> Parse(string value) =>
        [
            .. value
                .Split(',')
                .Select(opponent => opponent.Split(':').Select(Number).ToArray())
                .Select(
                    (numbers, index) =>
                        new PlayerSetup
                        {
                            Player = index + 1,
                            Computer = new ComputerPlayer
                            {
                                Character = new Character { Value = numbers[0] },
                                Intelligence = new Intelligence { Value = numbers[1] },
                            },
                            StockLevel = (byte)numbers[2],
                            SettlerRate = (byte)numbers[3],
                        }
                ),
        ];

    static int Number(string text) => int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
}
