using System;

namespace OpenSettlers.Adapters.Simulation;

// One entry of the file that a game takes as a command: its name in the file (flags[1]) and the command; a refusal
// reports the reason LayoutBuilder.Refusal gives for the command's kind. A building, settler, or good entry is no command a player gives:
// its Place puts it in the game directly (Game.PlaceFinishedBuilding, Game.StandWorkerInFinishedHut,
// Game.PlaceCarrierOnRoad, Game.PlaceGood) and returns why it refused, or null. A command's Check runs
// before the game takes it and returns why the game's content set refuses a name the entry gives, or null.
sealed record LayoutStep
{
    public required string Name { get; init; }

    public required Command Command { get; init; }

    public Func<Game, string?>? Place { get; init; } = null;

    public Func<Game, string?>? Check { get; init; } = null;

    // A castle entry's computer key: the player's character and intelligence, or null for a player a person plays.
    public ComputerPlayer? Computer { get; init; } = null;

    // A castle entry's stockLevel key: the player's start stock level, or null where the entry names none.
    public byte? StockLevel { get; init; } = null;

    // A castle entry's rate key: the player's settler rate, or null where the entry names none.
    public byte? SettlerRate { get; init; } = null;
}
