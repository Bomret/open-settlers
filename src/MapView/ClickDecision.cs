using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.MapView;

/// <summary>
/// The buttons of the map view that decide what a click does. Several may be pressed at once; <see cref="ClickDecision"/>
/// picks by precedence.
/// </summary>
public readonly record struct ClickMode
{
    /// <summary>The road button is pressed.</summary>
    public bool Road { get; init; }

    /// <summary>The remove button is pressed.</summary>
    public bool Remove { get; init; }

    /// <summary>The geologist button is pressed.</summary>
    public bool Geologist { get; init; }

    /// <summary>The attack button is pressed.</summary>
    public bool Attack { get; init; }

    /// <summary>
    /// The count of knights an attack click sends, 1 or more; 0 for the count the attack window opens with (the offer). A stand-in for the
    /// window's arrows (<c>docs/rules/military-attack.md</c>).
    /// </summary>
    public int AttackCount { get; init; }

    /// <summary>The flag button is pressed.</summary>
    public bool Flag { get; init; }

    /// <summary>The building types whose buttons are pressed, in button order.</summary>
    public IReadOnlyList<BuildingType>? Buildings { get; init; }

    /// <summary>No button pressed: a click places the castle.</summary>
    public static ClickMode None => default;
}

/// <summary>
/// The map view's click-to-command decision, kept out of the Godot control so the tests run it. The control reads its
/// buttons, asks here, and enqueues the command.
/// </summary>
public static class ClickDecision
{
    /// <summary>
    /// The command a click on node <paramref name="x"/>, <paramref name="y"/> issues, or null. With no game or no map,
    /// nothing. In road mode with a road drawing, the drawing takes the node and a build command comes only where the
    /// road reaches a flag. In remove mode, the removal <paramref name="removal"/> gives for the node, or nothing; it
    /// never falls through to placing. In attack mode, the command that sends the offered knights (or the mode's count) against the enemy
    /// military building on the node, or nothing; it never falls through to placing. In geologist mode, the command that sends a geologist to the flag on the node. Else the first pressed building type is placed, else a flag with the flag
    /// button, otherwise the castle. Road mode with no drawing falls through to those choices. Every command carries
    /// the game's current tick and player 0. Outside attack mode a click on a node another player's building or flag holds issues
    /// nothing.
    /// </summary>
    public static Command? Decide(
        ClickMode mode,
        Game? game,
        Map? map,
        RoadDrawing? drawing,
        Func<int, int, int?> removal,
        int x,
        int y
    )
    {
        if (game is null || map is null)
        {
            return null;
        }

        // The panels and clicks are player 0's: a click on a node another player's building or flag holds does nothing, except in attack
        // mode, where the offer decides.
        if (!mode.Attack && HoldsAnotherPlayers(game, x, y))
        {
            return null;
        }

        if (mode.Road && drawing is not null)
        {
            return drawing.Click(x, y);
        }

        if (mode.Remove)
        {
            return removal(x, y) is { } kind
                ? new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = kind,
                    X = x,
                    Y = y,
                }
                : null;
        }

        if (mode.Attack)
        {
            // A click on an enemy military building the window offers knights against sends them; any other click does nothing, and the
            // mode never falls through to placing.
            return game.AttackOffer(x, y) is { } offer
                ? new Command
                {
                    Tick = game.TickCount,
                    Player = 0,
                    Kind = CommandKind.Attack,
                    X = x,
                    Y = y,
                    Value = mode.AttackCount > 0 ? mode.AttackCount : offer.Offered,
                }
                : null;
        }

        if (mode.Geologist)
        {
            // The handler judges the node: a flag of the player's, a road to the castle, and a settler to send.
            return new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.SendGeologist,
                X = x,
                Y = y,
            };
        }

        if (mode.Buildings is { Count: > 0 } buildings)
        {
            return new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceBuilding,
                X = x,
                Y = y,
                Building = buildings[0],
            };
        }

        return new Command
        {
            Tick = game.TickCount,
            Player = 0,
            Kind = mode.Flag ? CommandKind.PlaceFlag : CommandKind.PlaceCastle,
            X = x,
            Y = y,
        };
    }

    static bool HoldsAnotherPlayers(Game game, int x, int y) =>
        game.Buildings.Any(building => building.Player != 0 && building.X == x && building.Y == y)
        || game.Flags.Any(flag => !flag.IsFree && flag.Player != 0 && flag.X == x && flag.Y == y);
}
