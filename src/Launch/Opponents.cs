using System.Collections.Generic;
using System.Globalization;
using OpenSettlers.Application.Military;
using OpenSettlers.Application.Settlers;
using OpenSettlers.Domain.Computer;

namespace OpenSettlers.Launch;

/// <summary>
/// The computer players of a game without a layout, as the value of <see cref="LaunchArgs.OpponentsFlag"/> names them:
/// <c>&lt;character&gt;:&lt;intelligence&gt;:&lt;stock&gt;:&lt;rate&gt;</c> for each, separated by commas. The character goes from 1 to 10, as the
/// free-game screen of the original offers it, and the other three from 0 to 40, as its bars do. The value <c>seed</c> names none of them: each
/// game's world number then gives its computer players (<see cref="DerivedOpponents"/>).
/// </summary>
public static class Opponents
{
    /// <summary>The value that takes the computer players from each game's world number.</summary>
    const string FromSeed = "seed";

    /// <summary>The most computer players a game holds: every seat but player 0's.</summary>
    const int Most = Territory.Players - 1;

    /// <summary>The highest character of a free game.</summary>
    const int LastCharacter = 10;

    /// <summary>The highest value the bars of the free-game screen set.</summary>
    const int Highest = SettlerSupply.HighestRate;

    /// <summary>
    /// Reads the value into the setups of the players 1, 2, and 3 in turn. Each setup names its own start stock level and settler rate, because the
    /// game's own are those of player 0. The value <c>seed</c> gives null. A bad value gives an empty list and the <paramref name="problem"/>; a good
    /// one gives no problem.
    /// </summary>
    public static IReadOnlyList<PlayerSetup>? Parse(string value, out string? problem)
    {
        if (value == FromSeed)
        {
            problem = null;

            return null;
        }

        var entries = value.Split(',');
        if (entries.Length > Most)
        {
            problem = $"bad {LaunchArgs.OpponentsFlag}: {entries.Length} opponents, a game holds 1 to {Most}";

            return [];
        }

        var opponents = new List<PlayerSetup>();
        foreach (var entry in entries)
        {
            if (
                entry.Split(':') is not [var characterText, var intelligenceText, var stockText, var rateText]
                || !TryRead(characterText, Character.First, LastCharacter, out var character)
                || !TryRead(intelligenceText, 0, Highest, out var intelligence)
                || !TryRead(stockText, 0, Highest, out var stock)
                || !TryRead(rateText, 0, Highest, out var rate)
            )
            {
                problem =
                    $"bad {LaunchArgs.OpponentsFlag} '{entry}': use {FromSeed} alone, or for each opponent <character>:<intelligence>:<stock>:<rate>, a character from {Character.First} to {LastCharacter} and the others from 0 to {Highest}";

                return [];
            }

            opponents.Add(
                new PlayerSetup
                {
                    Player = opponents.Count + 1,
                    Computer = new ComputerPlayer
                    {
                        Character = new Character { Value = character },
                        Intelligence = new Intelligence { Value = intelligence },
                    },
                    StockLevel = stock,
                    SettlerRate = rate,
                }
            );
        }

        problem = null;

        return opponents;
    }

    static bool TryRead(string text, int lowest, int highest, out byte number) =>
        byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number)
        && number >= lowest
        && number <= highest;
}
