using System.Linq;

namespace OpenSettlers.MapView.Measuring;

/// <summary>How much a game holds: the things in use, of every player. A slot whose thing was taken down counts none.</summary>
public readonly record struct GameCounts
{
    /// <summary>The settlers of a late game, about four times what a size 6 save of the original holds.</summary>
    const int LateSettlers = 5000;

    /// <summary>The buildings of a late game, as <see cref="LateSettlers"/>.</summary>
    const int LateBuildings = 500;

    /// <summary>The flags of a late game, as <see cref="LateSettlers"/>.</summary>
    const int LateFlags = 900;

    /// <summary>The settlers, those who wait in a storage among them.</summary>
    public required int Settlers { get; init; }

    /// <summary>The buildings, the castles and the sites among them.</summary>
    public required int Buildings { get; init; }

    /// <summary>The flags.</summary>
    public required int Flags { get; init; }

    /// <summary>Whether a game that holds this much is late.</summary>
    public bool IsLate => Settlers >= LateSettlers && Buildings >= LateBuildings && Flags >= LateFlags;

    /// <summary>The counts of <paramref name="game"/>.</summary>
    public static GameCounts Of(Game game) =>
        new()
        {
            Settlers = game.Settlers.Count(settler => settler.Activity is not Freed),
            Buildings = game.Buildings.Count(building => !building.IsFree),
            Flags = game.Flags.Count(flag => !flag.IsFree),
        };

    /// <summary>The counts as the measurement writes them.</summary>
    public override string ToString() => $"{Settlers} settlers, {Buildings} buildings, {Flags} flags";
}
