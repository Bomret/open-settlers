namespace OpenSettlers.Application.Transport;

/// <summary>
/// Puts a flag on the node where the flag button of the original allows it (<see cref="CommandKind.PlaceFlag"/>); a flag on a
/// node that holds a road splits the road (docs/rules/roads.md#a-flag-on-a-road).
/// </summary>
public sealed class PlaceFlagHandler(
    RuleTables tables,
    Map map,
    PlayerBlocks players,
    FlagTable flags,
    GameHistory history,
    Causes causes,
    Removal removal,
    BuildingTable? buildings = null
) : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.PlaceFlag;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        var (x, y) = (command.X, command.Y);
        if (!players.HasCastle(command.Player) || flags.IsFull)
        {
            return false;
        }

        var site = BuildSite.Evaluate(tables, map, x, y, command.Player, hasCastle: true, buildings);
        if (!site.AllowsFlag)
        {
            return false;
        }

        // A road node whose bits hold no two road directions fails before the flag is put down.
        if (site.Node == NodeStanding.OnRoad)
        {
            removal.CheckSplit(map.Index(x, y));
        }

        FlagPlacement.Apply(map, x, y, flags.NextSlot);
        var slot = FlagSlots.Add(flags, history, x, y, command.Player);
        var cause = causes.Command(history.FlagId(slot));
        history.RecordFlag(slot, EventType.PlaceFlag, cause);

        // A flag on a node that holds a road splits the road (node standing on a road, docs/rules/roads.md#a-flag-on-a-road).
        if (site.Node == NodeStanding.OnRoad)
        {
            removal.SplitRoad(map.Index(x, y), slot, cause);
        }

        return true;
    }
}
