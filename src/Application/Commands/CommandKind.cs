using System.Collections.Generic;

namespace OpenSettlers.Application.Commands;

/// <summary>
/// The codes of <see cref="Command.Kind"/>. The slices that add actions add their codes here. A command of any other
/// kind is refused.
/// </summary>
public static class CommandKind
{
    /// <summary>
    /// Put the player's first castle on the node (<see cref="Command.X"/>, <see cref="Command.Y"/>). Refused where the
    /// original refuses it (<see cref="BuildSite"/>, so on a node another player owns), and once the player's castle
    /// stands. Every other build command of the player is refused until then.
    /// </summary>
    public const int PlaceCastle = 1;

    /// <summary>
    /// Put a flag on the node (<see cref="Command.X"/>, <see cref="Command.Y"/>) where the flag button of the original
    /// allows it (<see cref="BuildSiteResult.AllowsFlag"/>). Refused before the castle stands, outside the map, for
    /// another player, and where the node holds a flag, a building, or an object that blocks it.
    /// </summary>
    public const int PlaceFlag = 2;

    /// <summary>
    /// Build a road from the flag on the node (<see cref="Command.X"/>, <see cref="Command.Y"/>) along
    /// <see cref="Command.Directions"/>, one step each. Built only when every step is allowed where the original's road
    /// drawing allows it and the last step reaches a flag (<see cref="RoadBuilding"/>); otherwise nothing changes,
    /// the same as a road the player cancels.
    /// </summary>
    public const int BuildRoad = 3;

    /// <summary>
    /// Places a building site of the type <see cref="Command.Building"/> names (one of the types a placement builds)
    /// on the node of the command. A building brings its flag on the node south-east of it, takes the flag already
    /// there, or splits the road there (<c>docs/rules/build-sites.md</c>, "Placing a building"). Refused, with no change, for a
    /// command with no type or a type no placement builds, where the node holds no site for the type's size (a small type
    /// needs a small, large, or castle site, a large type a large site), and where its flag has no room. No command gives a finished building.
    /// </summary>
    public const int PlaceBuilding = 4;

    /// <summary>
    /// Take down the flag on the node, where the original's remove click allows it (<c>0x4615cf</c> with the check
    /// <c>0x44b6e6</c>, <c>docs/rules/removal.md</c>): a flag with no road is freed, a flag with two roads to different flags
    /// joins them into one road. Refused, with no change, for a flag a building stands at, a flag with one road or more than two,
    /// and any node that is no flag of the player's.
    /// </summary>
    public const int RemoveFlag = 5;

    /// <summary>
    /// Take down the building on the node (<c>0x4617fd</c>): its worker walks home, the goods it waits for lose their
    /// destination, and its flag is freed where no road leaves it. Refused for a node that holds no building of the player's
    /// that stands, and for the castle.
    /// </summary>
    public const int RemoveBuilding = 6;

    /// <summary>
    /// Take down the road that passes the node (<c>0x462d88</c> with <c>0x462e1d</c>). The road's carrier walks home,
    /// or its boatman rows ashore first. The goods that were to go along the road lose their direction. Refused for a
    /// node that is no node of a road, a flag, or a node the player does not own.
    /// </summary>
    public const int RemoveRoad = 7;

    /// <summary>
    /// Set the distribution setting <see cref="Command.Setting"/> names to the slider step <see cref="Command.Value"/>
    /// (<c>docs/rules/distribution.md</c>), or the military setting <see cref="Command.Military"/> names to the value
    /// (<c>docs/rules/military-settings.md</c>), as a click on the original's panels does; <see cref="Command.Word"/> in place of the value sets
    /// a distribution setting's word exactly, as the computer player's settings task does (<c>docs/rules/computer-settings.md</c>). It aims at no node: its
    /// <see cref="Command.X"/> and <see cref="Command.Y"/> are 0 and the map's size does not bound them. Refused, with no change, where
    /// no setting or both kinds are named, the name is no setting's, the value is missing, or the value is outside the setting's range
    /// (a distribution step of 0 to <see cref="DistributionSetting.MaxStep"/>; a military setting's own range, an occupation never below
    /// its line's kept minimum).
    /// </summary>
    public const int SetSetting = 8;

    /// <summary>
    /// Send a geologist to the flag on the node (<see cref="Command.X"/>, <see cref="Command.Y"/>) (<c>0x447d21</c> into the request at
    /// <c>0x42bdab</c>, <c>docs/rules/geologist.md</c>). Refused, with no change, where the node holds no flag of the
    /// player's and where no land road reaches the flag. Also refused where no waiting geologist and no jobless settler
    /// with the tool can fill the request.
    /// </summary>
    public const int SendGeologist = 9;

    /// <summary>
    /// Send the player's knights against the enemy military building on the node (<see cref="Command.X"/>, <see cref="Command.Y"/>), as the
    /// attack window's Attack button does (<c>0x44ad2b</c> into the launch <c>0x44ad82</c>, <c>docs/rules/military-attack.md</c>);
    /// <see cref="Command.Value"/> is the count of knights. The knights are the player's pick of those above each building's kept minimum,
    /// the lowest levels or the highest by the attackers setting, and they walk to the target's flag. A count above the knights the
    /// buildings offer sends all of them. Refused, with no change, for a node that holds no finished, occupied military building of another
    /// player at the enemy distance 3, for a count of none or no count, and where no knight is above a kept minimum.
    /// </summary>
    public const int Attack = 10;

    /// <summary>
    /// Make knights of the player's waiting jobless settlers, as the panel's buttons of 1, 5, 20, and 100 knights do (<c>0x4476ff</c> to
    /// <c>0x447722</c> into the routine <c>0x447770</c>, <c>docs/rules/computer-settings.md</c>). <see cref="Command.Value"/> is the count,
    /// 1 to 65535. Each knight takes a sword and a shield from the storage its settler waits in. The count stops where a settler, a sword, or a
    /// shield
    /// runs out. It aims at no node: <see cref="Command.X"/> and <see cref="Command.Y"/> are 0. Refused, with no change, for a count outside
    /// 1 to 65535 or no count, and where no knight can be made.
    /// </summary>
    public const int Recruit = 11;

    /// <summary>
    /// Set a switch of the storage whose building stands on the node (<see cref="Command.X"/>, <see cref="Command.Y"/>). <see
    /// cref="Command.Switch"/>
    /// names the switch (goods or settlers) and <see cref="Command.Mode"/> its new setting (accept, refuse, or empty out). The buttons of the
    /// storage's panel do the same (<c>0x447956</c> to <c>0x447bf5</c>, <c>docs/rules/storehouse.md</c>, "The switches"). Refused, with no change,
    /// for
    /// a node that holds no storage of the commanding player's with its item. Such a node holds another player's storage, a building that is no
    /// storage, or a site or storehouse whose handler has not run yet. A command that names no switch or no setting is refused too.
    /// </summary>
    public const int SetSwitch = 12;

    /// <summary>
    /// Lead the roads that pass around the flag on the node (<see cref="Command.X"/>, <see cref="Command.Y"/>) through it, as the computer player
    /// does after a flag it placed (<c>0x4655d4</c>, <c>docs/rules/computer-roads.md</c>, "The follow-up of a placed flag"): a road that runs between
    /// two neighbors of the flag goes by the flag and is split there. No control of a person sends it. Refused, with no change, for a node that
    /// holds no flag of the player's and where no road passes around the flag.
    /// </summary>
    public const int TakeInRoads = 13;

    /// <summary>Whether the command of this kind aims at a node of the map (<see cref="Command.X"/>, <see cref="Command.Y"/>).</summary>
    public static bool TargetsNode(int kind) => kind is not (SetSetting or Recruit);

    /// <summary>Every kind of command, in the order of their codes: each has a handler of its own (<see cref="ICommandHandler"/>).</summary>
    public static IReadOnlyList<int> All { get; } =
    [
        PlaceCastle,
        PlaceFlag,
        BuildRoad,
        PlaceBuilding,
        RemoveFlag,
        RemoveBuilding,
        RemoveRoad,
        SetSetting,
        SendGeologist,
        Attack,
        Recruit,
        SetSwitch,
        TakeInRoads,
    ];
}
